using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.UI;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Windows;

/// <summary>
/// Desktop-layer (Layer 1) frameless Smart Glass Folder supporting 4 styles:
/// AppleGrid (2x2 desktop cells), GlassCard, NeonOrb, MinimalStrip,
/// single-click mini-icon launch, empty-grid placement, Explorer drag-and-drop, and right-click customization.
/// </summary>
internal sealed class FolderStackWindow : Window
{
    private readonly SmartFolderConfig _config;
    private readonly nint _handle;
    private readonly CustomAcrylicBackdrop _backdrop;
    private readonly DispatcherQueueTimer _backdropDebounce;

    private readonly Grid _root;
    private readonly Border _surface;
    private readonly GlassPillButton _closeBtn;
    private readonly FrameworkElement _closeIcon;

    private FolderDrawerWindow? _drawer;
    private GlassTheme _pendingTheme;
    private int _lastWidthPx;
    private int _lastHeightPx;
    private int _lastCornerPx;
    private bool _closed;
    private readonly Action<GlassTheme> _onThemeChanged;
    private readonly Action<AppLanguage> _onLangChanged;

    private bool _dragCandidate;
    private bool _isDragging;
    private string? _pendingTileTarget;
    private NativeMethods.Win32Point _dragStartCursor;
    private PointInt32 _dragStartWindowPos;

    public string FolderId => _config.Id;
    public event Action<string>? RemoveRequested;
    public event Action<string>? ItemsModified;

    public FolderStackWindow(SmartFolderConfig config)
    {
        _config = config;
        Title = $"Nasseq Folder — {config.Name}";
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);

        _pendingTheme = ThemeManager.Shared.Current;
        _backdrop = new CustomAcrylicBackdrop(_pendingTheme);
        SystemBackdrop = _backdrop;

        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = false;
        presenter.IsMinimizable = false;
        presenter.IsMaximizable = false;
        presenter.IsAlwaysOnTop = false; // Layer 1: stays cleanly on desktop behind apps
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;

        NativeMethods.InstallBorderlessSubclass(_handle);
        NativeMethods.PinToDesktopLayer(_handle);
        NativeMethods.EnableFileDrop(_handle, paths => DispatcherQueue.TryEnqueue(() => HandleDroppedFiles(paths)));

