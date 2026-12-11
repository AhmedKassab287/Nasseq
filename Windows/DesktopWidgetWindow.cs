using System;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;
using WinUI.Widgets;

namespace WinUI.Windows;

/// <summary>
/// Independent, borderless acrylic desktop widget window that can be dragged anywhere on screen,
/// locked in position, themed dynamically, and persisted across app launches.
/// </summary>
internal sealed class DesktopWidgetWindow : Window
{
    private readonly WidgetId _id;
    private readonly nint _handle;
    private readonly OverlappedPresenter _presenter;
    private readonly CustomAcrylicBackdrop _backdrop;
    private readonly DispatcherQueueTimer _tickTimer;
    private readonly DispatcherQueueTimer _backdropDebounce;

    private readonly IThemedWidget _widget;
    private readonly FrameworkElement _widgetElement;
    private readonly Action<int> _tickAction;

    private readonly Grid _root;
    private readonly Border _luxuryFrameBorder;
    private readonly GlassPillButton _closeBtn;
    private readonly FrameworkElement _closeIcon;

    private GlassTheme _pendingBackdropTheme;
    private int _tickCount;
    private int _lastWidthPx;
    private int _lastHeightPx;
    private int _lastCornerPx;
    private bool _closed;

    private bool _dragCandidate;
    private bool _isDragging;
    private NativeMethods.Win32Point _dragStartCursor;
    private PointInt32 _dragStartWindowPos;

    public WidgetId WidgetId => _id;

    public event Action<WidgetId>? RemoveRequested;
    public event Action? LockStateToggled;

    public DesktopWidgetWindow(WidgetId id, SystemTelemetry telemetry, NetworkTelemetry networkTelemetry)
    {
        _id = id;
        Title = $"{Loc.Shared.BrandName} — {WidgetFactory.GetLocalizedName(id)}";
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);

        _pendingBackdropTheme = ThemeManager.Shared.Current;
        _backdrop = new CustomAcrylicBackdrop(_pendingBackdropTheme);
        SystemBackdrop = _backdrop;

        _presenter = OverlappedPresenter.Create();
        _presenter.SetBorderAndTitleBar(false, false);
        _presenter.IsResizable = false;
        _presenter.IsMinimizable = false;
        _presenter.IsMaximizable = false;
        AppWindow.SetPresenter(_presenter);
        AppWindow.IsShownInSwitchers = false;
        NativeMethods.InstallBorderlessSubclass(_handle);
        NativeMethods.PinToDesktopLayer(_handle);

        ClockStyleKind clkStyle = Enum.TryParse<ClockStyleKind>(AppSettings.Current.ClockStyle, out var parsed)
            ? parsed
            : ClockStyleKind.ZenDisplay;

        (_widget, _widgetElement, _tickAction) = WidgetFactory.CreateDesktopInstance(
            id, DispatcherQueue, telemetry, networkTelemetry, clkStyle);

        _widgetElement.HorizontalAlignment = HorizontalAlignment.Stretch;
        _widgetElement.VerticalAlignment = VerticalAlignment.Stretch;
        if (_widgetElement is GlassCard gc)
            gc.SetDesktopFrameless();

