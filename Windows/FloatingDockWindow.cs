using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Windows;

/// <summary>
/// Desktop-layer (Layer 1) frameless Apple/Glass Floating Dock & Sidebar Nav with larger unclipped icons,
/// screen-clamped layout, smooth edge auto-hide animation, rich right-click context menus,
/// and Desktop/Explorer drag-and-drop support.
/// </summary>
internal sealed class FloatingDockWindow : Window
{
    private readonly nint _handle;
    private readonly CustomAcrylicBackdrop _backdrop;
    private readonly DispatcherQueueTimer _pollTimer;
    private readonly DispatcherQueueTimer _backdropDebounce;
    private readonly DispatcherQueueTimer _edgeAutoHideTimer;
    private readonly DispatcherQueueTimer _peekAnimTimer;

    private readonly Grid _root;
    private readonly Border _outerBorder;
    private readonly StackPanel _itemsRow;
    private readonly List<DockItem> _items = [];

    private GlassTheme _pendingTheme;
    private bool _enabled;
    private bool _isPeeking;
    private bool _closed;
    private int _lastWidthPx;
    private int _lastHeightPx;
    private int _lastCornerPx;
    private int _lastWorkL;
    private int _lastWorkT;
    private int _lastWorkW;
    private int _lastWorkH;
    private readonly Action<GlassTheme> _onThemeChanged;
    private readonly Action<AppLanguage> _onLangChanged;

    // Smooth edge slide animation state
    private int _animStartX;
    private int _animStartY;
    private int _animTargetX;
    private int _animTargetY;
    private long _animStartMs;
    private const double AnimDurationMs = 210.0;

    private bool _dragCandidate;
    private bool _isDragging;
    private NativeMethods.Win32Point _dragStartCursor;
    private PointInt32 _dragStartWindowPos;

    public static (bool Visible, int Left, int Top, int Right, int Bottom) CurrentDockBounds { get; private set; }

    public event Action? OpenSwitcherRequested;
    public event Action? OpenMediaSwitcherRequested;
    public event Action? ToggleHubRequested;
    public event Action? OpenCustomizeRequested;
    public event Action? DockAppsModified;
    public event Action? DockGeometryChanged;