        _closeIcon = VectorIcons.Close(10);
        _closeBtn = new GlassPillButton(_closeIcon, Loc.Shared.TipRemoveDesktop, 11, width: 22, height: 22, hoverScale: 1.12f, liftY: 0f)
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 6, 6, 0),
            Opacity = 0
        };
        _closeBtn.Clicked += () => RemoveRequested?.Invoke(_config.Id);

        _surface = new Border
        {
            BorderThickness = new Thickness(0),
            Child = BuildStyleVisual()
        };

        var host = new Grid();
        host.Children.Add(_surface);
        host.Children.Add(_closeBtn);

        _root = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            UseLayoutRounding = true,
            AllowDrop = true,
            Children = { host }
        };
        _root.PointerEntered += (_, _) => _closeBtn.Opacity = 0.92;
        _root.PointerExited += (_, _) => { if (!_isDragging) _closeBtn.Opacity = 0; };
        _root.DragOver += OnRootDragOver;
        _root.Drop += OnRootDrop;
        _root.RightTapped += OnRootRightTapped;
        SetupDragAndOpen();

        Activated += (_, _) =>
        {
            if (!_closed)
                NativeMethods.SendToDesktopBottom(_handle);
        };
        Closed += (_, _) => CleanupResources();

        Content = _root;

        _backdropDebounce = DispatcherQueue.CreateTimer();
        _backdropDebounce.Interval = TimeSpan.FromMilliseconds(55);
        _backdropDebounce.IsRepeating = false;
        _backdropDebounce.Tick += (_, _) => _backdrop.UpdateTheme(_pendingTheme);

        _onThemeChanged = t => DispatcherQueue.TryEnqueue(() => ApplyTheme(t, true));
        _onLangChanged = _ => DispatcherQueue.TryEnqueue(RefreshVisual);
        ThemeManager.Shared.ThemeChanged += _onThemeChanged;
        Loc.Shared.LanguageChanged += _onLangChanged;

        ApplyTheme(ThemeManager.Shared.Current, false);
    }

    public void ShowAtSavedOrDefault(int slotIndex)
    {
        var (logW, logH, cornerLog) = GetLogicalDimensions(_config.Style);
        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;

        _lastWidthPx = (int)Math.Round(logW * scale);
        _lastHeightPx = (int)Math.Round(logH * scale);
        _lastCornerPx = (int)Math.Round(cornerLog * scale);

        int x, y;
        if (_config.X >= 0 && _config.Y >= 0)
        {
            x = Math.Clamp(_config.X, areaL + 8, Math.Max(areaL + 8, areaL + areaW - _lastWidthPx - 8));
            y = Math.Clamp(_config.Y, areaT + 8, Math.Max(areaT + 8, areaT + areaH - _lastHeightPx - 8));
            if (AppSettings.Current.WidgetsLocked)
                (x, y) = DesktopIconGridService.SnapToDesktopGrid(x, y, _lastWidthPx, _lastHeightPx);
            if (DesktopIconGridService.HasDesktopCollision(x, y, _lastWidthPx, _lastHeightPx, excludeFolderId: _config.Id))
            {
                if (!DesktopIconGridService.TryFindFreeFolderSlot(_lastWidthPx, _lastHeightPx, out x, out y, _config.Id, x, y))
                {
                    _config.PinnedOnDesktop = false;
                    AppSettings.Save();
                    RemoveRequested?.Invoke(_config.Id);
                    return;
                }
            }
        }
        else
        {
            if (!DesktopIconGridService.TryFindFreeFolderSlot(_lastWidthPx, _lastHeightPx, out x, out y, _config.Id))
            {
                _config.PinnedOnDesktop = false;
                AppSettings.Save();
                RemoveRequested?.Invoke(_config.Id);
                return;
            }
        }

        NativeMethods.SetWindowCloaked(_handle, true);
        AppWindow.MoveAndResize(new RectInt32(x, y, _lastWidthPx, _lastHeightPx));
        _config.X = x;
        _config.Y = y;
        AppSettings.Save();

        AppWindow.Show(false);
        NativeMethods.ApplyRoundedGlassFrame(_handle, _lastWidthPx, _lastHeightPx, _lastCornerPx);
        NativeMethods.SendToDesktopBottom(_handle);

        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (!_closed)
            {
                NativeMethods.SetWindowCloaked(_handle, false);
                MotionHelper.AnimateEntrance(_root, fromOffsetY: 6f, durationMs: 140);
            }
        });
    }

    public void RefreshVisual()
    {
        if (_closed) return;
        _surface.Child = BuildStyleVisual();
        var (logW, logH, cornerLog) = GetLogicalDimensions(_config.Style);
        double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;
        int newW = (int)Math.Round(logW * scale);
        int newH = (int)Math.Round(logH * scale);
        int newCorner = (int)Math.Round(cornerLog * scale);
        bool sizeChanged = newW != _lastWidthPx || newH != _lastHeightPx || newCorner != _lastCornerPx;
        _lastWidthPx = newW;
        _lastHeightPx = newH;
        _lastCornerPx = newCorner;

        if (sizeChanged)
        {
            var pos = AppWindow.Position;
            NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
            int cx = Math.Clamp(pos.X, areaL + 8, Math.Max(areaL + 8, areaL + areaW - _lastWidthPx - 8));
            int cy = Math.Clamp(pos.Y, areaT + 8, Math.Max(areaT + 8, areaT + areaH - _lastHeightPx - 8));
            if (DesktopIconGridService.HasDesktopCollision(cx, cy, _lastWidthPx, _lastHeightPx, excludeFolderId: _config.Id))
                (cx, cy) = DesktopIconGridService.FindFreeFolderSlot(_lastWidthPx, _lastHeightPx, _config.Id, cx, cy);

            _config.X = cx;
            _config.Y = cy;
            AppSettings.Save();
            AppWindow.MoveAndResize(new RectInt32(cx, cy, _lastWidthPx, _lastHeightPx));
            NativeMethods.ApplyRoundedGlassFrame(_handle, _lastWidthPx, _lastHeightPx, _lastCornerPx);
        }
        ApplyTheme(ThemeManager.Shared.Current, false);
    }

    public void MoveToExact(int x, int y)
    {
        if (_closed) return;
        _config.X = x;
        _config.Y = y;
        AppSettings.Save();
        AppWindow.Move(new PointInt32(x, y));
    }

    public void BeginInlineRename()
    {
        if (_closed) return;
        var t = DispatcherQueue.CreateTimer();
        t.Interval = TimeSpan.FromMilliseconds(220);
        t.IsRepeating = false;
        t.Tick += (_, _) =>
        {
            if (!_closed)
                ShowQuickRenameFlyout();
        };
        t.Start();
    }

    public void RelocateIfColliding()
    {
        if (_closed || _lastWidthPx <= 0) return;
        var pos = AppWindow.Position;
        if (DesktopIconGridService.HasDesktopCollision(pos.X, pos.Y, _lastWidthPx, _lastHeightPx, excludeFolderId: _config.Id))
        {
            if (DesktopIconGridService.TryFindFreeFolderSlot(_lastWidthPx, _lastHeightPx, out int nx, out int ny, _config.Id, pos.X, pos.Y))
                MoveToExact(nx, ny);
        }
    }

    public void MoveToEdge(FolderAnchorEdge edge)
    {
        if (_closed || _lastWidthPx <= 0) return;
        var (nx, ny) = DesktopIconGridService.FindEdgeAlignedFolderSlot(_lastWidthPx, _lastHeightPx, edge, _config.Id);
        if (nx >= 0 && ny >= 0)
            MoveToExact(nx, ny);
    }

    public void DisposeWindow()
    {
        if (_closed) return;
        CleanupResources();
        try { _drawer?.Close(); } catch { }
        try { Close(); } catch { }
    }

    private void CleanupResources()
    {
        if (_closed) return;
        _closed = true;
        _backdropDebounce.Stop();
        ThemeManager.Shared.ThemeChanged -= _onThemeChanged;
        Loc.Shared.LanguageChanged -= _onLangChanged;
        NativeMethods.UnpinFromDesktopLayer(_handle);
        NativeMethods.RemoveFileDrop(_handle);
    }

    private UIElement BuildStyleVisual()
    {
        Color tint = ThemeManager.ParseHex(_config.AccentHex) ?? ThemeManager.Shared.Current.Accent;
        var tintBrush = new SolidColorBrush(tint);
        var tintGlow = new SolidColorBrush(Color.FromArgb(52, tint.R, tint.G, tint.B));

        switch (_config.Style)
        {
            case FolderStyleKind.NeonOrb:
            {
                var ring = new Border
                {
                    Width = 58,
                    Height = 58,
                    CornerRadius = new CornerRadius(29),
                    BorderThickness = new Thickness(0),
                    Background = tintGlow,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Child = new FontIcon
                    {
                        FontFamily = new FontFamily("Segoe Fluent Icons"),
                        Glyph = "\uE8B7",
                        FontSize = 28,
                        Foreground = tintBrush
                    }
                };
                var name = new TextBlock
                {
                    Text = _config.Name,
                    FontFamily = AppFonts.Ui,
                    FontSize = 12,
                    FontWeight = FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 104
                };
                var st = new StackPanel
                {
                    Spacing = 7,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                st.Children.Add(ring);
                st.Children.Add(name);
                return st;
            }

            case FolderStyleKind.MinimalStrip:
            {
                var badge = new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(11),
                    Background = tintGlow,
                    BorderThickness = new Thickness(0),
                    Child = new FontIcon
                    {
                        FontFamily = new FontFamily("Segoe Fluent Icons"),
                        Glyph = "\uE8B7",
                        FontSize = 18,
                        Foreground = tintBrush
                    }
                };
                var title = new TextBlock
                {
                    Text = _config.Name,
                    FontFamily = AppFonts.Ui,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center,
                    MaxWidth = 96,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                var miniRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
                int maxMini = Math.Min(3, _config.Items.Count);
                for (int i = 0; i < maxMini; i++)
                    miniRow.Children.Add(CreateMiniTile(_config.Items[i], 34, tintGlow));

                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 9,
                    Padding = new Thickness(12, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                row.Children.Add(badge);
                row.Children.Add(title);
                row.Children.Add(miniRow);
                return row;
            }

            case FolderStyleKind.GlassCard:
            {
                var headerIcon = new Border
                {
                    Width = 30,
                    Height = 30,
                    CornerRadius = new CornerRadius(10),
                    Background = tintGlow,
                    BorderThickness = new Thickness(0),
                    Child = new FontIcon
                    {
                        FontFamily = new FontFamily("Segoe Fluent Icons"),
                        Glyph = "\uE8B7",
                        FontSize = 16,
                        Foreground = tintBrush
                    }
                };
                var title = new TextBlock
                {
                    Text = _config.Name,
                    FontFamily = AppFonts.Ui,
                    FontSize = 13,
                    FontWeight = FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center,
                    MaxWidth = 148,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                var topRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                topRow.Children.Add(headerIcon);
                topRow.Children.Add(title);

                var tiles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
                int maxCard = Math.Min(4, _config.Items.Count);
                for (int i = 0; i < maxCard; i++)
                    tiles.Children.Add(CreateMiniTile(_config.Items[i], 44, tintGlow));

                var stack = new StackPanel { Spacing = 10, Padding = new Thickness(14) };
                stack.Children.Add(topRow);
                stack.Children.Add(tiles);
                return stack;
            }

            default: // AppleGrid (clean 2x2 desktop icon grid footprint)
            {
                var grid = new Grid { ColumnSpacing = 8, RowSpacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                for (int i = 0; i < 4; i++)
                {
                    FrameworkElement tile = i < _config.Items.Count
                        ? CreateMiniTile(_config.Items[i], 50, tintGlow)
                        : new Border { Width = 50, Height = 50, CornerRadius = new CornerRadius(13), Background = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)) };
                    Grid.SetRow(tile, i / 2);
                    Grid.SetColumn(tile, i % 2);
                    grid.Children.Add(tile);
                }

                var label = new TextBlock
                {
                    Text = _config.Name,
                    FontFamily = AppFonts.Ui,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 126
                };

                var stack = new StackPanel
                {
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(12, 12, 12, 10)
                };
                stack.Children.Add(grid);
                stack.Children.Add(label);
                return stack;
            }
        }
    }

    private FrameworkElement CreateMiniTile(SmartFolderItem item, double size, SolidColorBrush fallbackBg)
    {
        var bmp = AppIconService.TryLoadExtractedIcon(item.Target);
        var defaultBg = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255));
        var hoverBg = new SolidColorBrush(Color.FromArgb(62, 255, 255, 255));

        UIElement child = bmp is not null
            ? new Image { Source = bmp, Width = Math.Round(size * 0.78), Height = Math.Round(size * 0.78), Stretch = Stretch.Uniform }
            : new FontIcon
            {
                FontFamily = new FontFamily("Segoe Fluent Icons"),
                Glyph = Directory.Exists(item.Target) ? "\uE8B7" : "\uE756",
                FontSize = Math.Round(size * 0.50)
            };

        var tile = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(Math.Round(size * 0.26)),
            Background = bmp is not null ? defaultBg : fallbackBg,
            Tag = item.Target,
            Child = child
        };
        ToolTipService.SetToolTip(tile, item.Label);
        MotionHelper.AttachLiquidHover(tile, 1.07f, 0f);
        tile.PointerEntered += (_, _) => tile.Background = hoverBg;
        tile.PointerExited += (_, _) => tile.Background = bmp is not null ? defaultBg : fallbackBg;
        return tile;
    }

    private void OnRootDragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
            e.AcceptedOperation = DataPackageOperation.Copy;
    }

    private async void OnRootDrop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
            return;

        IReadOnlyList<IStorageItem> items = await e.DataView.GetStorageItemsAsync();
        var paths = new List<string>(items.Count);
        foreach (IStorageItem item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.Path))
                paths.Add(item.Path);
        }

        if (paths.Count > 0)
            HandleDroppedFiles(paths.ToArray());
    }

    private void HandleDroppedFiles(string[] paths)
    {
        if (_closed || paths.Length == 0)
            return;

        bool addedAny = false;
        foreach (string rawPath in paths)
        {
            string trimmed = rawPath.Trim();
            if (string.IsNullOrEmpty(trimmed))
                continue;

            bool exists = _config.Items.Exists(i => string.Equals(i.Target, trimmed, StringComparison.OrdinalIgnoreCase));
            if (exists)
                continue;

            _config.Items.Add(new SmartFolderItem
            {
                Label = AppIconService.InferDisplayName(trimmed),
                Target = trimmed
            });
            addedAny = true;
        }

        if (!addedAny)
            return;

        AppSettings.Save();
        SoundService.PlayDroplet();
        RefreshVisual();
        ItemsModified?.Invoke(_config.Id);
    }

    private void OpenDrawer()
    {
        if (_drawer is null)
        {
            _drawer = new FolderDrawerWindow(_config);
            _drawer.DrawerItemsModified += () =>
            {
                RefreshVisual();
                ItemsModified?.Invoke(_config.Id);
            };
        }

        var pos = AppWindow.Position;
        _drawer.ShowNear(pos.X, pos.Y, _lastWidthPx, _lastHeightPx);
    }

    private void OnRootRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        e.Handled = true;
        bool ar = Loc.Shared.IsArabic;
        GlassTheme theme = ThemeManager.Shared.Current;

        var menu = new MenuFlyout();
        NativeMethods.AttachTopMostPopupBehavior(menu, DispatcherQueue, _handle);

        var openItem = new MenuFlyoutItem
        {
            Text = ar ? "فتح المجلد" : "Open Folder Drawer",
            Icon = new FontIcon { Glyph = "\uE8B7" }
        };
        openItem.Click += (_, _) => OpenDrawer();
        menu.Items.Add(openItem);

        var renameItem = new MenuFlyoutItem
        {
            Text = ar ? "تغيير الاسم" : "Rename Folder",
            Icon = new FontIcon { Glyph = "\uE8AC" }
        };
        renameItem.Click += (_, _) => ShowQuickRenameFlyout();
        menu.Items.Add(renameItem);

        var styleSub = new MenuFlyoutSubItem
        {
            Text = ar ? "شكل المجلد" : "Folder Style",
            Icon = new FontIcon { Glyph = "\uE790" }
        };
        AddStyleChoice(styleSub, FolderStyleKind.AppleGrid, Loc.Shared.FolderStyleApple);
        AddStyleChoice(styleSub, FolderStyleKind.GlassCard, Loc.Shared.FolderStyleCard);
        AddStyleChoice(styleSub, FolderStyleKind.NeonOrb, Loc.Shared.FolderStyleOrb);
        AddStyleChoice(styleSub, FolderStyleKind.MinimalStrip, Loc.Shared.FolderStyleStrip);
        menu.Items.Add(styleSub);

        var colorSub = new MenuFlyoutSubItem
        {
            Text = ar ? "تغيير اللون" : "Accent Color",
            Icon = new FontIcon { Glyph = "\uE790" }
        };
        AddColorChoice(colorSub, "#38BDF8", ar ? "أزرق سماوي" : "Sky Blue");
        AddColorChoice(colorSub, "#A855F7", ar ? "بنفسجي" : "Purple");
        AddColorChoice(colorSub, "#F43F5E", ar ? "وردي ياقوتي" : "Crimson Rose");
        AddColorChoice(colorSub, "#10B981", ar ? "أخضر زمردي" : "Emerald");
        AddColorChoice(colorSub, "#F59E0B", ar ? "ذهبي" : "Amber");
        AddColorChoice(colorSub, "#E2E8F0", ar ? "فضي زجاجي" : "Glass Frost");
        menu.Items.Add(colorSub);

        var alignSub = new MenuFlyoutSubItem
        {
            Text = ar ? "موضع المجلد" : "Align Folder",
            Icon = new FontIcon { Glyph = "\uE755" }
        };
        AddEdgeChoice(alignSub, FolderAnchorEdge.Left, Loc.Shared.DockPosLeft);
        AddEdgeChoice(alignSub, FolderAnchorEdge.Right, Loc.Shared.DockPosRight);
        AddEdgeChoice(alignSub, FolderAnchorEdge.Top, Loc.Shared.DockPosTop);
        AddEdgeChoice(alignSub, FolderAnchorEdge.Bottom, Loc.Shared.DockPosBottom);
        menu.Items.Add(alignSub);

        var addItem = new MenuFlyoutItem
        {
            Text = ar ? "+ إضافة برنامج..." : "+ Add App...",
            Icon = new FontIcon { Glyph = "\uE710" }
        };
        addItem.Click += async (_, _) =>
        {
            string? path = await AppIconService.PickAppOrFileAsync(_handle);
            if (!string.IsNullOrWhiteSpace(path))
                HandleDroppedFiles([path]);
        };
        menu.Items.Add(addItem);

        menu.Items.Add(new MenuFlyoutSeparator());

        var removeItem = new MenuFlyoutItem
        {
            Text = Loc.Shared.TipRemoveDesktop,
            Icon = new FontIcon { Glyph = "\uE74D" }
        };
        removeItem.Click += (_, _) => RemoveRequested?.Invoke(_config.Id);
        menu.Items.Add(removeItem);

        menu.ShowAt(_root, new FlyoutShowOptions { Position = e.GetPosition(_root) });
    }

    private void ShowQuickRenameFlyout()
    {
        bool ar = Loc.Shared.IsArabic;
        GlassTheme theme = ThemeManager.Shared.Current;

        var box = new TextBox
        {
            Text = _config.Name,
            FontFamily = AppFonts.Ui,
            FontSize = 13,
            Width = 170,
            RequestedTheme = theme.ElementTheme
        };
        box.SelectAll();

        var okBtn = new Button
        {
            Content = ar ? "حفظ" : "Save",
            FontFamily = AppFonts.Ui,
            RequestedTheme = theme.ElementTheme
        };

        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Padding = new Thickness(4) };
        panel.Children.Add(box);
        panel.Children.Add(okBtn);

        var flyout = new Flyout
        {
            Content = panel,
            Placement = FlyoutPlacementMode.Bottom
        };
        NativeMethods.AttachTopMostPopupBehavior(flyout, DispatcherQueue, _handle);
        flyout.Opened += (_, _) =>
        {
            box.Focus(FocusState.Programmatic);
            box.SelectAll();
        };

        void Commit()
        {
            string trimmed = box.Text.Trim();
            if (!string.IsNullOrEmpty(trimmed))
            {
                _config.Name = trimmed;
                Title = $"Nasseq Folder — {trimmed}";
                AppSettings.Save();
                RefreshVisual();
                ItemsModified?.Invoke(_config.Id);
            }
            flyout.Hide();
        }

        okBtn.Click += (_, _) => Commit();
        box.KeyDown += (_, args) =>
        {
            if (args.Key == global::Windows.System.VirtualKey.Enter) Commit();
            else if (args.Key == global::Windows.System.VirtualKey.Escape) flyout.Hide();
        };

        flyout.ShowAt(_root);
    }

    private void AddEdgeChoice(MenuFlyoutSubItem parent, FolderAnchorEdge edge, string label)
    {
        var item = new MenuFlyoutItem { Text = label };
        item.Click += (_, _) => MoveToEdge(edge);
        parent.Items.Add(item);
    }

    private void AddStyleChoice(MenuFlyoutSubItem parent, FolderStyleKind kind, string label)
    {
        var item = new ToggleMenuFlyoutItem
        {
            Text = label,
            IsChecked = _config.Style == kind
        };
        item.Click += (_, _) =>
        {
            _config.Style = kind;
            AppSettings.Save();
            RefreshVisual();
            ItemsModified?.Invoke(_config.Id);
        };
        parent.Items.Add(item);
    }

    private void AddColorChoice(MenuFlyoutSubItem parent, string hex, string label)
    {
        var item = new ToggleMenuFlyoutItem
        {
            Text = label,
            IsChecked = string.Equals(_config.AccentHex, hex, StringComparison.OrdinalIgnoreCase)
        };
        item.Click += (_, _) =>
        {
            _config.AccentHex = hex;
            AppSettings.Save();
            RefreshVisual();
            ItemsModified?.Invoke(_config.Id);
        };
        parent.Items.Add(item);
    }

    private void SetupDragAndOpen()
    {
        _root.PointerPressed += (_, e) =>
        {
            if (e.Handled || !e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed)
                return;

            _pendingTileTarget = null;
            DependencyObject? cur = e.OriginalSource as DependencyObject;
            while (cur is not null)
            {
                if (cur is GlassPillButton) return;
                if (_pendingTileTarget is null && cur is Border b && b.Tag is string targetPath)
                    _pendingTileTarget = targetPath;
                cur = VisualTreeHelper.GetParent(cur);
            }

            if (NativeMethods.GetCursorPos(out _dragStartCursor))
            {
                _dragCandidate = true;
                _isDragging = false;
                _dragStartWindowPos = AppWindow.Position;
                _root.CapturePointer(e.Pointer);
            }
        };

        _root.PointerMoved += (_, e) =>
        {
            if (!_dragCandidate || AppSettings.Current.WidgetsLocked)
                return;
            if (!e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed) { FinishPointer(e.Pointer, false); return; }
            if (!NativeMethods.GetCursorPos(out var now)) return;

            int dx = now.X - _dragStartCursor.X;
            int dy = now.Y - _dragStartCursor.Y;
            if (!_isDragging)
            {
                if (Math.Abs(dx) < 5 && Math.Abs(dy) < 5) return;
                _isDragging = true;
            }
            AppWindow.Move(new PointInt32(_dragStartWindowPos.X + dx, _dragStartWindowPos.Y + dy));
        };

        _root.PointerReleased += (_, e) => FinishPointer(e.Pointer, !_isDragging);
        _root.PointerCaptureLost += (_, _) => { _dragCandidate = false; _isDragging = false; _pendingTileTarget = null; };
    }

    private void FinishPointer(Pointer pointer, bool wasClick)
    {
        bool wasDragged = _isDragging;
        string? tileTarget = _pendingTileTarget;
        _dragCandidate = false;
        _isDragging = false;
        _pendingTileTarget = null;
        try { _root.ReleasePointerCapture(pointer); } catch { }

        if (wasDragged)
        {
            var pos = AppWindow.Position;
            var (finalX, finalY) = DesktopIconGridService.SnapToDesktopGrid(pos.X, pos.Y, _lastWidthPx, _lastHeightPx);

            if (DesktopIconGridService.HasDesktopCollision(finalX, finalY, _lastWidthPx, _lastHeightPx, excludeFolderId: _config.Id))
            {
                if (!DesktopIconGridService.HasDesktopCollision(_dragStartWindowPos.X, _dragStartWindowPos.Y, _lastWidthPx, _lastHeightPx, excludeFolderId: _config.Id))
                {
                    finalX = _dragStartWindowPos.X;
                    finalY = _dragStartWindowPos.Y;
                }
                else
                {
                    (finalX, finalY) = DesktopIconGridService.FindFreeFolderSlot(_lastWidthPx, _lastHeightPx, _config.Id, finalX, finalY);
                }
            }

            if (finalX != pos.X || finalY != pos.Y)
                AppWindow.Move(new PointInt32(finalX, finalY));

            _config.X = finalX;
            _config.Y = finalY;
            AppSettings.Save();
        }
        else if (wasClick)
        {
            SoundService.PlayDroplet();
            if (!string.IsNullOrWhiteSpace(tileTarget))
                AppIconService.LaunchTarget(tileTarget);
            else
                OpenDrawer();
        }
    }

    private void ApplyTheme(GlassTheme theme, bool debounce)
    {
        if (_closed) return;
        _pendingTheme = theme;
        if (debounce) { _backdropDebounce.Stop(); _backdropDebounce.Start(); }
        else { _backdropDebounce.Stop(); _backdrop.UpdateTheme(theme); }

        _surface.Background = theme.CardFillBrush;
        _closeBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        VectorIcons.SetStroke(_closeIcon, theme.TextSecondaryBrush);
        ApplyTextForegrounds(_surface.Child, theme.TextPrimaryBrush);
    }

    private static void ApplyTextForegrounds(UIElement? el, SolidColorBrush fg)
    {
        if (el is TextBlock tb) tb.Foreground = fg;
        else if (el is Panel panel)
            foreach (UIElement c in panel.Children) ApplyTextForegrounds(c, fg);
        else if (el is Border b) ApplyTextForegrounds(b.Child, fg);
    }

    private static (int W, int H, double Corner) GetLogicalDimensions(FolderStyleKind style) => style switch
    {
        FolderStyleKind.NeonOrb => (124, 124, 62),
        FolderStyleKind.MinimalStrip => (288, 60, 29),
        FolderStyleKind.GlassCard => (240, 120, 24),
        _ => (152, 184, 28) // AppleGrid: 2x2 desktop icon grid cells footprint
    };
}