        _closeIcon = VectorIcons.Close(10);
        _closeBtn = new GlassPillButton(
            _closeIcon,
            Loc.Shared.TipRemoveDesktop,
            cornerRadius: 12,
            width: 24,
            height: 24,
            hoverScale: 1.12f,
            liftY: 0f)
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 8, 0),
            Opacity = 0
        };
        _closeBtn.Clicked += () => RemoveRequested?.Invoke(_id);

        var innerHost = new Grid
        {
            Padding = new Thickness(0)
        };
        innerHost.Children.Add(_widgetElement);
        innerHost.Children.Add(_closeBtn);

        _luxuryFrameBorder = new Border
        {
            CornerRadius = new CornerRadius(24),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            Child = innerHost
        };

        _root = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Colors.Transparent)
        };
        _root.Children.Add(_luxuryFrameBorder);

        _root.PointerEntered += (_, _) => _closeBtn.Opacity = 0.92;
        _root.PointerExited += (_, _) =>
        {
            if (!_isDragging)
                _closeBtn.Opacity = 0;
        };
        _root.RightTapped += OnRootRightTapped;
        SetupSafeWindowDrag();

        Content = _root;

        _backdropDebounce = DispatcherQueue.CreateTimer();
        _backdropDebounce.Interval = TimeSpan.FromMilliseconds(55);
        _backdropDebounce.IsRepeating = false;
        _backdropDebounce.Tick += (_, _) => _backdrop.UpdateTheme(_pendingBackdropTheme);

        _tickTimer = DispatcherQueue.CreateTimer();
        _tickTimer.Interval = TimeSpan.FromSeconds(1);
        _tickTimer.Tick += (_, _) =>
        {
            if (_closed)
                return;
            _tickAction(++_tickCount);
        };

        ThemeManager.Shared.ThemeChanged += OnThemeChanged;
        Loc.Shared.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => CleanupResources();
        Activated += (_, _) =>
        {
            if (!_closed)
                NativeMethods.SendToDesktopBottom(_handle);
        };

        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        _tickAction(0);
    }

    public void ShowAtSavedOrDefault()
    {
        (int logW, int logH) = WidgetFactory.GetDesktopLogicalSize(_id);
        string key = _id.ToString();

        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);

        int targetX;
        int targetY;
        if (AppSettings.Current.DesktopWidgets.TryGetValue(key, out var saved) &&
            saved.X != int.MinValue && saved.Y != int.MinValue)
        {
            targetX = saved.X;
            targetY = saved.Y;
            NativeMethods.GetDockSafeWorkArea(_handle, useCursorIfZero: false, out int sL, out int sT, out int sW, out int sH);
            if (targetX < sL - 80 || targetX > sL + sW - 60 ||
                targetY < sT - 40 || targetY > sT + sH - 60)
            {
                targetX = Math.Clamp(targetX, sL + 16, Math.Max(sL + 16, sL + sW - logW - 24));
                targetY = Math.Clamp(targetY, sT + 16, Math.Max(sT + 16, sT + sH - logH - 24));
            }
        }
        else
        {
            var slot = DesktopWidgetManager.GetOrganizedSlot(_id);
            targetX = slot.X;
            targetY = slot.Y;
        }

        AppWindow.Move(new PointInt32(targetX, targetY));
        double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;
        _lastWidthPx = (int)Math.Round(logW * scale);
        _lastHeightPx = (int)Math.Round(logH * scale);
        double logicalRadius = _widgetElement is GlassCard card ? card.CardCornerRadius : 24.0;
        _lastCornerPx = (int)Math.Round(logicalRadius * scale);

        if (DesktopIconGridService.HasDesktopCollision(targetX, targetY, _lastWidthPx, _lastHeightPx, excludeWidgetKey: key))
            (targetX, targetY) = DesktopIconGridService.FindFreeWidgetSlot(_lastWidthPx, _lastHeightPx, key, targetX, targetY);

        AppWindow.MoveAndResize(new RectInt32(targetX, targetY, _lastWidthPx, _lastHeightPx));
        SaveCoordinates(targetX, targetY, enabled: true);

        AppWindow.Show(false);
        NativeMethods.ApplyRoundedGlassFrame(_handle, _lastWidthPx, _lastHeightPx, _lastCornerPx);
        NativeMethods.SendToDesktopBottom(_handle);
        _tickTimer.Start();
        MotionHelper.AnimateEntrance(_root, fromOffsetY: 8f, durationMs: 160);
    }

    public void MoveTo(int x, int y)
    {
        if (_closed)
            return;
        AppWindow.Move(new PointInt32(x, y));
        SaveCoordinates(x, y, enabled: true);
        if (_lastWidthPx > 0)
            NativeMethods.ApplyRoundedGlassFrame(_handle, _lastWidthPx, _lastHeightPx, _lastCornerPx);
    }

    public void RelocateIfColliding()
    {
        if (_closed || _lastWidthPx <= 0)
            return;
        var pos = AppWindow.Position;
        string key = _id.ToString();
        if (DesktopIconGridService.HasDesktopCollision(pos.X, pos.Y, _lastWidthPx, _lastHeightPx, excludeWidgetKey: key))
        {
            var (nx, ny) = DesktopIconGridService.FindFreeWidgetSlot(_lastWidthPx, _lastHeightPx, key, pos.X, pos.Y);
            MoveTo(nx, ny);
        }
    }

    public void SetClockStyle(ClockStyleKind style)
    {
        if (_widget is ClockWidget cw)
        {
            cw.SetStyle(style);
            cw.ApplyTheme(ThemeManager.Shared.Current);
        }
    }

    public void RefreshLanguage() => OnLanguageChanged(Loc.Shared.Current);

    public void DisposeWindow()
    {
        if (_closed)
            return;
        CleanupResources();
        try { Close(); } catch { }
    }

    private void CleanupResources()
    {
        if (_closed)
            return;
        _closed = true;
        _tickTimer.Stop();
        _backdropDebounce.Stop();
        NativeMethods.UnpinFromDesktopLayer(_handle);
        ThemeManager.Shared.ThemeChanged -= OnThemeChanged;
        Loc.Shared.LanguageChanged -= OnLanguageChanged;
    }

    private void OnThemeChanged(GlassTheme theme)
    {
        if (_closed)
            return;
        DispatcherQueue.TryEnqueue(() => ApplyTheme(theme, debounceBackdrop: true));
    }

    private void OnLanguageChanged(AppLanguage _)
    {
        if (_closed)
            return;
        DispatcherQueue.TryEnqueue(() =>
        {
            Title = $"{Loc.Shared.BrandName} — {WidgetFactory.GetLocalizedName(_id)}";
            _widget.ApplyLanguage();
            ToolTipService.SetToolTip(_closeBtn, Loc.Shared.TipRemoveDesktop);
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        });
    }

    private void ApplyTheme(GlassTheme theme, bool debounceBackdrop)
    {
        if (_closed)
            return;
        _pendingBackdropTheme = theme;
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

        _luxuryFrameBorder.BorderBrush = theme.OuterRimBrush;
        _closeBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        VectorIcons.SetStroke(_closeIcon, theme.TextSecondaryBrush);
        _widget.ApplyTheme(theme);
    }

    private void SetupSafeWindowDrag()
    {
        _root.PointerPressed += (_, e) =>
        {
            if (e.Handled || AppSettings.Current.WidgetsLocked)
                return;
            if (!e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed)
                return;
            if (IsInteractiveChild(e.OriginalSource as DependencyObject))
                return;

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
            if (!_dragCandidate)
                return;

            if (AppSettings.Current.WidgetsLocked || !e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed)
            {
                FinishDrag(e.Pointer);
                return;
            }

            if (!NativeMethods.GetCursorPos(out var now))
                return;

            int dx = now.X - _dragStartCursor.X;
            int dy = now.Y - _dragStartCursor.Y;
            if (!_isDragging)
            {
                if (Math.Abs(dx) < 5 && Math.Abs(dy) < 5)
                    return;
                _isDragging = true;
            }

            AppWindow.Move(new PointInt32(_dragStartWindowPos.X + dx, _dragStartWindowPos.Y + dy));
        };

        _root.PointerReleased += (_, e) => FinishDrag(e.Pointer);
        _root.PointerCaptureLost += (_, _) =>
        {
            bool wasDragging = _isDragging;
            _dragCandidate = false;
            _isDragging = false;
            if (wasDragging)
            {
                var pos = AppWindow.Position;
                SaveCoordinates(pos.X, pos.Y, enabled: true);
            }
        };
    }

    private void FinishDrag(Pointer pointer)
    {
        bool wasDragging = _isDragging;
        _dragCandidate = false;
        _isDragging = false;
        try { _root.ReleasePointerCapture(pointer); } catch { }
        if (wasDragging)
        {
            var pos = AppWindow.Position;
            NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
            int finalX = Math.Clamp(pos.X, areaL + 8, Math.Max(areaL + 8, areaL + areaW - _lastWidthPx - 8));
            int finalY = Math.Clamp(pos.Y, areaT + 8, Math.Max(areaT + 8, areaT + areaH - _lastHeightPx - 8));
            string widKey = _id.ToString();

            if (DesktopIconGridService.HasDesktopCollision(finalX, finalY, _lastWidthPx, _lastHeightPx, excludeWidgetKey: widKey))
            {
                if (!DesktopIconGridService.HasDesktopCollision(_dragStartWindowPos.X, _dragStartWindowPos.Y, _lastWidthPx, _lastHeightPx, excludeWidgetKey: widKey))
                {
                    finalX = _dragStartWindowPos.X;
                    finalY = _dragStartWindowPos.Y;
                }
                else
                {
                    (finalX, finalY) = DesktopIconGridService.FindFreeWidgetSlot(_lastWidthPx, _lastHeightPx, widKey, finalX, finalY);
                }
            }

            if (finalX != pos.X || finalY != pos.Y)
                AppWindow.Move(new PointInt32(finalX, finalY));

            SaveCoordinates(finalX, finalY, enabled: true);
        }
    }

    private void SaveCoordinates(int x, int y, bool enabled)
    {
        string key = _id.ToString();
        AppSettings.Current.DesktopWidgets[key] = new DesktopWidgetPlacement
        {
            Enabled = enabled,
            X = x,
            Y = y
        };
        AppSettings.Save();
    }

    private void OnRootRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        e.Handled = true;
        bool ar = Loc.Shared.IsArabic;
        var menu = new MenuFlyout();
        NativeMethods.AttachTopMostPopupBehavior(menu, DispatcherQueue, _handle);

        var moveSub = new MenuFlyoutSubItem
        {
            Text = ar ? "نقل الويدجت إلى..." : "Move Widget To...",
            Icon = new FontIcon { Glyph = "\uE755" }
        };
        AddZoneChoice(moveSub, GridAnchorZone.TopLeft, ar ? "أعلى يسار" : "Top Left");
        AddZoneChoice(moveSub, GridAnchorZone.TopCenter, ar ? "أعلى وسط" : "Top Center");
        AddZoneChoice(moveSub, GridAnchorZone.TopRight, ar ? "أعلى يمين" : "Top Right");
        AddZoneChoice(moveSub, GridAnchorZone.MiddleLeft, ar ? "وسط يسار" : "Middle Left");
        AddZoneChoice(moveSub, GridAnchorZone.MiddleRight, ar ? "وسط يمين" : "Middle Right");
        AddZoneChoice(moveSub, GridAnchorZone.BottomLeft, ar ? "أسفل يسار" : "Bottom Left");
        AddZoneChoice(moveSub, GridAnchorZone.BottomCenter, ar ? "أسفل وسط" : "Bottom Center");
        AddZoneChoice(moveSub, GridAnchorZone.BottomRight, ar ? "أسفل يمين" : "Bottom Right");
        AddZoneChoice(moveSub, GridAnchorZone.BestFree, ar ? "أقرب مساحة فارغة" : "Best Free Spot");
        menu.Items.Add(moveSub);

        bool locked = AppSettings.Current.WidgetsLocked;
        var lockItem = new MenuFlyoutItem
        {
            Text = locked
                ? (ar ? "فك قفل التحريك بالماوس" : "Unlock Mouse Drag")
                : (ar ? "قفل التحريك بالماوس" : "Lock Mouse Drag"),
            Icon = new FontIcon { Glyph = locked ? "\uE785" : "\uE72E" }
        };
        lockItem.Click += (_, _) =>
        {
            AppSettings.Current.WidgetsLocked = !AppSettings.Current.WidgetsLocked;
            AppSettings.Save();
            LockStateToggled?.Invoke();
        };
        menu.Items.Add(lockItem);

        menu.Items.Add(new MenuFlyoutSeparator());

        var remItem = new MenuFlyoutItem
        {
            Text = Loc.Shared.TipRemoveDesktop,
            Icon = new FontIcon { Glyph = "\uE74D" }
        };
        remItem.Click += (_, _) => RemoveRequested?.Invoke(_id);
        menu.Items.Add(remItem);

        menu.ShowAt(_root, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = e.GetPosition(_root) });
    }

    private void AddZoneChoice(MenuFlyoutSubItem parent, GridAnchorZone zone, string label)
    {
        var item = new MenuFlyoutItem { Text = label };
        item.Click += (_, _) =>
        {
            if (DesktopIconGridService.TryFindAnchorSlot(_lastWidthPx, _lastHeightPx, null, _id.ToString(), zone, out int nx, out int ny))
                MoveTo(nx, ny);
        };
        parent.Items.Add(item);
    }

    private static bool IsInteractiveChild(DependencyObject? source)
    {
        DependencyObject? cur = source;
        while (cur is not null)
        {
            if (cur is Slider || cur is Thumb || cur is GlassPillButton || cur is ScrollBar)
                return true;
            cur = VisualTreeHelper.GetParent(cur);
        }
        return false;
    }
}