    public FloatingDockWindow()
    {
        Title = "Nasseq Dock";
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        string icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Branding", "nasseq.ico");
        if (File.Exists(icoPath))
            AppWindow.SetIcon(icoPath);

        _pendingTheme = ThemeManager.Shared.Current;
        _backdrop = new CustomAcrylicBackdrop(_pendingTheme);
        SystemBackdrop = _backdrop;

        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = false;
        presenter.IsMinimizable = false;
        presenter.IsMaximizable = false;
        presenter.IsAlwaysOnTop = false; // Layer 1: stays cleanly on Desktop behind normal app windows
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;

        NativeMethods.InstallBorderlessSubclass(_handle);
        NativeMethods.PinToDesktopLayer(_handle);
        NativeMethods.EnableFileDrop(_handle, paths => DispatcherQueue.TryEnqueue(() => HandleDroppedFiles(paths)));

        _itemsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        _outerBorder = new Border
        {
            CornerRadius = new CornerRadius(24),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(15, 12, 15, 10),
            Child = _itemsRow
        };
        _outerBorder.RightTapped += OnBackgroundRightTapped;

        _root = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            UseLayoutRounding = true,
            AllowDrop = true,
            Children = { _outerBorder }
        };
        _root.DragOver += (_, e) =>
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.Handled = true;
        };
        _root.Drop += async (_, e) =>
        {
            if (e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                var storageItems = await e.DataView.GetStorageItemsAsync();
                var paths = new List<string>(storageItems.Count);
                foreach (var st in storageItems)
                {
                    if (!string.IsNullOrWhiteSpace(st.Path))
                        paths.Add(st.Path);
                }
                if (paths.Count > 0)
                    HandleDroppedFiles([.. paths]);
            }
        };

        SetupFreeDrag();
        Content = _root;

        _pollTimer = DispatcherQueue.CreateTimer();
        _pollTimer.Interval = TimeSpan.FromSeconds(2);
        _pollTimer.Tick += (_, _) => RefreshRunningDots();

        _edgeAutoHideTimer = DispatcherQueue.CreateTimer();
        _edgeAutoHideTimer.Interval = TimeSpan.FromMilliseconds(90);
        _edgeAutoHideTimer.Tick += (_, _) => CheckEdgePeek();

        _peekAnimTimer = DispatcherQueue.CreateTimer();
        _peekAnimTimer.Interval = TimeSpan.FromMilliseconds(15);
        _peekAnimTimer.Tick += (_, _) => StepPeekAnimation();

        _backdropDebounce = DispatcherQueue.CreateTimer();
        _backdropDebounce.Interval = TimeSpan.FromMilliseconds(55);
        _backdropDebounce.IsRepeating = false;
        _backdropDebounce.Tick += (_, _) => _backdrop.UpdateTheme(_pendingTheme);

        _onThemeChanged = theme => DispatcherQueue.TryEnqueue(() => { if (!_closed) ApplyTheme(theme, debounceBackdrop: true); });
        _onLangChanged = _ => DispatcherQueue.TryEnqueue(() => { if (!_closed) RebuildDock(); });
        ThemeManager.Shared.ThemeChanged += _onThemeChanged;
        Loc.Shared.LanguageChanged += _onLangChanged;
        Activated += (_, _) =>
        {
            if (_enabled && !_closed)
                NativeMethods.SendToDesktopBottom(_handle);
        };
        Closed += (_, _) => CleanupResources();

        RebuildDock();
    }

    public void DisposeWindow()
    {
        if (_closed)
            return;
        CleanupResources();
        try { AppWindow?.Hide(); } catch { }
        try { Close(); } catch { }
    }

    private void CleanupResources()
    {
        if (_closed)
            return;
        _closed = true;
        _pollTimer.Stop();
        _edgeAutoHideTimer.Stop();
        _peekAnimTimer.Stop();
        _backdropDebounce.Stop();
        ThemeManager.Shared.ThemeChanged -= _onThemeChanged;
        Loc.Shared.LanguageChanged -= _onLangChanged;
        CurrentDockBounds = (false, 0, 0, 0, 0);
        NativeMethods.UnpinFromDesktopLayer(_handle);
        NativeMethods.RemoveFileDrop(_handle);
    }

    private void HandleDroppedFiles(string[] paths)
    {
        bool added = false;
        foreach (string path in paths)
        {
            if (string.IsNullOrWhiteSpace(path))
                continue;
            if (AppSettings.Current.DockApps.Exists(a => string.Equals(a.Target, path, StringComparison.OrdinalIgnoreCase)))
                continue;

            string name = AppIconService.InferDisplayName(path);
            AppSettings.Current.DockApps.Add(new DockAppEntry
            {
                Name = name,
                Target = path,
                ProcessHint = name,
                Glyph = Directory.Exists(path) ? "\uE8B7" : "\uE756"
            });
            added = true;
        }

        if (added)
        {
            AppSettings.Save();
            SoundService.PlayDroplet();
            RebuildDock();
            DockAppsModified?.Invoke();
        }
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        if (enabled)
        {
            RebuildDock();
            AppWindow.Show(false);
            if (_lastWidthPx > 0)
                NativeMethods.ApplyRoundedGlassFrame(_handle, _lastWidthPx, _lastHeightPx, _lastCornerPx);
            NativeMethods.SendToDesktopBottom(_handle);
            _pollTimer.Start();
            if (AppSettings.Current.DockAutoHide)
                _edgeAutoHideTimer.Start();
            else
                _edgeAutoHideTimer.Stop();
            RefreshRunningDots();
        }
        else
        {
            _pollTimer.Stop();
            _edgeAutoHideTimer.Stop();
            _peekAnimTimer.Stop();
            CurrentDockBounds = default;
            AppWindow.Hide();
            DockGeometryChanged?.Invoke();
        }
    }

    public void RebuildDock()
    {
        var cfg = AppSettings.Current;
        DockPosition pos = Enum.TryParse<DockPosition>(cfg.DockPosition, out var p) ? p : DockPosition.Bottom;
        DockVisualStyle style = Enum.TryParse<DockVisualStyle>(cfg.DockVisualStyle, out var s) ? s : DockVisualStyle.FloatingCapsule;
        bool isVertical = pos is DockPosition.Left or DockPosition.Right;

        NativeMethods.GetDockSafeWorkArea(
            pos == DockPosition.Free ? _handle : 0,
            useCursorIfZero: false,
            out int areaL, out int areaT, out int areaW, out int areaH);
        _lastWorkL = areaL;
        _lastWorkT = areaT;
        _lastWorkW = areaW;
        _lastWorkH = areaH;
        double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;

        int totalItems = 3 + cfg.DockApps.Count;
        double spacing = style == DockVisualStyle.MinimalRail ? 1 : 2;
        double slotExtraMain = isVertical ? 12 : 12; // Margin around button so hover scale/lift never clips
        Thickness pad = isVertical
            ? new Thickness(8, 10, 8, 10)
            : (style == DockVisualStyle.MinimalRail ? new Thickness(8, 4, 8, 5) : new Thickness(10, 5, 10, 6));
        double padH = pad.Left + pad.Right;
        double padV = pad.Top + pad.Bottom;

        double scaleFactor = Math.Clamp(cfg.DockIconScale, 0.8f, 1.45f);
        double desiredBtnSize = Math.Round((style == DockVisualStyle.MinimalRail ? 44 : 50) * scaleFactor);

        // Guarantee every item (including its hover headroom margin) fits strictly inside screen working area
        double maxSpanLogical = ((isVertical ? areaH : areaW) / scale) - 32.0;
        double fixedPadding = isVertical ? padV : padH;
        double maxBtnForScreen = Math.Floor((maxSpanLogical - fixedPadding - Math.Max(0, totalItems - 1) * spacing) / Math.Max(1, totalItems)) - slotExtraMain;
        double btnSize = Math.Clamp(Math.Min(desiredBtnSize, maxBtnForScreen), 26.0, 74.0);

        float hoverScale = style == DockVisualStyle.AppleDock ? 1.12f : 1.08f;
        float liftY = isVertical ? 0f : -2f;

        _itemsRow.Children.Clear();
        _items.Clear();
        _itemsRow.Orientation = isVertical ? Orientation.Vertical : Orientation.Horizontal;
        _itemsRow.Spacing = spacing;

        double vecPrimary = Math.Round(btnSize * 0.44);
        double vecBrand = Math.Round(btnSize * 0.62);

        _items.Add(CreateVectorItem(VectorIcons.Switcher(vecPrimary), Loc.Shared.TipSwitcher, null, appIndex: -1, isPrimary: true, tintVector: true, isVertical, btnSize, hoverScale, liftY, () => OpenSwitcherRequested?.Invoke()));
        _items.Add(CreateVectorItem(VectorIcons.NasseqMark(vecBrand), Loc.Shared.TipHub, null, appIndex: -1, isPrimary: false, tintVector: false, isVertical, btnSize, hoverScale, liftY, () => ToggleHubRequested?.Invoke()));
        _items.Add(CreateVectorItem(VectorIcons.MusicNote(vecPrimary), Loc.Shared.TrayOpenMediaSwitcher, null, appIndex: -1, isPrimary: false, tintVector: true, isVertical, btnSize, hoverScale, liftY, () => OpenMediaSwitcherRequested?.Invoke()));

        for (int i = 0; i < cfg.DockApps.Count; i++)
        {
            int appIdx = i;
            DockAppEntry app = cfg.DockApps[i];
            string target = app.Target;
            string name = app.Name;
            string proc = app.ProcessHint;
            BitmapImage? realIcon = AppIconService.TryLoadExtractedIcon(target);
            if (realIcon is not null)
            {
                double imgSize = Math.Round(btnSize * 0.72);
                var img = new Image
                {
                    Source = realIcon,
                    Width = imgSize,
                    Height = imgSize,
                    Stretch = Stretch.Uniform
                };
                _items.Add(CreateCustomImageItem(img, name, proc, appIdx, isVertical, btnSize, hoverScale, liftY, () => AppIconService.LaunchTarget(target)));
            }
            else
            {
                string glyph = string.IsNullOrWhiteSpace(app.Glyph)
                    ? (Directory.Exists(target) ? "\uE8B7" : "\uE756")
                    : app.Glyph;
                _items.Add(CreateGlyphItem(glyph, name, proc, appIdx, isVertical, btnSize, hoverScale, liftY, () => AppIconService.LaunchTarget(target)));
            }
        }

        foreach (DockItem item in _items)
            _itemsRow.Children.Add(item.Container);

        double cornerLogical = style switch
        {
            DockVisualStyle.AppleDock => 22,
            DockVisualStyle.MinimalRail => 16,
            DockVisualStyle.SidebarNav => 20,
            _ => 24
        };
        _outerBorder.CornerRadius = new CornerRadius(cornerLogical);
        _outerBorder.Padding = pad;

        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        LayoutAndPosition(pos, style, btnSize, spacing, padH, padV, cornerLogical, isVertical, areaL, areaT, areaW, areaH, scale, animateSlide: false);

        if (_enabled)
        {
            if (cfg.DockAutoHide) _edgeAutoHideTimer.Start();
            else _edgeAutoHideTimer.Stop();
        }
    }

    private (int X, int Y) ComputeTargetPosition(
        DockPosition pos, int widthPx, int heightPx,
        int areaL, int areaT, int areaW, int areaH, double scale, bool peeking)
    {
        int marginPx = (int)Math.Round(12 * scale);
        int areaR = areaL + areaW;
        int areaB = areaT + areaH;

        int x, y;
        switch (pos)
        {
            case DockPosition.Top:
                x = areaL + (areaW - widthPx) / 2;
                y = areaT + marginPx;
                break;
            case DockPosition.Left:
                x = areaL + marginPx;
                y = areaT + (areaH - heightPx) / 2;
                break;
            case DockPosition.Right:
                x = areaR - widthPx - marginPx;
                y = areaT + (areaH - heightPx) / 2;
                break;
            case DockPosition.Free when AppSettings.Current.DockFreeX >= 0 && AppSettings.Current.DockFreeY >= 0:
                x = Math.Clamp(AppSettings.Current.DockFreeX, areaL + 10, Math.Max(areaL + 10, areaR - widthPx - 10));
                y = Math.Clamp(AppSettings.Current.DockFreeY, areaT + 10, Math.Max(areaT + 10, areaB - heightPx - 10));
                break;
            default:
                x = areaL + (areaW - widthPx) / 2;
                y = areaB - heightPx - marginPx;
                break;
        }

        // Strict screen clamp when visible
        x = Math.Clamp(x, areaL + 10, Math.Max(areaL + 10, areaR - widthPx - 10));
        y = Math.Clamp(y, areaT + 10, Math.Max(areaT + 10, areaB - heightPx - 10));

        if (AppSettings.Current.DockAutoHide && !peeking && pos != DockPosition.Free)
        {
            int peek = (int)Math.Round(7 * scale);
            if (pos == DockPosition.Left) x = areaL - widthPx + peek;
            else if (pos == DockPosition.Right) x = areaR - peek;
            else if (pos == DockPosition.Top) y = areaT - heightPx + peek;
            else if (pos == DockPosition.Bottom) y = areaB - peek;
        }

        return (x, y);
    }

    private void LayoutAndPosition(
        DockPosition pos, DockVisualStyle style, double btnSize, double spacing,
        double padH, double padV, double cornerLogical, bool isVertical,
        int areaL, int areaT, int areaW, int areaH, double scale, bool animateSlide)
    {
        int count = Math.Max(1, _items.Count);
        double cellW = isVertical ? (btnSize + 22) : (btnSize + 12);
        double cellH = isVertical ? (btnSize + 12) : (btnSize + 18);

        double logicalW = isVertical
            ? cellW + padH + (style == DockVisualStyle.SidebarNav ? 4 : 0)
            : count * cellW + (count - 1) * spacing + padH;
        double logicalH = isVertical
            ? count * cellH + (count - 1) * spacing + padV
            : cellH + padV;

        int newW = Math.Min((int)Math.Round(logicalW * scale), areaW - 20);
        int newH = Math.Min((int)Math.Round(logicalH * scale), areaH - 20);
        int newCorner = (int)Math.Round(cornerLogical * scale);
        bool sizeChanged = newW != _lastWidthPx || newH != _lastHeightPx || newCorner != _lastCornerPx;

        _lastWidthPx = newW;
        _lastHeightPx = newH;
        _lastCornerPx = newCorner;

        var (targetX, targetY) = ComputeTargetPosition(pos, newW, newH, areaL, areaT, areaW, areaH, scale, _isPeeking);

        if (animateSlide && !sizeChanged && _enabled)
        {
            StartSlideAnimation(targetX, targetY);
            return;
        }

        _peekAnimTimer.Stop();
        AppWindow.MoveAndResize(new RectInt32(targetX, targetY, _lastWidthPx, _lastHeightPx));
        if (_enabled && sizeChanged)
            NativeMethods.ApplyRoundedGlassFrame(_handle, _lastWidthPx, _lastHeightPx, _lastCornerPx);
        if (_enabled)
        {
            NativeMethods.SendToDesktopBottom(_handle);
            var (fullX, fullY) = ComputeTargetPosition(pos, newW, newH, areaL, areaT, areaW, areaH, scale, peeking: true);
            CurrentDockBounds = (true, fullX, fullY, fullX + _lastWidthPx, fullY + _lastHeightPx);
            DockGeometryChanged?.Invoke();
        }
    }

    private void StartSlideAnimation(int targetX, int targetY)
    {
        var cur = AppWindow.Position;
        if (cur.X == targetX && cur.Y == targetY)
            return;

        _animStartX = cur.X;
        _animStartY = cur.Y;
        _animTargetX = targetX;
        _animTargetY = targetY;
        _animStartMs = Environment.TickCount64;
        if (!_peekAnimTimer.IsRunning)
            _peekAnimTimer.Start();
    }

    private void StepPeekAnimation()
    {
        double elapsed = Environment.TickCount64 - _animStartMs;
        double t = Math.Clamp(elapsed / AnimDurationMs, 0.0, 1.0);
        // Smooth cubic ease-out
        double ease = 1.0 - Math.Pow(1.0 - t, 3);

        int x = (int)Math.Round(_animStartX + (_animTargetX - _animStartX) * ease);
        int y = (int)Math.Round(_animStartY + (_animTargetY - _animStartY) * ease);

        NativeMethods.SetWindowPos(_handle, (nint)1 /* HWND_BOTTOM */, x, y, 0, 0,
            NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate);

        if (t >= 1.0)
            _peekAnimTimer.Stop();
    }

    private void CheckEdgePeek()
    {
        if (!_enabled || !AppSettings.Current.DockAutoHide)
            return;
        if (!NativeMethods.GetCursorPos(out var pt))
            return;

        DockPosition pos = Enum.TryParse<DockPosition>(AppSettings.Current.DockPosition, out var p) ? p : DockPosition.Bottom;
        if (pos == DockPosition.Free)
            return;

        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        int areaR = areaL + areaW;
        int areaB = areaT + areaH;
        var cur = AppWindow.Position;

        bool insideWindow = pt.X >= cur.X - 18 && pt.X <= cur.X + _lastWidthPx + 18 &&
                            pt.Y >= cur.Y - 18 && pt.Y <= cur.Y + _lastHeightPx + 18;
        bool nearEdge = pos switch
        {
            DockPosition.Left => pt.X <= areaL + 20,
            DockPosition.Right => pt.X >= areaR - 20,
            DockPosition.Top => pt.Y <= areaT + 20,
            _ => pt.Y >= areaB - 20
        };

        bool nextPeek = insideWindow || nearEdge;
        if (nextPeek != _isPeeking)
        {
            _isPeeking = nextPeek;
            double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;
            var (tx, ty) = ComputeTargetPosition(pos, _lastWidthPx, _lastHeightPx, areaL, areaT, areaW, areaH, scale, _isPeeking);
            StartSlideAnimation(tx, ty);
        }
    }

    private void OnBackgroundRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        e.Handled = true;
        ShowDockBackgroundMenu(sender as FrameworkElement ?? _outerBorder, e.GetPosition(sender as UIElement ?? _outerBorder));
    }

    private void ShowDockBackgroundMenu(FrameworkElement target, global::Windows.Foundation.Point pt)
    {
        bool ar = Loc.Shared.IsArabic;
        var menu = new MenuFlyout();
        NativeMethods.AttachTopMostPopupBehavior(menu, DispatcherQueue, _handle);

        // Position sub-menu
        var posSub = new MenuFlyoutSubItem
        {
            Text = ar ? "موضع الشريط" : "Dock Position",
            Icon = new FontIcon { Glyph = "\uE755" }
        };
        AddPositionMenuItem(posSub, DockPosition.Bottom, Loc.Shared.DockPosBottom);
        AddPositionMenuItem(posSub, DockPosition.Left, Loc.Shared.DockPosLeft);
        AddPositionMenuItem(posSub, DockPosition.Right, Loc.Shared.DockPosRight);
        AddPositionMenuItem(posSub, DockPosition.Top, Loc.Shared.DockPosTop);
        AddPositionMenuItem(posSub, DockPosition.Free, Loc.Shared.DockPosFree);
        menu.Items.Add(posSub);

        // Visual style sub-menu
        var styleSub = new MenuFlyoutSubItem
        {
            Text = ar ? "شكل الشريط" : "Dock Style",
            Icon = new FontIcon { Glyph = "\uE790" }
        };
        AddStyleMenuItem(styleSub, DockVisualStyle.AppleDock, Loc.Shared.DockStyleApple);
        AddStyleMenuItem(styleSub, DockVisualStyle.FloatingCapsule, Loc.Shared.DockStyleCapsule);
        AddStyleMenuItem(styleSub, DockVisualStyle.SidebarNav, Loc.Shared.DockStyleSidebar);
        AddStyleMenuItem(styleSub, DockVisualStyle.MinimalRail, Loc.Shared.DockStyleMinimal);
        menu.Items.Add(styleSub);

        // Icon Size sub-menu
        var sizeSub = new MenuFlyoutSubItem
        {
            Text = ar ? "حجم الأيقونات" : "Icon Size",
            Icon = new FontIcon { Glyph = "\uE740" }
        };
        AddSizeMenuItem(sizeSub, 0.85f, ar ? "صغير" : "Small");
        AddSizeMenuItem(sizeSub, 1.0f, ar ? "متوسط (افتراضي)" : "Medium (Default)");
        AddSizeMenuItem(sizeSub, 1.18f, ar ? "كبير" : "Large");
        AddSizeMenuItem(sizeSub, 1.35f, ar ? "كبير جداً" : "Extra Large");
        menu.Items.Add(sizeSub);

        var autoHideItem = new ToggleMenuFlyoutItem
        {
            Text = Loc.Shared.DockAutoHideLbl,
            IsChecked = AppSettings.Current.DockAutoHide
        };
        autoHideItem.Click += (_, _) =>
        {
            AppSettings.Current.DockAutoHide = !AppSettings.Current.DockAutoHide;
            _isPeeking = false;
            AppSettings.Save();
            RebuildDock();
            DockAppsModified?.Invoke();
        };
        menu.Items.Add(autoHideItem);

        menu.Items.Add(new MenuFlyoutSeparator());

        var addAppItem = new MenuFlyoutItem
        {
            Text = Loc.Shared.DockAddAppBtn,
            Icon = new FontIcon { Glyph = "\uE710" }
        };
        addAppItem.Click += async (_, _) =>
        {
            string? path = await AppIconService.PickAppOrFileAsync(_handle);
            if (!string.IsNullOrWhiteSpace(path))
                HandleDroppedFiles([path]);
        };
        menu.Items.Add(addAppItem);

        var openCustItem = new MenuFlyoutItem
        {
            Text = ar ? "فتح إعدادات التخصيص..." : "Open Customize Settings...",
            Icon = new FontIcon { Glyph = "\uE713" }
        };
        openCustItem.Click += (_, _) => OpenCustomizeRequested?.Invoke();
        menu.Items.Add(openCustItem);

        menu.ShowAt(target, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = pt });
    }

    private void ShowDockItemContextMenu(int appIndex, Action onOpen, FrameworkElement target, global::Windows.Foundation.Point pt)
    {
        bool ar = Loc.Shared.IsArabic;
        var menu = new MenuFlyout();
        NativeMethods.AttachTopMostPopupBehavior(menu, DispatcherQueue, _handle);

        var openItem = new MenuFlyoutItem
        {
            Text = ar ? "فتح" : "Open",
            Icon = new FontIcon { Glyph = "\uE8A7" }
        };
        openItem.Click += (_, _) => onOpen();
        menu.Items.Add(openItem);

        var apps = AppSettings.Current.DockApps;
        if (appIndex >= 0 && appIndex < apps.Count)
        {
            DockAppEntry entry = apps[appIndex];
            string targetPath = entry.Target;

            if (!targetPath.StartsWith("http", StringComparison.OrdinalIgnoreCase) &&
                !targetPath.Contains(':') || File.Exists(targetPath) || Directory.Exists(targetPath))
            {
                if (File.Exists(targetPath) || Directory.Exists(targetPath))
                {
                    var locItem = new MenuFlyoutItem
                    {
                        Text = ar ? "فتح موقع الملف" : "Open File Location",
                        Icon = new FontIcon { Glyph = "\uE8DA" }
                    };
                    locItem.Click += (_, _) =>
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{targetPath}\"") { UseShellExecute = true });
                        }
                        catch { }
                    };
                    menu.Items.Add(locItem);
                }
            }

            menu.Items.Add(new MenuFlyoutSeparator());

            if (appIndex > 0)
            {
                var movePrev = new MenuFlyoutItem
                {
                    Text = ar ? "نقل للخلف" : "Move Earlier",
                    Icon = new FontIcon { Glyph = "\uE76B" }
                };
                movePrev.Click += (_, _) =>
                {
                    (apps[appIndex - 1], apps[appIndex]) = (apps[appIndex], apps[appIndex - 1]);
                    AppSettings.Save();
                    RebuildDock();
                    DockAppsModified?.Invoke();
                };
                menu.Items.Add(movePrev);
            }

            if (appIndex < apps.Count - 1)
            {
                var moveNext = new MenuFlyoutItem
                {
                    Text = ar ? "نقل للأمام" : "Move Later",
                    Icon = new FontIcon { Glyph = "\uE76C" }
                };
                moveNext.Click += (_, _) =>
                {
                    (apps[appIndex + 1], apps[appIndex]) = (apps[appIndex], apps[appIndex + 1]);
                    AppSettings.Save();
                    RebuildDock();
                    DockAppsModified?.Invoke();
                };
                menu.Items.Add(moveNext);
            }

            var removeItem = new MenuFlyoutItem
            {
                Text = ar ? "إزالة من الشريط" : "Remove from Dock",
                Icon = new FontIcon { Glyph = "\uE74D" }
            };
            removeItem.Click += (_, _) =>
            {
                if (appIndex >= 0 && appIndex < AppSettings.Current.DockApps.Count)
                {
                    AppSettings.Current.DockApps.RemoveAt(appIndex);
                    AppSettings.Save();
                    RebuildDock();
                    DockAppsModified?.Invoke();
                }
            };
            menu.Items.Add(removeItem);
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        var dockMenu = new MenuFlyoutItem
        {
            Text = ar ? "إعدادات الشريط..." : "Dock Settings...",
            Icon = new FontIcon { Glyph = "\uE713" }
        };
        dockMenu.Click += (_, _) => OpenCustomizeRequested?.Invoke();
        menu.Items.Add(dockMenu);

        menu.ShowAt(target, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = pt });
    }

    private void AddPositionMenuItem(MenuFlyoutSubItem parent, DockPosition pos, string label)
    {
        var item = new ToggleMenuFlyoutItem
        {
            Text = label,
            IsChecked = string.Equals(AppSettings.Current.DockPosition, pos.ToString(), StringComparison.OrdinalIgnoreCase)
        };
        item.Click += (_, _) =>
        {
            AppSettings.Current.DockPosition = pos.ToString();
            _isPeeking = false;
            AppSettings.Save();
            RebuildDock();
            DockAppsModified?.Invoke();
        };
        parent.Items.Add(item);
    }

    private void AddStyleMenuItem(MenuFlyoutSubItem parent, DockVisualStyle style, string label)
    {
        var item = new ToggleMenuFlyoutItem
        {
            Text = label,
            IsChecked = string.Equals(AppSettings.Current.DockVisualStyle, style.ToString(), StringComparison.OrdinalIgnoreCase)
        };
        item.Click += (_, _) =>
        {
            AppSettings.Current.DockVisualStyle = style.ToString();
            AppSettings.Save();
            RebuildDock();
            DockAppsModified?.Invoke();
        };
        parent.Items.Add(item);
    }

    private void AddSizeMenuItem(MenuFlyoutSubItem parent, float scaleVal, string label)
    {
        var item = new ToggleMenuFlyoutItem
        {
            Text = label,
            IsChecked = Math.Abs(AppSettings.Current.DockIconScale - scaleVal) < 0.08f
        };
        item.Click += (_, _) =>
        {
            AppSettings.Current.DockIconScale = scaleVal;
            AppSettings.Save();
            RebuildDock();
            DockAppsModified?.Invoke();
        };
        parent.Items.Add(item);
    }

    private void SetupFreeDrag()
    {
        _root.PointerPressed += (_, e) =>
        {
            // Only allow free mouse drag when DockPosition is explicitly set to Free inside the app
            if (!string.Equals(AppSettings.Current.DockPosition, nameof(DockPosition.Free), StringComparison.OrdinalIgnoreCase))
                return;
            if (e.Handled || !e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed)
                return;
            DependencyObject? cur = e.OriginalSource as DependencyObject;
            while (cur is not null)
            {
                if (cur is GlassPillButton) return;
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
            if (!_dragCandidate) return;
            if (!e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed) { FinishDrag(e.Pointer); return; }
            if (!NativeMethods.GetCursorPos(out var now)) return;

            int dx = now.X - _dragStartCursor.X;
            int dy = now.Y - _dragStartCursor.Y;
            if (!_isDragging)
            {
                if (Math.Abs(dx) < 5 && Math.Abs(dy) < 5) return;
                _isDragging = true;
            }

            NativeMethods.GetDockSafeWorkArea(_handle, useCursorIfZero: true, out int mL, out int mT, out int mW, out int mH);
            int targetX = Math.Clamp(_dragStartWindowPos.X + dx, mL + 8, Math.Max(mL + 8, mL + mW - _lastWidthPx - 8));
            int targetY = Math.Clamp(_dragStartWindowPos.Y + dy, mT + 8, Math.Max(mT + 8, mT + mH - _lastHeightPx - 8));
            AppWindow.Move(new PointInt32(targetX, targetY));
        };

        _root.PointerReleased += (_, e) => FinishDrag(e.Pointer);
        _root.PointerCaptureLost += (_, _) => { _dragCandidate = false; _isDragging = false; };
    }

    private void FinishDrag(Pointer pointer)
    {
        bool was = _isDragging;
        _dragCandidate = false;
        _isDragging = false;
        try { _root.ReleasePointerCapture(pointer); } catch { }
        if (was)
        {
            NativeMethods.GetDockSafeWorkArea(_handle, useCursorIfZero: true, out int areaL, out int areaT, out int areaW, out int areaH);
            var pos = AppWindow.Position;
            int clampedX = Math.Clamp(pos.X, areaL + 8, Math.Max(areaL + 8, areaL + areaW - _lastWidthPx - 8));
            int clampedY = Math.Clamp(pos.Y, areaT + 8, Math.Max(areaT + 8, areaT + areaH - _lastHeightPx - 8));
            if (clampedX != pos.X || clampedY != pos.Y)
                AppWindow.Move(new PointInt32(clampedX, clampedY));

            AppSettings.Current.DockPosition = DockPosition.Free.ToString();
            AppSettings.Current.DockFreeX = clampedX;
            AppSettings.Current.DockFreeY = clampedY;
            AppSettings.Save();
            CurrentDockBounds = (_enabled, clampedX, clampedY, clampedX + _lastWidthPx, clampedY + _lastHeightPx);
            DockAppsModified?.Invoke();
            DockGeometryChanged?.Invoke();
        }
    }

    private void RefreshRunningDots()
    {
        if (!AppWindow.IsVisible)
            return;

        DockPosition curPos = Enum.TryParse<DockPosition>(AppSettings.Current.DockPosition, out var dp) ? dp : DockPosition.Bottom;
        NativeMethods.GetDockSafeWorkArea(
            curPos == DockPosition.Free ? _handle : 0,
            useCursorIfZero: false,
            out int wl, out int wt, out int ww, out int wh);
        if (wl != _lastWorkL || wt != _lastWorkT || ww != _lastWorkW || wh != _lastWorkH)
        {
            RebuildDock();
            return;
        }

        var openProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (WindowEntry win in WindowCatalog.GetOpenWindows())
            openProcs.Add(win.ProcessName);

        foreach (DockItem item in _items)
        {
            if (string.IsNullOrEmpty(item.ProcessMatch))
            {
                item.Dot.Opacity = 0;
                continue;
            }

            bool active = false;
            foreach (string candidate in item.ProcessMatch.Split('|'))
            {
                if (openProcs.Contains(candidate.Trim()))
                {
                    active = true;
                    break;
                }
            }
            item.Dot.Opacity = active ? 1.0 : 0.0;
        }
    }

    private void ApplyTheme(GlassTheme theme, bool debounceBackdrop)
    {
        _pendingTheme = theme;
        if (debounceBackdrop)
        {
            _backdropDebounce.Stop();
            _backdropDebounce.Start();
        }
        else
        {
            _backdropDebounce.Stop();
            _backdrop.UpdateTheme(theme);
        }

        _outerBorder.Background = theme.CardFillBrush;

        var transparent = new SolidColorBrush(Colors.Transparent);
        var zeroThickness = new Thickness(0);
        foreach (DockItem item in _items)
        {
            item.Button.SetAppearance(
                item.IsPrimary ? theme.AccentGlowBrush : transparent,
                transparent,
                zeroThickness);

            if (item.VectorIcon is not null && item.TintVector)
                VectorIcons.SetStroke(item.VectorIcon, item.IsPrimary ? theme.AccentBrush : theme.TextPrimaryBrush);
            else if (item.FontIcon is not null)
                item.FontIcon.Foreground = theme.TextPrimaryBrush;

            item.Dot.Background = theme.AccentBrush;
        }
    }

    private DockItem CreateVectorItem(FrameworkElement vectorIcon, string tooltip, string? procMatch, int appIndex, bool isPrimary, bool tintVector, bool isVertical, double size, float hoverScale, float liftY, Action onClick)
    {
        var btn = new GlassPillButton(vectorIcon, tooltip, 15, width: size, height: size, hoverScale: hoverScale, liftY: liftY, autoCapsule: false);
        btn.Clicked += onClick;
        btn.RightTapped += (_, e) => { e.Handled = true; ShowDockItemContextMenu(appIndex, onClick, btn, e.GetPosition(btn)); };
        return WrapItem(btn, vectorIcon, procMatch, isPrimary, isVertical, tintVector: tintVector);
    }

    private DockItem CreateCustomImageItem(Image image, string tooltip, string? procMatch, int appIndex, bool isVertical, double size, float hoverScale, float liftY, Action onClick)
    {
        var btn = new GlassPillButton(image, tooltip, 15, width: size, height: size, hoverScale: hoverScale, liftY: liftY, autoCapsule: false);
        btn.Clicked += onClick;
        btn.RightTapped += (_, e) => { e.Handled = true; ShowDockItemContextMenu(appIndex, onClick, btn, e.GetPosition(btn)); };
        return WrapItem(btn, null, procMatch, false, isVertical, tintVector: false);
    }

    private DockItem CreateGlyphItem(string glyph, string tooltip, string? procMatch, int appIndex, bool isVertical, double size, float hoverScale, float liftY, Action onClick)
    {
        var fi = new FontIcon
        {
            FontFamily = new FontFamily("Segoe Fluent Icons"),
            Glyph = glyph,
            FontSize = Math.Round(size * 0.46),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var btn = new GlassPillButton(fi, tooltip, 15, width: size, height: size, hoverScale: hoverScale, liftY: liftY, autoCapsule: false);
        btn.Clicked += onClick;
        btn.RightTapped += (_, e) => { e.Handled = true; ShowDockItemContextMenu(appIndex, onClick, btn, e.GetPosition(btn)); };
        return WrapItem(btn, fi, procMatch, false, isVertical, tintVector: false);
    }

    private static DockItem WrapItem(GlassPillButton btn, FrameworkElement? iconOrFont, string? procMatch, bool isPrimary, bool isVertical, bool tintVector)
    {
        // Keep generous margin headroom inside the slot so Composition hover scale + lift never hit StackPanel layout clip!
        btn.Margin = isVertical
            ? new Thickness(9, 6, 8, 6)
            : new Thickness(6, 10, 6, 3);

        var dot = new Border
        {
            Width = isVertical ? 3 : 6,
            Height = isVertical ? 6 : 3,
            CornerRadius = new CornerRadius(1.5),
            Opacity = 0,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var stack = new StackPanel
        {
            Orientation = isVertical ? Orientation.Horizontal : Orientation.Vertical,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        stack.Children.Add(btn);
        stack.Children.Add(dot);
        return new DockItem(
            stack,
            btn,
            iconOrFont is FontIcon ? null : iconOrFont,
            iconOrFont as FontIcon,
            dot,
            procMatch,
            isPrimary,
            tintVector);
    }

    private sealed record DockItem(
        StackPanel Container,
        GlassPillButton Button,
        FrameworkElement? VectorIcon,
        FontIcon? FontIcon,
        Border Dot,
        string? ProcessMatch,
        bool IsPrimary,
        bool TintVector);
}