/// <summary>
/// Frosted pop-out drawer displaying all apps/shortcuts inside a Smart Glass Folder without black flicker.
/// </summary>
internal sealed class FolderDrawerWindow : Window
{
    private readonly SmartFolderConfig _config;
    private readonly nint _handle;
    private readonly CustomAcrylicBackdrop _backdrop;
    private readonly Grid _root;
    private readonly Border _frame;
    private readonly StackPanel _itemsHost;
    private readonly TextBlock _headerTxt;
    private int _wPx;
    private int _hPx;
    private int _appliedWPx;
    private int _appliedHPx;
    private readonly Action<GlassTheme> _onDrawerThemeChanged;

    public event Action? DrawerItemsModified;

    public FolderDrawerWindow(SmartFolderConfig config)
    {
        _config = config;
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _backdrop = new CustomAcrylicBackdrop(ThemeManager.Shared.Current);
        SystemBackdrop = _backdrop;

        var p = OverlappedPresenter.Create();
        p.SetBorderAndTitleBar(false, false);
        p.IsResizable = false;
        p.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(p);
        AppWindow.IsShownInSwitchers = false;
        NativeMethods.InstallBorderlessSubclass(_handle);

        _headerTxt = new TextBlock { Text = config.Name, FontFamily = AppFonts.Ui, FontSize = 14, FontWeight = FontWeights.Normal };
        _itemsHost = new StackPanel { Spacing = 8 };
        var stack = new StackPanel { Spacing = 12, Padding = new Thickness(16) };
        stack.Children.Add(_headerTxt);
        stack.Children.Add(_itemsHost);

        _frame = new Border { CornerRadius = new CornerRadius(24), BorderThickness = new Thickness(1.5), Child = stack };
        _root = new Grid { RequestedTheme = ElementTheme.Dark, UseLayoutRounding = true, Children = { _frame } };
        Content = _root;

        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated)
                AppWindow.Hide();
        };
        _onDrawerThemeChanged = t => DispatcherQueue.TryEnqueue(() => ApplyTheme(t));
        ThemeManager.Shared.ThemeChanged += _onDrawerThemeChanged;
        Closed += (_, _) => ThemeManager.Shared.ThemeChanged -= _onDrawerThemeChanged;
    }

    public void ShowNear(int parentX, int parentY, int parentW, int parentH)
    {
        GlassTheme theme = ThemeManager.Shared.Current;
        _headerTxt.Text = _config.Name;
        _itemsHost.Children.Clear();

        for (int i = 0; i < _config.Items.Count; i++)
        {
            int idx = i;
            SmartFolderItem item = _config.Items[i];
            var bmp = AppIconService.TryLoadExtractedIcon(item.Target);
            UIElement ico = bmp is not null
                ? new Image { Source = bmp, Width = 28, Height = 28, Stretch = Stretch.Uniform }
                : new FontIcon { FontFamily = new FontFamily("Segoe Fluent Icons"), Glyph = "\uE8B7", FontSize = 19, Foreground = theme.AccentBrush };

            var lbl = new TextBlock
            {
                Text = item.Label,
                FontFamily = AppFonts.Ui,
                FontSize = 13,
                Foreground = theme.TextPrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Left };
            row.Children.Add(ico);
            row.Children.Add(lbl);

            string target = item.Target;
            var btn = new GlassPillButton(row, item.Target, 12, new Thickness(12, 0, 12, 0), height: 40, hoverScale: 1.03f, liftY: 0f)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            btn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
            btn.Clicked += () =>
            {
                AppWindow.Hide();
                AppIconService.LaunchTarget(target);
            };
            btn.RightTapped += (_, e) =>
            {
                e.Handled = true;
                var m = new MenuFlyout();
                var rem = new MenuFlyoutItem
                {
                    Text = Loc.Shared.IsArabic ? "إزالة من المجلد" : "Remove from Folder",
                    Icon = new FontIcon { Glyph = "\uE74D" }
                };
                rem.Click += (_, _) =>
                {
                    if (idx >= 0 && idx < _config.Items.Count)
                    {
                        _config.Items.RemoveAt(idx);
                        AppSettings.Save();
                        DrawerItemsModified?.Invoke();
                        AppWindow.Hide();
                    }
                };
                m.Items.Add(rem);
                m.ShowAt(btn, new FlyoutShowOptions { Position = e.GetPosition(btn) });
            };
            _itemsHost.Children.Add(btn);
        }

        double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;
        int logW = 256;
        int logH = 68 + Math.Max(1, _config.Items.Count) * 48;
        _wPx = (int)Math.Round(logW * scale);
        _hPx = (int)Math.Round(logH * scale);

        NativeMethods.GetDockSafeWorkArea(_handle, useCursorIfZero: true, out int areaL, out int areaT, out int areaW, out int areaH);
        int x = Math.Clamp(parentX + (parentW - _wPx) / 2, areaL + 8, Math.Max(areaL + 8, areaL + areaW - _wPx - 8));
        int y = parentY + parentH + 8 + _hPx <= areaT + areaH
            ? parentY + parentH + 8
            : Math.Max(areaT + 8, parentY - _hPx - 8);

        ApplyTheme(theme);

        // Cloak briefly so WinUI Acrylic renders its first frame off-screen (eliminates black flicker!)
        NativeMethods.SetWindowCloaked(_handle, true);
        AppWindow.MoveAndResize(new RectInt32(x, y, _wPx, _hPx));
        AppWindow.Show(true);
        if (_wPx != _appliedWPx || _hPx != _appliedHPx)
        {
            _appliedWPx = _wPx;
            _appliedHPx = _hPx;
            NativeMethods.ApplyRoundedGlassFrame(_handle, _wPx, _hPx, (int)Math.Round(24 * scale));
        }
        Activate();
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => NativeMethods.SetWindowCloaked(_handle, false));
    }

    private void ApplyTheme(GlassTheme theme)
    {
        _backdrop.UpdateTheme(theme);
        _frame.Background = theme.CardElevatedBrush;
        _frame.BorderBrush = theme.AccentBorderBrush;
        _headerTxt.Foreground = theme.TextPrimaryBrush;
    }
}
