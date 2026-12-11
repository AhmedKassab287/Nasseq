using System;
using System.Collections.Generic;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Graphics;
using Windows.UI;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;
using WinUI.Widgets;

namespace WinUI.Windows;

internal enum DashboardTab
{
    Workspace,
    Customize,
    Shortcuts,
    Studio
}

/// <summary>
/// Full-featured Liquid-Glass Workspace Hub with 4 tabs (Workspace, Dynamic Customize, Keybinds, Studio),
/// Desktop Widget Mode, Smart Folders, Taskbar/Dock studio, StandBy Screen, and AR/EN localization.
/// </summary>
internal sealed partial class DashboardWindow : Window
{
    private const int DefaultLogicalWidth = 1090;
    private const int DefaultLogicalHeight = 760;

    private static readonly string[] AccentSwatches =
    [
        "#FF3B4E", "#38BDF8", "#A855F7", "#10B981", "#F59E0B", "#EC4899"
    ];

    private readonly nint _handle;
    private readonly OverlappedPresenter _presenter;
    private readonly CustomAcrylicBackdrop _backdrop;
    private readonly SystemTelemetry _telemetry = new();
    private readonly NetworkTelemetry _networkTelemetry = new();
    private readonly DispatcherQueueTimer _tickTimer;
    private readonly DispatcherQueueTimer _slowTimer;
    private readonly DispatcherQueueTimer _backdropDebounce;

    private readonly Grid _root;
    private readonly Border _luxuryFrameBorder;
    private readonly Grid _contentHost;
    private readonly Ellipse _orbPrimary;
    private readonly Ellipse _orbSecondary;

    // Header
    private readonly FrameworkElement _brandMark;
    private readonly TextBlock _brandTitle;
    private readonly Border _navCapsule;
    private readonly List<(DashboardTab Tab, GlassPillButton Button, TextBlock Label)> _navButtons = [];
    private readonly List<(GlassThemeId Id, GlassPillButton Button, TextBlock Label)> _themeButtons = [];

    private readonly Border _controlsCapsule;
    private readonly GlassPillButton _settingsButton;
    private readonly FrameworkElement _settingsIcon;
    private readonly GlassPillButton _pinButton;
    private readonly FrameworkElement _pinIcon;
    private readonly GlassPillButton _hideButton;
    private readonly FrameworkElement _hideIcon;
    private readonly GlassPillButton _exitButton;
    private readonly FrameworkElement _exitIcon;

    // Views (secondary tabs lazy-built on first visit)
    private readonly Grid _bodyHost;
    private readonly Grid _workspaceView;
    private readonly Grid _bentoGrid;
    private ScrollViewer? _customizeView;
    private ScrollViewer? _shortcutsView;
    private ScrollViewer? _studioView;

    // Workspace Widgets
    private readonly ClockWidget _clockWidget = new();
    private readonly CpuRingWidget _cpuWidget = new();
    private readonly RamMatrixWidget _ramWidget = new();
    private readonly BatteryWidget _batteryWidget = new();
    private readonly StorageWidget _storageWidget = new();
    private readonly MediaWidget _mediaWidget = new();
    private readonly WeatherWidget _weatherWidget = new();
    private readonly NetworkWidget _networkWidget = new();
    private readonly QuickControlWidget _quickControlWidget = new();
    private readonly FocusTimerWidget _focusTimerWidget;
    private readonly ClipboardWidget _clipboardWidget;
    private readonly DockBar _dockBar = new();
    private readonly List<IThemedWidget> _widgets;
    private readonly List<(WidgetId Id, Grid Container, GlassPillButton PinBtn, FrameworkElement PinIcon, int WideSpan, int CompactSpan)> _workspaceEntries = [];

    // Shortcuts & Keybinds View Elements
    private readonly List<GlassCard> _shortcutCards = [];
    private readonly List<Border> _keycapBadges = [];
    private readonly List<TextBlock> _shortcutTitles = [];
    private readonly List<TextBlock> _shortcutDescs = [];
    private readonly List<TextBlock> _keycapTexts = [];
    private readonly List<(KeybindAction Action, TextBlock TitleTxt, GlassPillButton PillBtn, TextBlock PillTxt)> _keybindRows = [];
    private TextBlock _keybindSystemHeader = null!;
    private TextBlock _keybindWidgetsHeader = null!;
    private TextBlock _shortcutsHeroTitle = null!;
    private TextBlock _shortcutsHeroSub = null!;
    private GlassPillButton _trySwitcherBtn = null!;
    private TextBlock _trySwitcherLbl = null!;
    private GlassPillButton _tryMediaSwitcherBtn = null!;
    private TextBlock _tryMediaSwitcherLbl = null!;
    private KeybindAction? _recordingAction;

    // Studio View Elements
    private readonly List<GlassCard> _studioCards = [];
    private readonly List<TextBlock> _studioSectionLabels = [];
    private readonly List<(GlassThemeId Id, GlassPillButton Button, TextBlock Label)> _studioThemeButtons = [];
    private readonly List<(ClockStyleKind Style, GlassPillButton Button, TextBlock Label)> _clockStyleButtons = [];
    private readonly List<(string? Hex, GlassPillButton Button)> _accentSwatchButtons = [];
    private TextBlock _studioHeroTitle = null!;
    private TextBlock _studioHeroSub = null!;
    private GlassPillButton _langEnBtn = null!;
    private TextBlock _langEnTxt = null!;
    private GlassPillButton _langArBtn = null!;
    private TextBlock _langArTxt = null!;
    private Slider _opacitySlider = null!;
    private TextBlock _opacityValueTxt = null!;
    private GlassPillButton _accentDefaultBtn = null!;
    private TextBlock _accentDefaultTxt = null!;
    private GlassPillButton _dockToggleBtn = null!;
    private TextBlock _dockToggleTxt = null!;
    private GlassPillButton _hotkeyToggleBtn = null!;
    private TextBlock _hotkeyToggleTxt = null!;
    private GlassPillButton _soundsToggleBtn = null!;
    private TextBlock _soundsToggleTxt = null!;
    private GlassPillButton _startupToggleBtn = null!;
    private TextBlock _startupToggleTxt = null!;
    private GlassPillButton _lockWidgetsBtn = null!;
    private TextBlock _lockWidgetsTxt = null!;
    private GlassPillButton _setupDesktopBtn = null!;
    private TextBlock _setupDesktopTxt = null!;
    private GlassPillButton _cleanDesktopBtn = null!;
    private TextBlock _cleanDesktopTxt = null!;
    private GlassPillButton _clearDesktopBtn = null!;
    private TextBlock _clearDesktopTxt = null!;
    private readonly List<(WidgetId Id, TextBlock NameTxt, GlassPillButton? HubBtn, TextBlock? HubTxt, GlassPillButton DesktopBtn, TextBlock DesktopTxt)> _widgetManagerRows = [];

    // Studio Updates & Update Modal
    private GlassPillButton _updGithubBtn = null!;
    private TextBlock _updGithubTxt = null!;
    private GlassPillButton _updStoreBtn = null!;
    private TextBlock _updStoreTxt = null!;
    private Border _updChannelFrame = null!;
    private TextBlock _updChannelTxt = null!;
    private GlassPillButton _updAutoBtn = null!;
    private TextBlock _updAutoTxt = null!;
    private GlassPillButton _updCheckBtn = null!;
    private TextBlock _updCheckTxt = null!;
    private GlassPillButton _updApplyQuickBtn = null!;
    private TextBlock _updApplyQuickTxt = null!;
    private TextBlock _updStatusTxt = null!;
    private Ellipse? _navUpdateDot;
    private Ellipse? _gearUpdateDot;
    private Ellipse? _studioUpdateDot;

    private Grid _updateModalOverlay = null!;
    private Border _updateModalCard = null!;
    private Border _updateVerPill = null!;
    private Border _updateNotesFrame = null!;
    private ScrollViewer _updateNotesScroller = null!;
    private TextBlock _updateModalTitle = null!;
    private TextBlock _updateModalVer = null!;
    private TextBlock _updateModalNotes = null!;
    private TextBlock _updateModalStatus = null!;
    private GlassPillButton _updateNowBtn = null!;
    private TextBlock _updateNowTxt = null!;
    private GlassPillButton _updateLaterBtn = null!;
    private TextBlock _updateLaterTxt = null!;
    private UpdateCheckResult? _pendingUpdate;
    private string? _dismissedUpdateVersion;
    private bool _updateStagedReady;
    private bool _updateDownloading;

    private TextBlock _aboutDevBodyTxt = null!;
    private GlassPillButton _visitBlogBtn = null!;
    private TextBlock _visitBlogTxt = null!;
    private GlassPillButton _resetDefaultsBtn = null!;
    private TextBlock _resetDefaultsTxt = null!;
    private GlassPillButton _uninstallAppBtn = null!;
    private TextBlock _uninstallAppTxt = null!;

    private Grid _uninstallModalOverlay = null!;
    private Border _uninstallModalCard = null!;
    private FrameworkElement _uninstallModalIcon = null!;
    private TextBlock _uninstallModalTitle = null!;
    private TextBlock _uninstallModalBody = null!;
    private GlassPillButton _uninstallKeepBtn = null!;
    private TextBlock _uninstallKeepTxt = null!;
    private GlassPillButton _uninstallFullBtn = null!;
    private TextBlock _uninstallFullTxt = null!;
    private GlassPillButton _uninstallCancelBtn = null!;
    private TextBlock _uninstallCancelTxt = null!;

    private DashboardTab _activeTab = DashboardTab.Workspace;
    private GlassTheme _pendingBackdropTheme;
    private bool _isCompactLayout;
    private bool _isPinned;
    private bool _hotkeyEnabled = true;
    private bool _floatingDockEnabled;
    private bool _soundsEnabled = true;
    private bool _startupEnabled;
    private bool _widgetsLocked;
    private bool _updatingOpacitySlider;

    private bool _dragCandidate;
    private bool _isDragging;
    private NativeMethods.Win32Point _dragStartCursor;
    private PointInt32 _dragStartWindowPos;

    public Func<WidgetId, bool>? IsDesktopWidgetActive { get; set; }

    public event Action? OpenSwitcherRequested;
    public event Action? OpenMediaSwitcherRequested;
    public event Action<bool>? KeybindRecordingChanged;
    public event Action<bool>? HotkeyEnabledToggled;
    public event Action<bool>? FloatingDockChanged;
    public event Action<ClockStyleKind>? ClockStyleChanged;
    public event Action<WidgetId, bool>? DesktopWidgetToggled;
    public event Action? SetupDesktopRequested;
    public event Action? CleanDesktopRequested;
    public event Action? ClearDesktopRequested;
    public event Action? RestartForUpdateRequested;
    public event Action<bool>? UninstallRequested;
    public event Action? ResetDefaultsRequested;
    public event Action? ExitRequested;

    public DashboardWindow()
    {
        Title = Loc.Shared.AppWindowTitle;
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        string icoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Branding", "nasseq.ico");
        if (System.IO.File.Exists(icoPath))
            AppWindow.SetIcon(icoPath);

        // Hydrate persisted toggles
        var saved = AppSettings.Current;
        _hotkeyEnabled = saved.ShortcutEnabled;
        _floatingDockEnabled = saved.FloatingDockEnabled;
        _soundsEnabled = saved.UiSoundsEnabled;
        _widgetsLocked = saved.WidgetsLocked;
        _startupEnabled = StartupService.IsEnabled();
        if (Enum.TryParse<ClockStyleKind>(saved.ClockStyle, out var clkStyle))
            _clockWidget.SetStyle(clkStyle);

        _focusTimerWidget = new FocusTimerWidget(DispatcherQueue);
        _clipboardWidget = new ClipboardWidget(DispatcherQueue);

        _backdrop = new CustomAcrylicBackdrop(_pendingBackdropTheme = ThemeManager.Shared.Current);
        SystemBackdrop = _backdrop;

        _presenter = OverlappedPresenter.Create();
        _presenter.SetBorderAndTitleBar(false, false);
        _presenter.IsResizable = false;
        _presenter.IsMinimizable = false;
        _presenter.IsMaximizable = false;
        AppWindow.SetPresenter(_presenter);
        NativeMethods.InstallBorderlessSubclass(_handle);

        _widgets =
        [
            _clockWidget, _cpuWidget, _ramWidget, _batteryWidget, _storageWidget,
            _mediaWidget, _weatherWidget, _networkWidget, _quickControlWidget,
            _focusTimerWidget, _clipboardWidget, _dockBar
        ];
        _dockBar.OpenSwitcherRequested += () => OpenSwitcherRequested?.Invoke();

        // Ambient glow orbs
        _orbPrimary = new Ellipse { Width = 400, Height = 400, IsHitTestVisible = false };
        _orbSecondary = new Ellipse { Width = 360, Height = 360, IsHitTestVisible = false };
        var ambientCanvas = new Canvas { IsHitTestVisible = false };
        Canvas.SetLeft(_orbPrimary, -60);
        Canvas.SetTop(_orbPrimary, -90);
        Canvas.SetLeft(_orbSecondary, 620);
        Canvas.SetTop(_orbSecondary, 240);
        ambientCanvas.Children.Add(_orbPrimary);
        ambientCanvas.Children.Add(_orbSecondary);

        // Brand (Nasseq official mark + localized Changa/Zen Dots title)
        _brandMark = VectorIcons.NasseqMark(22);
        _brandTitle = new TextBlock { Text = Loc.Shared.BrandName, FontFamily = AppFonts.Brand, FontSize = 14, CharacterSpacing = 30, VerticalAlignment = VerticalAlignment.Center };
        var brandStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        brandStack.Children.Add(_brandMark);
        brandStack.Children.Add(_brandTitle);

        // Navigation capsule (Workspace | Customize | Keybinds | Studio)
        var navRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        AddNavTab(navRow, DashboardTab.Workspace, Loc.Shared.TabWorkspace);
        AddNavTab(navRow, DashboardTab.Customize, Loc.Shared.TabCustomize);
        AddNavTab(navRow, DashboardTab.Shortcuts, Loc.Shared.TabShortcuts);
        AddNavTab(navRow, DashboardTab.Studio, Loc.Shared.TabStudio);
        _navCapsule = new Border
        {
            CornerRadius = new CornerRadius(17),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            VerticalAlignment = VerticalAlignment.Center,
            Child = navRow
        };

        // Quick Theme Pills
        var themePills = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        AddThemePill(themePills, GlassThemeId.ObsidianRed, "Obsidian");
        AddThemePill(themePills, GlassThemeId.ArcticCyan, "Arctic");
        AddThemePill(themePills, GlassThemeId.FrostedAlabaster, "Alabaster");

        // Corner Controls Capsule
        _settingsIcon = VectorIcons.Settings(14);
        _gearUpdateDot = new Ellipse
        {
            Width = 7,
            Height = 7,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -2, -2, 0),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };
        var settingsBadgeHost = new Grid
        {
            Width = 22,
            Height = 22,
            Children = { _settingsIcon, _gearUpdateDot }
        };
        _settingsButton = CreateCornerButton(settingsBadgeHost, Loc.Shared.TipSettings);
        _settingsButton.Clicked += () => SwitchTab(DashboardTab.Studio);

        _pinIcon = VectorIcons.Pin(14);
        _pinButton = CreateCornerButton(_pinIcon, Loc.Shared.TipPin);
        _pinButton.Clicked += () =>
        {
            _isPinned = !_isPinned;
            _presenter.IsAlwaysOnTop = _isPinned;
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };

        _hideIcon = VectorIcons.Minimize(13);
        _hideButton = CreateCornerButton(_hideIcon, Loc.Shared.TipHide);
        _hideButton.Clicked += HideToTray;

        _exitIcon = VectorIcons.Close(13);
        _exitButton = CreateCornerButton(_exitIcon, Loc.Shared.TipExit);
        _exitButton.Clicked += () => ExitRequested?.Invoke();

        var capsuleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        capsuleRow.Children.Add(_settingsButton);
        capsuleRow.Children.Add(_pinButton);
        capsuleRow.Children.Add(_hideButton);
        capsuleRow.Children.Add(_exitButton);

        _controlsCapsule = new Border
        {
            CornerRadius = new CornerRadius(19),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            VerticalAlignment = VerticalAlignment.Center,
            Child = capsuleRow
        };

        var leftHeader = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        leftHeader.Children.Add(brandStack);
        leftHeader.Children.Add(_navCapsule);

        var headerGrid = new Grid
        {
            Padding = new Thickness(4, 4, 4, 4),
            ColumnSpacing = 8,
            Background = new SolidColorBrush(Colors.Transparent)
        };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(leftHeader, 0);
        Grid.SetColumn(themePills, 1);
        Grid.SetColumn(_controlsCapsule, 2);
        _controlsCapsule.HorizontalAlignment = HorizontalAlignment.Right;

        headerGrid.Children.Add(leftHeader);
        headerGrid.Children.Add(themePills);
        headerGrid.Children.Add(_controlsCapsule);
        SetupSafeHeaderDrag(headerGrid);

        // Build Tab 1: Workspace View
        _bentoGrid = new Grid
        {
            ColumnSpacing = 12,
            RowSpacing = 10,
            Padding = new Thickness(8, 4, 8, 6)
        };
        AddWorkspaceWidget(WidgetId.Clock, _clockWidget.Element, wideSpan: 2, compactSpan: 2);
        AddWorkspaceWidget(WidgetId.Cpu, _cpuWidget.Element, wideSpan: 1, compactSpan: 1);
        AddWorkspaceWidget(WidgetId.Ram, _ramWidget.Element, wideSpan: 1, compactSpan: 1);
        AddWorkspaceWidget(WidgetId.Battery, _batteryWidget.Element, wideSpan: 1, compactSpan: 1);
        AddWorkspaceWidget(WidgetId.Storage, _storageWidget.Element, wideSpan: 1, compactSpan: 1);
        AddWorkspaceWidget(WidgetId.Media, _mediaWidget.Element, wideSpan: 2, compactSpan: 2);
        AddWorkspaceWidget(WidgetId.Weather, _weatherWidget.Element, wideSpan: 1, compactSpan: 1);
        AddWorkspaceWidget(WidgetId.Network, _networkWidget.Element, wideSpan: 1, compactSpan: 1);
        AddWorkspaceWidget(WidgetId.QuickControl, _quickControlWidget.Element, wideSpan: 2, compactSpan: 2);
        AddWorkspaceWidget(WidgetId.FocusTimer, _focusTimerWidget.Element, wideSpan: 1, compactSpan: 1);
        AddWorkspaceWidget(WidgetId.Clipboard, _clipboardWidget.Element, wideSpan: 2, compactSpan: 2);
        ApplyResponsiveGrid(compact: false);

        var workspaceScroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _bentoGrid
        };

        _workspaceView = new Grid { RowSpacing = 10 };
        _workspaceView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _workspaceView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(workspaceScroller, 0);
        Grid.SetRow(_dockBar.Element, 1);
        _workspaceView.Children.Add(workspaceScroller);
        _workspaceView.Children.Add(_dockBar.Element);

        _bodyHost = new Grid();
        _bodyHost.Children.Add(_workspaceView);

        var mainStack = new Grid { RowSpacing = 10 };
        mainStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        mainStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(headerGrid, 0);
        Grid.SetRow(_bodyHost, 1);
        mainStack.Children.Add(headerGrid);
        mainStack.Children.Add(_bodyHost);

        _contentHost = new Grid
        {
            Padding = new Thickness(14, 14, 14, 14),
            Children = { mainStack }
        };

        _luxuryFrameBorder = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1.75),
            IsHitTestVisible = false
        };

        _updateModalOverlay = BuildUpdateModalOverlay();
        _uninstallModalOverlay = BuildUninstallModalOverlay();

        _root = new Grid { RequestedTheme = ElementTheme.Dark, IsTabStop = true, UseLayoutRounding = true };
        _root.Children.Add(ambientCanvas);
        _root.Children.Add(_contentHost);
        _root.Children.Add(_updateModalOverlay);
        _root.Children.Add(_uninstallModalOverlay);
        _root.Children.Add(_luxuryFrameBorder);
        _root.PreviewKeyDown += OnRootPreviewKeyDown;
        _root.SizeChanged += (_, args) => OnRootResized(args.NewSize.Width);
        Content = _root;

        _tickTimer = DispatcherQueue.CreateTimer();
        _tickTimer.Interval = TimeSpan.FromSeconds(1);
        _tickTimer.Tick += (_, _) => RefreshFastWidgets();

        _slowTimer = DispatcherQueue.CreateTimer();
        _slowTimer.Interval = TimeSpan.FromSeconds(3);
        _slowTimer.Tick += (_, _) => RefreshMediaAndVolume();

        _backdropDebounce = DispatcherQueue.CreateTimer();
        _backdropDebounce.Interval = TimeSpan.FromMilliseconds(55);
        _backdropDebounce.IsRepeating = false;
        _backdropDebounce.Tick += (_, _) => _backdrop.UpdateTheme(_pendingBackdropTheme);

        ThemeManager.Shared.ThemeChanged += theme => ApplyTheme(theme, debounceBackdrop: true);
        Loc.Shared.LanguageChanged += _ => ApplyLanguage();
        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated && _recordingAction is not null)
            {
                _recordingAction = null;
                KeybindRecordingChanged?.Invoke(false);
                ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
            }
            NativeMethods.ApplyBorderlessGlassFrame(_handle);
        };
        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            HideToTray();
        };

        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        ApplyLanguage();
        RefreshFastWidgets();
        RefreshMediaAndVolume();
        _weatherWidget.RefreshAsync(DispatcherQueue);
    }

    private void EnsureTabBuilt(DashboardTab tab)
    {
        switch (tab)
        {
            case DashboardTab.Customize when _customizeView is null:
                _customizeView = BuildCustomizeView();
                _customizeView.Visibility = Visibility.Collapsed;
                _bodyHost.Children.Add(_customizeView);
                ApplyCustomizeLanguage();
                break;
            case DashboardTab.Shortcuts when _shortcutsView is null:
                _shortcutsView = BuildShortcutsView();
                _shortcutsView.Visibility = Visibility.Collapsed;
                _bodyHost.Children.Add(_shortcutsView);
                ApplyShortcutsLanguage();
                break;
            case DashboardTab.Studio when _studioView is null:
                _studioView = BuildStudioView();
                _studioView.Visibility = Visibility.Collapsed;
                _bodyHost.Children.Add(_studioView);
                ApplyStudioLanguage();
                RefreshUpdateBadgeIndicators();
                break;
        }
    }

    public void SwitchTab(DashboardTab tab)
    {
        if (!AppWindow.IsVisible)
            ShowAndFocus();

        EnsureTabBuilt(tab);

        if (tab == DashboardTab.Studio)
            _startupEnabled = StartupService.IsEnabled();

        _activeTab = tab;
        _workspaceView.Visibility = tab == DashboardTab.Workspace ? Visibility.Visible : Visibility.Collapsed;
        if (_customizeView is not null) _customizeView.Visibility = tab == DashboardTab.Customize ? Visibility.Visible : Visibility.Collapsed;
        if (_shortcutsView is not null) _shortcutsView.Visibility = tab == DashboardTab.Shortcuts ? Visibility.Visible : Visibility.Collapsed;
        if (_studioView is not null) _studioView.Visibility = tab == DashboardTab.Studio ? Visibility.Visible : Visibility.Collapsed;

        FrameworkElement activeEl = tab switch
        {
            DashboardTab.Customize => (FrameworkElement?)_customizeView ?? _workspaceView,
            DashboardTab.Shortcuts => (FrameworkElement?)_shortcutsView ?? _workspaceView,
            DashboardTab.Studio => (FrameworkElement?)_studioView ?? _workspaceView,
            _ => _workspaceView
        };
        MotionHelper.AnimateEntrance(activeEl, fromOffsetY: 10f, durationMs: 170);
        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
    }

    public void OpenSettings() => SwitchTab(DashboardTab.Studio);

    private ScrollViewer BuildShortcutsView()
    {
        _shortcutsHeroTitle = new TextBlock
        {
            Text = Loc.Shared.ShortcutsHeroTitle,
            FontFamily = AppFonts.Ui,
            FontSize = 17
        };
        _shortcutsHeroSub = new TextBlock
        {
            Text = Loc.Shared.ShortcutsHeroSub,
            FontFamily = AppFonts.Ui,
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap
        };

        var heroLabels = new StackPanel { Spacing = 4 };
        heroLabels.Children.Add(_shortcutsHeroTitle);
        heroLabels.Children.Add(_shortcutsHeroSub);

        _trySwitcherLbl = CreateCenteredPillLabel(Loc.Shared.TryNowBtn, useZenDots: true, fontSize: 10);
        _trySwitcherBtn = new GlassPillButton(_trySwitcherLbl, Loc.Shared.TipSwitcher, 15, new Thickness(14, 0, 14, 0), height: 32);
        _trySwitcherBtn.Clicked += () => OpenSwitcherRequested?.Invoke();

        _tryMediaSwitcherLbl = CreateCenteredPillLabel(Loc.Shared.TrayOpenMediaSwitcher, useZenDots: true, fontSize: 10);
        _tryMediaSwitcherBtn = new GlassPillButton(_tryMediaSwitcherLbl, Loc.Shared.TrayOpenMediaSwitcher, 15, new Thickness(14, 0, 14, 0), height: 32);
        _tryMediaSwitcherBtn.Clicked += () => OpenMediaSwitcherRequested?.Invoke();

        var heroBtns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        heroBtns.Children.Add(_tryMediaSwitcherBtn);
        heroBtns.Children.Add(_trySwitcherBtn);

        var heroGrid = new Grid { ColumnSpacing = 12 };
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(heroLabels, 0);
        Grid.SetColumn(heroBtns, 1);
        heroGrid.Children.Add(heroLabels);
        heroGrid.Children.Add(heroBtns);

        var heroCard = new GlassCard(heroGrid, cornerRadius: 22, padding: new Thickness(20, 16, 20, 16), interactiveHover: false, elevated: true);
        _shortcutCards.Add(heroCard);

        // Card A: Discord-Style Audio / Mic / Media / Desktop Keybinds
        _keybindSystemHeader = new TextBlock { Text = Loc.Shared.KeybindSystemGroup, FontFamily = AppFonts.Ui, FontSize = 10, CharacterSpacing = 40 };
        var sysActions = new[]
        {
            KeybindAction.MicMute, KeybindAction.SpeakerMute,
            KeybindAction.VolumeUp, KeybindAction.VolumeDown,
            KeybindAction.MediaPlayPause, KeybindAction.MediaSwitcher,
            KeybindAction.MediaNext, KeybindAction.MediaPrev,
            KeybindAction.VideoSeekForward, KeybindAction.VideoSeekBackward,
            KeybindAction.VideoFullscreen,
            KeybindAction.ToggleAllWidgets, KeybindAction.CleanDesktop,
            KeybindAction.StandByMode
        };
        var sysCard = BuildKeybindsGroupCard(_keybindSystemHeader, sysActions);
        _shortcutCards.Add(sysCard);

        // Card B: Quick Toggle Keybinds for every Desktop Widget
        _keybindWidgetsHeader = new TextBlock { Text = Loc.Shared.KeybindWidgetsGroup, FontFamily = AppFonts.Ui, FontSize = 10, CharacterSpacing = 40 };
        var widgetActions = new[]
        {
            KeybindAction.ToggleClock, KeybindAction.ToggleCpu,
            KeybindAction.ToggleRam, KeybindAction.ToggleBattery,
            KeybindAction.ToggleStorage, KeybindAction.ToggleMedia,
            KeybindAction.ToggleWeather, KeybindAction.ToggleNetwork,
            KeybindAction.ToggleQuickControl, KeybindAction.ToggleFocusTimer,
            KeybindAction.ToggleClipboard, KeybindAction.ToggleMiniPill
        };
        var widgetsCard = BuildKeybindsGroupCard(_keybindWidgetsHeader, widgetActions);
        _shortcutCards.Add(widgetsCard);

        var cardsGrid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int r = 0; r < 3; r++)
            cardsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        AddShortcutCard(cardsGrid, 0, 0, "Ctrl + Tab", Loc.Shared.ScCtrlTabTitle, Loc.Shared.ScCtrlTabDesc);
        AddShortcutCard(cardsGrid, 0, 1, "Ctrl + Shift + Tab", Loc.Shared.ScShiftTabTitle, Loc.Shared.ScShiftTabDesc);
        AddShortcutCard(cardsGrid, 1, 0, "Ctrl + Space", Loc.Shared.ScSpaceTitle, Loc.Shared.ScSpaceDesc);
        AddShortcutCard(cardsGrid, 1, 1, "Esc / Enter", Loc.Shared.ScEscTitle, Loc.Shared.ScEscDesc);
        AddShortcutCard(cardsGrid, 2, 0, "Floating Dock", Loc.Shared.ScDockTitle, Loc.Shared.ScDockDesc);
        AddShortcutCard(cardsGrid, 2, 1, "Nasseq Studio", Loc.Shared.ScStudioTitle, Loc.Shared.ScStudioDesc);

        var root = new StackPanel { Spacing = 12, Padding = new Thickness(10, 8, 10, 12) };
        root.Children.Add(heroCard);
        root.Children.Add(sysCard);
        root.Children.Add(widgetsCard);
        root.Children.Add(cardsGrid);

        return new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = root
        };
    }

    private GlassCard BuildKeybindsGroupCard(TextBlock headerLabel, KeybindAction[] actions)
    {
        var grid = new Grid { ColumnSpacing = 14, RowSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        int rows = (actions.Length + 1) / 2;
        for (int r = 0; r < rows; r++)
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (int i = 0; i < actions.Length; i++)
        {
            KeybindAction act = actions[i];
            var titleTxt = new TextBlock
            {
                Text = Loc.Shared.GetKeybindTitle(act),
                FontFamily = AppFonts.Ui,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            string keyText = GetKeybindDisplay(act);
            var pillTxt = CreateCenteredPillLabel(keyText, useZenDots: true, fontSize: 9.5);
            var pillBtn = new GlassPillButton(pillTxt, Loc.Shared.KeybindRecordPrompt, 11, new Thickness(10, 0, 10, 0), height: 28, hoverScale: 1.04f, liftY: 0f);
            pillBtn.Clicked += () => BeginRecordingKeybind(act);

            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(titleTxt, 0);
            Grid.SetColumn(pillBtn, 1);
            row.Children.Add(titleTxt);
            row.Children.Add(pillBtn);

            Grid.SetRow(row, i / 2);
            Grid.SetColumn(row, i % 2);
            grid.Children.Add(row);

            _keybindRows.Add((act, titleTxt, pillBtn, pillTxt));
        }

        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(headerLabel);
        stack.Children.Add(grid);
        return new GlassCard(stack, cornerRadius: 22, padding: new Thickness(16), interactiveHover: false);
    }

    private void BeginRecordingKeybind(KeybindAction action)
    {
        _recordingAction = action;
        KeybindRecordingChanged?.Invoke(true);
        _root.Focus(FocusState.Programmatic);
        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
    }

    public void CompleteExternalKeybindRecord(uint vk, bool ctrl, bool shift, bool alt)
    {
        if (_recordingAction is not { } act)
            return;
        SaveRecordedKeybind(act, vk, ctrl, shift, alt);
    }

    private void OnRootPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_recordingAction is not { } act)
            return;

        uint vk = (uint)e.Key;
        // Ignore standalone modifier key presses while waiting for the actual key
        if (vk is 0x10 or 0xA0 or 0xA1 or 0x11 or 0xA2 or 0xA3 or 0x12 or 0xA4 or 0xA5 or 0x5B or 0x5C)
            return;

        if (e.Key == global::Windows.System.VirtualKey.Escape)
        {
            SaveRecordedKeybind(act, 0, false, false, false);
        }
        else
        {
            bool ctrl = NativeMethods.GetAsyncKeyState(NativeMethods.VkControl) < 0;
            bool shift = NativeMethods.GetAsyncKeyState(NativeMethods.VkShift) < 0;
            bool alt = NativeMethods.GetAsyncKeyState(NativeMethods.VkMenu) < 0;
            SaveRecordedKeybind(act, vk, ctrl, shift, alt);
        }
        e.Handled = true;
    }

    private void SaveRecordedKeybind(KeybindAction act, uint vk, bool ctrl, bool shift, bool alt)
    {
        AppSettings.Current.Keybinds[act.ToString()] = vk == 0
            ? new KeybindConfig { VirtualKey = 0 }
            : new KeybindConfig
            {
                VirtualKey = vk,
                Ctrl = ctrl,
                Shift = shift,
                Alt = alt
            };

        AppSettings.Save();
        _recordingAction = null;
        KeybindRecordingChanged?.Invoke(false);
        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
    }

    private static string GetKeybindDisplay(KeybindAction act)
    {
        return AppSettings.Current.Keybinds.TryGetValue(act.ToString(), out var cfg)
            ? cfg.FormatDisplay()
            : Loc.Shared.KeybindNotSet;
    }

    private void AddShortcutCard(Grid host, int row, int col, string keys, string title, string desc)
    {
        var keyTxt = CreateCenteredPillLabel(keys, useZenDots: true, fontSize: 10);
        var keyBadge = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 5, 10, 5),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = keyTxt
        };
        var titleTxt = new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.Normal };
        var descTxt = new TextBlock { Text = desc, FontSize = 12, TextWrapping = TextWrapping.Wrap, Opacity = 0.9 };

        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(keyBadge);
        stack.Children.Add(titleTxt);
        stack.Children.Add(descTxt);

        var card = new GlassCard(stack, cornerRadius: 20, padding: new Thickness(16));
        Grid.SetRow(card, row);
        Grid.SetColumn(card, col);
        host.Children.Add(card);

        _shortcutCards.Add(card);
        _keycapBadges.Add(keyBadge);
        _keycapTexts.Add(keyTxt);
        _shortcutTitles.Add(titleTxt);
        _shortcutDescs.Add(descTxt);
    }

    private ScrollViewer BuildStudioView()
    {
        _studioHeroTitle = new TextBlock { Text = Loc.Shared.StudioTitle, FontFamily = AppFonts.ZenDots, FontSize = 17 };
        _studioHeroSub = new TextBlock { Text = Loc.Shared.StudioSubtitle, FontSize = 12 };
        var heroStack = new StackPanel { Spacing = 4 };
        heroStack.Children.Add(_studioHeroTitle);
        heroStack.Children.Add(_studioHeroSub);
        var heroCard = new GlassCard(heroStack, cornerRadius: 22, padding: new Thickness(20, 16, 20, 16), interactiveHover: false, elevated: true);
        _studioCards.Add(heroCard);

        // Card 1: Language & Theme
        var langLbl = CreateSectionLabel(Loc.Shared.LanguageLabel);
        _langEnTxt = CreateCenteredPillLabel("English", useZenDots: true, fontSize: 10.5);
        _langEnBtn = new GlassPillButton(_langEnTxt, "English", 15, new Thickness(18, 0, 18, 0), height: 34);
        _langEnBtn.Clicked += () => { Loc.Shared.SetLanguage(AppLanguage.English); AppSettings.Save(); };

        _langArTxt = CreateCenteredPillLabel("العربية", useZenDots: false, fontSize: 13);
        _langArBtn = new GlassPillButton(_langArTxt, "العربية", 15, new Thickness(18, 0, 18, 0), height: 34);
        _langArBtn.Clicked += () => { Loc.Shared.SetLanguage(AppLanguage.Arabic); AppSettings.Save(); };

        var langRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        langRow.Children.Add(_langEnBtn);
        langRow.Children.Add(_langArBtn);

        var themeLbl = CreateSectionLabel(Loc.Shared.ThemeLabel);
        var themeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddStudioThemePill(themeRow, GlassThemeId.ObsidianRed, "Obsidian");
        AddStudioThemePill(themeRow, GlassThemeId.ArcticCyan, "Arctic");
        AddStudioThemePill(themeRow, GlassThemeId.FrostedAlabaster, "Alabaster");

        var card1Stack = new StackPanel { Spacing = 10 };
        card1Stack.Children.Add(langLbl);
        card1Stack.Children.Add(langRow);
        card1Stack.Children.Add(themeLbl);
        card1Stack.Children.Add(themeRow);
        var card1 = new GlassCard(card1Stack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _studioCards.Add(card1);

        // Card 2: Glass Opacity & Custom Accent Color
        var opLbl = CreateSectionLabel(Loc.Shared.OpacityLabel);
        _opacityValueTxt = new TextBlock { FontFamily = AppFonts.ZenDots, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        _opacitySlider = new Slider
        {
            Minimum = 10,
            Maximum = 65,
            Value = Math.Round(ThemeManager.Shared.GlassOpacity * 100),
            VerticalAlignment = VerticalAlignment.Center
        };
        _opacitySlider.ValueChanged += (_, args) =>
        {
            if (_updatingOpacitySlider) return;
            float val = (float)(args.NewValue / 100.0);
            _opacityValueTxt.Text = $"{(int)args.NewValue}%";
            ThemeManager.Shared.SetGlassOpacity(val);
            AppSettings.Save();
        };

        var opRow = new Grid { ColumnSpacing = 12 };
        opRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        opRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_opacitySlider, 0);
        Grid.SetColumn(_opacityValueTxt, 1);
        opRow.Children.Add(_opacitySlider);
        opRow.Children.Add(_opacityValueTxt);

        var accLbl = CreateSectionLabel(Loc.Shared.AccentLabel);
        var swatchRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        _accentDefaultTxt = CreateCenteredPillLabel(Loc.Shared.AccentDefaultBtn, useZenDots: true, fontSize: 9.5);
        _accentDefaultBtn = new GlassPillButton(_accentDefaultTxt, Loc.Shared.AccentDefaultBtn, 14, new Thickness(12, 0, 12, 0), height: 30);
        _accentDefaultBtn.Clicked += () => { ThemeManager.Shared.SetCustomAccent(null); AppSettings.Save(); };
        swatchRow.Children.Add(_accentDefaultBtn);
        _accentSwatchButtons.Add((null, _accentDefaultBtn));

        foreach (string hex in AccentSwatches)
        {
            var dot = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(ThemeManager.ParseHex(hex)!.Value) };
            string h = hex;
            var swBtn = new GlassPillButton(dot, hex, 15, width: 30, height: 30, hoverScale: 1.12f, liftY: -1f);
            swBtn.Clicked += () => { ThemeManager.Shared.SetCustomAccent(h); AppSettings.Save(); };
            swatchRow.Children.Add(swBtn);
            _accentSwatchButtons.Add((h, swBtn));
        }

        var card2Stack = new StackPanel { Spacing = 10 };
        card2Stack.Children.Add(opLbl);
        card2Stack.Children.Add(opRow);
        card2Stack.Children.Add(accLbl);
        card2Stack.Children.Add(swatchRow);
        var card2 = new GlassCard(card2Stack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _studioCards.Add(card2);

        // Card 3: Clock Style & Desktop/Dock Behavior
        var clkLbl = CreateSectionLabel(Loc.Shared.ClockStyleLabel);
        var clkRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddClockStylePill(clkRow, ClockStyleKind.ZenDisplay, Loc.Shared.ClockZen);
        AddClockStylePill(clkRow, ClockStyleKind.SplitMatrix, Loc.Shared.ClockSplit);
        AddClockStylePill(clkRow, ClockStyleKind.MinimalNeon, Loc.Shared.ClockNeon);

        var behLbl = CreateSectionLabel(Loc.Shared.BehaviorLabel);
        var behGrid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        behGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        behGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        behGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        behGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _dockToggleTxt = CreateCenteredPillLabel(Loc.Shared.FloatingDockToggle, useZenDots: true, fontSize: 10.5);
        _dockToggleBtn = new GlassPillButton(_dockToggleTxt, Loc.Shared.FloatingDockToggle, 14, new Thickness(12, 0, 12, 0), height: 36);
        _dockToggleBtn.Clicked += () =>
        {
            _floatingDockEnabled = !_floatingDockEnabled;
            AppSettings.Current.FloatingDockEnabled = _floatingDockEnabled;
            FloatingDockChanged?.Invoke(_floatingDockEnabled);
            AppSettings.Save();
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };

        _hotkeyToggleTxt = CreateCenteredPillLabel(Loc.Shared.ShortcutOn, useZenDots: true, fontSize: 10.5);
        _hotkeyToggleBtn = new GlassPillButton(_hotkeyToggleTxt, "Ctrl + Tab", 14, new Thickness(12, 0, 12, 0), height: 36);
        _hotkeyToggleBtn.Clicked += () =>
        {
            _hotkeyEnabled = !_hotkeyEnabled;
            SetHotkeyState(_hotkeyEnabled);
            HotkeyEnabledToggled?.Invoke(_hotkeyEnabled);
            AppSettings.Current.ShortcutEnabled = _hotkeyEnabled;
            AppSettings.Save();
        };

        _soundsToggleTxt = CreateCenteredPillLabel(Loc.Shared.SoundsToggle, useZenDots: true, fontSize: 10.5);
        _soundsToggleBtn = new GlassPillButton(_soundsToggleTxt, Loc.Shared.SoundsToggle, 14, new Thickness(12, 0, 12, 0), height: 36);
        _soundsToggleBtn.Clicked += () =>
        {
            _soundsEnabled = !_soundsEnabled;
            SoundService.Enabled = _soundsEnabled;
            AppSettings.Current.UiSoundsEnabled = _soundsEnabled;
            AppSettings.Save();
            if (_soundsEnabled) SoundService.PlayDroplet();
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };

        _startupToggleTxt = CreateCenteredPillLabel(Loc.Shared.StartupToggle, useZenDots: true, fontSize: 10.5);
        _startupToggleBtn = new GlassPillButton(_startupToggleTxt, Loc.Shared.StartupToggle, 14, new Thickness(12, 0, 12, 0), height: 36);
        _startupToggleBtn.Clicked += async () =>
        {
            _startupEnabled = !_startupEnabled;
            await StartupService.SetEnabledAsync(_startupEnabled);
            _startupEnabled = StartupService.IsEnabled();
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };

        Grid.SetRow(_dockToggleBtn, 0); Grid.SetColumn(_dockToggleBtn, 0);
        Grid.SetRow(_hotkeyToggleBtn, 0); Grid.SetColumn(_hotkeyToggleBtn, 1);
        Grid.SetRow(_soundsToggleBtn, 1); Grid.SetColumn(_soundsToggleBtn, 0);
        Grid.SetRow(_startupToggleBtn, 1); Grid.SetColumn(_startupToggleBtn, 1);
        behGrid.Children.Add(_dockToggleBtn);
        behGrid.Children.Add(_hotkeyToggleBtn);
        behGrid.Children.Add(_soundsToggleBtn);
        behGrid.Children.Add(_startupToggleBtn);

        var card3Stack = new StackPanel { Spacing = 10 };
        card3Stack.Children.Add(clkLbl);
        card3Stack.Children.Add(clkRow);
        card3Stack.Children.Add(behLbl);
        card3Stack.Children.Add(behGrid);
        var card3 = new GlassCard(card3Stack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _studioCards.Add(card3);

        // Card 4: Widgets Manager (In Hub & Pin on Desktop + Lock Desktop Positions)
        var wmLbl = CreateSectionLabel(Loc.Shared.WidgetsManagerLabel);
        _lockWidgetsTxt = CreateCenteredPillLabel(Loc.Shared.LockWidgetsToggle, useZenDots: true, fontSize: 10);
        _lockWidgetsBtn = new GlassPillButton(_lockWidgetsTxt, Loc.Shared.LockWidgetsToggle, 13, new Thickness(12, 0, 12, 0), height: 30);
        _lockWidgetsBtn.Clicked += () =>
        {
            _widgetsLocked = !_widgetsLocked;
            AppSettings.Current.WidgetsLocked = _widgetsLocked;
            AppSettings.Save();
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };

        var wmHeader = new Grid();
        wmHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        wmHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(wmLbl, 0); wmLbl.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_lockWidgetsBtn, 1);
        wmHeader.Children.Add(wmLbl);
        wmHeader.Children.Add(_lockWidgetsBtn);

        _setupDesktopTxt = CreateCenteredPillLabel(Loc.Shared.SetupDesktopBtn, useZenDots: true, fontSize: 10);
        _setupDesktopBtn = new GlassPillButton(_setupDesktopTxt, Loc.Shared.SetupDesktopBtn, 13, new Thickness(12, 0, 12, 0), height: 34);
        _setupDesktopBtn.Clicked += () => SetupDesktopRequested?.Invoke();

        _cleanDesktopTxt = CreateCenteredPillLabel(Loc.Shared.CleanDesktopBtn, useZenDots: true, fontSize: 10);
        _cleanDesktopBtn = new GlassPillButton(_cleanDesktopTxt, Loc.Shared.CleanDesktopBtn, 13, new Thickness(12, 0, 12, 0), height: 34);
        _cleanDesktopBtn.Clicked += () => CleanDesktopRequested?.Invoke();

        _clearDesktopTxt = CreateCenteredPillLabel(Loc.Shared.ClearDesktopBtn, useZenDots: true, fontSize: 10);
        _clearDesktopBtn = new GlassPillButton(_clearDesktopTxt, Loc.Shared.ClearDesktopBtn, 13, new Thickness(12, 0, 12, 0), height: 34);
        _clearDesktopBtn.Clicked += () => ClearDesktopRequested?.Invoke();

        var wmActions = new Grid { ColumnSpacing = 8 };
        wmActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        wmActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        wmActions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_setupDesktopBtn, 0);
        Grid.SetColumn(_cleanDesktopBtn, 1);
        Grid.SetColumn(_clearDesktopBtn, 2);
        wmActions.Children.Add(_setupDesktopBtn);
        wmActions.Children.Add(_cleanDesktopBtn);
        wmActions.Children.Add(_clearDesktopBtn);

        var wmGrid = new Grid { ColumnSpacing = 12, RowSpacing = 8 };
        wmGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        wmGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        WidgetId[] all = WidgetFactory.AllWidgets;
        int totalRows = (all.Length + 1) / 2;
        for (int r = 0; r < totalRows; r++)
            wmGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (int i = 0; i < all.Length; i++)
        {
            WidgetId wid = all[i];
            var rowPanel = CreateWidgetManagerRow(wid);
            Grid.SetRow(rowPanel, i / 2);
            Grid.SetColumn(rowPanel, i % 2);
            wmGrid.Children.Add(rowPanel);
        }

        var card4Stack = new StackPanel { Spacing = 10 };
        card4Stack.Children.Add(wmHeader);
        card4Stack.Children.Add(wmActions);
        card4Stack.Children.Add(wmGrid);
        var card4 = new GlassCard(card4Stack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _studioCards.Add(card4);

        // Card 5: Updates Checker (GitHub Releases & Microsoft Store)
        var updLbl = CreateSectionLabel(Loc.Shared.UpdatesSectionLabel);
        _studioUpdateDot = new Ellipse
        {
            Width = 8,
            Height = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        var updHdrRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            Children = { updLbl, _studioUpdateDot }
        };
        _updGithubTxt = CreateCenteredPillLabel(Loc.Shared.UpdateSourceGitHub, useZenDots: true, fontSize: 10);
        _updGithubBtn = new GlassPillButton(_updGithubTxt, Loc.Shared.UpdateSourceGitHub, 13, new Thickness(12, 0, 12, 0), height: 32);
        _updGithubBtn.Clicked += () =>
        {
            AppSettings.Current.UpdateSource = "GitHub";
            AppSettings.Current.GitHubRepo = UpdateService.OfficialGitHubRepo;
            UpdateChannelBannerText();
            AppSettings.Save();
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };

        _updStoreTxt = CreateCenteredPillLabel(Loc.Shared.UpdateSourceMsStore, useZenDots: true, fontSize: 10);
        _updStoreBtn = new GlassPillButton(_updStoreTxt, Loc.Shared.UpdateSourceMsStore, 13, new Thickness(12, 0, 12, 0), height: 32);
        _updStoreBtn.Clicked += () =>
        {
            AppSettings.Current.UpdateSource = "MicrosoftStore";
            UpdateChannelBannerText();
            AppSettings.Save();
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };

        _updAutoTxt = CreateCenteredPillLabel(Loc.Shared.AutoUpdateToggle, useZenDots: true, fontSize: 10);
        _updAutoBtn = new GlassPillButton(_updAutoTxt, Loc.Shared.AutoUpdateToggle, 13, new Thickness(12, 0, 12, 0), height: 32);
        _updAutoBtn.Clicked += () =>
        {
            AppSettings.Current.AutoCheckUpdates = !AppSettings.Current.AutoCheckUpdates;
            AppSettings.Save();
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };

        var updTopRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (!PackageEnvironment.IsPackaged)
        {
            updTopRow.Children.Add(_updGithubBtn);
            updTopRow.Children.Add(_updStoreBtn);
            updTopRow.Children.Add(_updAutoBtn);
        }

        _updChannelTxt = new TextBlock
        {
            FontFamily = AppFonts.Ui,
            FontSize = AppFonts.Size(11.5, 1),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        UpdateChannelBannerText();

        _updChannelFrame = new Border
        {
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(14, 0, 14, 0),
            Height = 38,
            Child = _updChannelTxt
        };

        _updCheckTxt = CreateCenteredPillLabel(Loc.Shared.CheckUpdatesBtn, useZenDots: true, fontSize: 11.5);
        _updCheckBtn = new GlassPillButton(_updCheckTxt, Loc.Shared.CheckUpdatesBtn, 14, new Thickness(18, 0, 18, 0), height: 38);
        _updCheckBtn.Clicked += () =>
        {
            _dismissedUpdateVersion = null;
            _ = TriggerUpdateCheckAsync(showUpToDateMsg: true);
        };

        _updApplyQuickTxt = CreateCenteredPillLabel(Loc.Shared.UpdateNowBtn, useZenDots: false, fontSize: 11.5);
        _updApplyQuickBtn = new GlassPillButton(_updApplyQuickTxt, Loc.Shared.UpdateNowBtn, 14, new Thickness(16, 0, 16, 0), height: 38)
        {
            Visibility = Visibility.Collapsed
        };
        _updApplyQuickBtn.Clicked += () =>
        {
            if (_pendingUpdate is { HasUpdate: true } pending)
                ShowUpdateModal(pending);
        };

        _updStatusTxt = new TextBlock
        {
            Text = $"v{UpdateService.GetCurrentVersionString()}",
            FontFamily = AppFonts.Ui,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };

        var updBtnStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        updBtnStack.Children.Add(_updApplyQuickBtn);
        updBtnStack.Children.Add(_updCheckBtn);

        var updActionRow = new Grid { ColumnSpacing = 10 };
        updActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        updActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_updChannelFrame, 0);
        Grid.SetColumn(updBtnStack, 1);
        updActionRow.Children.Add(_updChannelFrame);
        updActionRow.Children.Add(updBtnStack);

        var card5Stack = new StackPanel { Spacing = 10 };
        card5Stack.Children.Add(updHdrRow);
        card5Stack.Children.Add(updTopRow);
        card5Stack.Children.Add(updActionRow);
        card5Stack.Children.Add(_updStatusTxt);
        var card5 = new GlassCard(card5Stack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _studioCards.Add(card5);

        // Card 6: Developer Info & AKASS Copyright
        var aboutLbl = CreateSectionLabel(Loc.Shared.AboutDevTitle);
        _aboutDevBodyTxt = new TextBlock
        {
            Text = Loc.Shared.AboutDevBody,
            FontFamily = AppFonts.Ui,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        _visitBlogTxt = CreateCenteredPillLabel(Loc.Shared.VisitBlogBtn, useZenDots: true, fontSize: 10.5);
        _visitBlogBtn = new GlassPillButton(_visitBlogTxt, "https://akass.dev", 14, new Thickness(16, 0, 16, 0), height: 34);
        _visitBlogBtn.Clicked += () =>
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://akass.dev") { UseShellExecute = true });
            }
            catch { }
        };

        _resetDefaultsTxt = CreateCenteredPillLabel(Loc.Shared.ResetDefaultsBtn, useZenDots: false, fontSize: 11);
        _resetDefaultsBtn = new GlassPillButton(_resetDefaultsTxt, Loc.Shared.ResetDefaultsBtn, 14, new Thickness(14, 0, 14, 0), height: 34);
        _resetDefaultsBtn.Clicked += () => ResetDefaultsRequested?.Invoke();

        _uninstallAppTxt = CreateCenteredPillLabel(Loc.Shared.UninstallBtn, useZenDots: false, fontSize: 11);
        _uninstallAppBtn = new GlassPillButton(_uninstallAppTxt, Loc.Shared.UninstallBtn, 14, new Thickness(14, 0, 14, 0), height: 34);
        _uninstallAppBtn.Clicked += ShowUninstallModal;

        var aboutActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        aboutActions.Children.Add(_visitBlogBtn);
        aboutActions.Children.Add(_resetDefaultsBtn);
        if (!PackageEnvironment.IsPackaged)
            aboutActions.Children.Add(_uninstallAppBtn);

        var aboutRow = new Grid { ColumnSpacing = 12 };
        aboutRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        aboutRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_aboutDevBodyTxt, 0);
        Grid.SetColumn(aboutActions, 1);
        aboutRow.Children.Add(_aboutDevBodyTxt);
        aboutRow.Children.Add(aboutActions);

        var card6Stack = new StackPanel { Spacing = 8 };
        card6Stack.Children.Add(aboutLbl);
        card6Stack.Children.Add(aboutRow);
        var card6 = new GlassCard(card6Stack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _studioCards.Add(card6);

        var twoCol = new Grid { ColumnSpacing = 12 };
        twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(card1, 0);
        Grid.SetColumn(card2, 1);
        twoCol.Children.Add(card1);
        twoCol.Children.Add(card2);

        var root = new StackPanel { Spacing = 12, Padding = new Thickness(10, 8, 10, 12) };
        root.Children.Add(heroCard);
        root.Children.Add(twoCol);
        root.Children.Add(card3);
        root.Children.Add(card4);
        root.Children.Add(card5);
        root.Children.Add(card6);

        return new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = root
        };
    }

    private void UpdateChannelBannerText()
    {
        if (_updChannelTxt is null)
            return;
        if (PackageEnvironment.IsPackaged)
        {
            _updChannelTxt.Text = Loc.Shared.UpdateChannelManagedStore;
            return;
        }
        bool isMsStore = string.Equals(AppSettings.Current.UpdateSource, "MicrosoftStore", StringComparison.OrdinalIgnoreCase);
        _updChannelTxt.Text = isMsStore ? Loc.Shared.UpdateChannelStore : Loc.Shared.UpdateChannelGitHub;
    }

    public async System.Threading.Tasks.Task<UpdateCheckResult> TriggerUpdateCheckAsync(bool showUpToDateMsg)
    {
        if (_updStatusTxt is not null) _updStatusTxt.Text = Loc.Shared.CheckingUpdates;
        UpdateCheckResult res = await UpdateService.CheckForUpdatesAsync();
        DispatcherQueue.TryEnqueue(() =>
        {
            if (res.HasUpdate)
            {
                _pendingUpdate = res;
                RefreshUpdateBadgeIndicators();
                if (AppWindow.IsVisible || showUpToDateMsg)
                    ShowUpdateModal(res);
            }
            else if (res.Success)
            {
                _pendingUpdate = null;
                RefreshUpdateBadgeIndicators();
                if (_updStatusTxt is not null)
                {
                    _updStatusTxt.Text = showUpToDateMsg
                        ? $"{Loc.Shared.UpdateUpToDate} (v{res.CurrentVersion})"
                        : $"v{res.CurrentVersion}";
                }
            }
            else if (_updStatusTxt is not null)
            {
                _updStatusTxt.Text = $"{res.ErrorMessage ?? Loc.Shared.UpdateError} (v{res.CurrentVersion})";
            }
        });
        return res;
    }

    private void RefreshUpdateBadgeIndicators()
    {
        bool hasUpdate = _pendingUpdate is { HasUpdate: true };
        Visibility dotVis = hasUpdate ? Visibility.Visible : Visibility.Collapsed;
        if (_navUpdateDot is not null) _navUpdateDot.Visibility = dotVis;
        if (_gearUpdateDot is not null) _gearUpdateDot.Visibility = dotVis;
        if (_studioUpdateDot is not null) _studioUpdateDot.Visibility = dotVis;
        if (_updApplyQuickBtn is not null) _updApplyQuickBtn.Visibility = dotVis;
        if (hasUpdate && _pendingUpdate is not null && _updStatusTxt is not null)
        {
            _updStatusTxt.Text = _updateStagedReady
                ? Loc.Shared.UpdateReadyMsg
                : $"{Loc.Shared.UpdateAvailableTitle} (v{_pendingUpdate.CurrentVersion} -> v{_pendingUpdate.LatestVersion})";
        }
        if (_updApplyQuickTxt is not null)
        {
            _updApplyQuickTxt.Text = _updateStagedReady ? Loc.Shared.RestartNowBtn : Loc.Shared.UpdateNowBtn;
            _updApplyQuickTxt.FontFamily = AppFonts.Ui;
        }
    }

    private Grid BuildUpdateModalOverlay()
    {
        var mark = VectorIcons.NasseqMark(44);
        _updateModalTitle = new TextBlock
        {
            Text = Loc.Shared.UpdateAvailableTitle,
            FontFamily = AppFonts.Ui,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        _updateModalVer = new TextBlock
        {
            FontFamily = AppFonts.ZenDots,
            FontSize = 11.5,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, -1, 0, 1)
        };
        _updateVerPill = new Border
        {
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1.25),
            Padding = new Thickness(18, 6, 18, 6),
            MinHeight = 32,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = _updateModalVer
        };
        _updateModalNotes = new TextBlock
        {
            FontFamily = AppFonts.Ui,
            FontSize = 12.5,
            LineHeight = 22,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 10)
        };
        _updateNotesScroller = new ScrollViewer
        {
            MaxHeight = 240,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(4, 2, 10, 6),
            Content = _updateModalNotes
        };
        _updateNotesFrame = new Border
        {
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1.25),
            Padding = new Thickness(14, 12, 14, 12),
            Child = _updateNotesScroller
        };
        _updateModalStatus = new TextBlock
        {
            FontFamily = AppFonts.Ui,
            FontSize = 11.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };

        _updateNowTxt = CreateCenteredPillLabel(Loc.Shared.UpdateNowBtn, useZenDots: false, fontSize: 12);
        _updateNowBtn = new GlassPillButton(_updateNowTxt, Loc.Shared.UpdateNowBtn, 16, new Thickness(24, 0, 24, 0), height: 40);
        _updateNowBtn.Clicked += async () =>
        {
            if (_updateDownloading) return;
            if (_updateStagedReady)
            {
                RestartForUpdateRequested?.Invoke();
                return;
            }
            if (_pendingUpdate is null) return;

            _updateDownloading = true;
            _updateModalStatus.Text = Loc.Shared.UpdateDownloading;
            _updateModalStatus.Visibility = Visibility.Visible;

            var (readyToRestart, openedExternal) = await UpdateService.DownloadAndStageAsync(_pendingUpdate);
            _updateDownloading = false;

            if (readyToRestart)
            {
                _updateStagedReady = true;
                _updateModalTitle.Text = Loc.Shared.UpdateReadyTitle;
                _updateModalStatus.Text = Loc.Shared.UpdateReadyMsg;
                _updateModalStatus.Visibility = Visibility.Visible;
                _updateNowTxt.Text = Loc.Shared.RestartNowBtn;
                _updateLaterTxt.Text = Loc.Shared.UpdateLaterBtn;
                RefreshUpdateBadgeIndicators();
                return;
            }

            if (openedExternal)
            {
                DismissUpdateModal();
                return;
            }

            _updateModalStatus.Text = Loc.Shared.UpdateError;
        };

        _updateLaterTxt = CreateCenteredPillLabel(Loc.Shared.UpdateLaterBtn, useZenDots: false, fontSize: 12);
        _updateLaterBtn = new GlassPillButton(_updateLaterTxt, Loc.Shared.UpdateLaterBtn, 16, new Thickness(22, 0, 22, 0), height: 40);
        _updateLaterBtn.Clicked += DismissUpdateModal;

        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };
        btnRow.Children.Add(_updateNowBtn);
        btnRow.Children.Add(_updateLaterBtn);

        var stack = new StackPanel { Spacing = 14 };
        stack.Children.Add(mark);
        stack.Children.Add(_updateModalTitle);
        stack.Children.Add(_updateVerPill);
        stack.Children.Add(_updateNotesFrame);
        stack.Children.Add(_updateModalStatus);
        stack.Children.Add(btnRow);

        _updateModalCard = new Border
        {
            Width = 480,
            CornerRadius = new CornerRadius(24),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(26, 22, 26, 22),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = stack
        };

        var overlay = new Grid
        {
            Background = new SolidColorBrush(Color.FromArgb(200, 6, 8, 12)),
            Visibility = Visibility.Collapsed,
            Children = { _updateModalCard }
        };
        return overlay;
    }

    public void ShowUpdateModal(UpdateCheckResult result)
    {
        _pendingUpdate = result;
        _updateStagedReady = UpdateService.HasStagedUpdate;
        _updateModalTitle.Text = _updateStagedReady ? Loc.Shared.UpdateReadyTitle : Loc.Shared.UpdateAvailableTitle;
        _updateModalVer.Text = $"v{result.CurrentVersion}  ->  v{result.LatestVersion}";
        string cleanedNotes = FormatReleaseNotesForUi(result.ReleaseNotes);
        _updateModalNotes.Text = string.IsNullOrWhiteSpace(cleanedNotes) ? result.ActionUrl : cleanedNotes;
        FlowDirection dir = Loc.Shared.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _updateModalNotes.FlowDirection = dir;
        _updateNotesFrame.FlowDirection = dir;
        _updateModalStatus.Text = _updateStagedReady ? Loc.Shared.UpdateReadyMsg : string.Empty;
        _updateModalStatus.Visibility = _updateStagedReady ? Visibility.Visible : Visibility.Collapsed;
        _updateNowTxt.Text = _updateStagedReady ? Loc.Shared.RestartNowBtn : Loc.Shared.UpdateNowBtn;
        _updateNowTxt.FontFamily = AppFonts.Ui;
        _updateLaterTxt.FontFamily = AppFonts.Ui;
        _updateModalOverlay.Visibility = Visibility.Visible;
        _updateNotesScroller?.ChangeView(null, 0, null, disableAnimation: true);
        RefreshUpdateBadgeIndicators();
        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        MotionHelper.AnimateEntrance(_updateModalCard, fromOffsetY: 16f, durationMs: 180);
    }

    private static string FormatReleaseNotesForUi(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var lines = raw.Replace("\r\n", "\n").Split('\n');
        var sb = new System.Text.StringBuilder();
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line == "---" || line == "***")
            {
                if (sb.Length > 0 && !sb.ToString().EndsWith("\n\n"))
                    sb.AppendLine();
                continue;
            }
            if (line.StartsWith('#'))
                line = line.TrimStart('#', ' ');
            if (line.StartsWith("* ") || line.StartsWith("- "))
                line = "• " + line[2..].TrimStart();
            line = line.Replace("**", string.Empty).Replace("`", string.Empty);
            sb.AppendLine(line);
        }
        return sb.ToString().Trim();
    }

    private void DismissUpdateModal()
    {
        _dismissedUpdateVersion = _pendingUpdate?.LatestVersion;
        _updateModalOverlay.Visibility = Visibility.Collapsed;
        RefreshUpdateBadgeIndicators();
    }

    private Grid BuildUninstallModalOverlay()
    {
        _uninstallModalIcon = VectorIcons.Trash(34);
        _uninstallModalTitle = new TextBlock
        {
            Text = Loc.Shared.UninstallModalTitle,
            FontFamily = AppFonts.Ui,
            FontSize = 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
        _uninstallModalBody = new TextBlock
        {
            Text = Loc.Shared.UninstallModalBody,
            FontFamily = AppFonts.Ui,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };

        _uninstallKeepTxt = CreateCenteredPillLabel(Loc.Shared.UninstallKeepBtn, useZenDots: false, fontSize: 11);
        _uninstallKeepBtn = new GlassPillButton(_uninstallKeepTxt, Loc.Shared.UninstallKeepBtn, 14, new Thickness(16, 0, 16, 0), height: 36);
        _uninstallKeepBtn.Clicked += () =>
        {
            DismissUninstallModal();
            UninstallRequested?.Invoke(false);
        };

        _uninstallFullTxt = CreateCenteredPillLabel(Loc.Shared.UninstallFullBtn, useZenDots: false, fontSize: 11);
        _uninstallFullBtn = new GlassPillButton(_uninstallFullTxt, Loc.Shared.UninstallFullBtn, 14, new Thickness(16, 0, 16, 0), height: 36);
        _uninstallFullBtn.Clicked += () =>
        {
            DismissUninstallModal();
            UninstallRequested?.Invoke(true);
        };

        _uninstallCancelTxt = CreateCenteredPillLabel(Loc.Shared.UninstallCancelBtn, useZenDots: false, fontSize: 11);
        _uninstallCancelBtn = new GlassPillButton(_uninstallCancelTxt, Loc.Shared.UninstallCancelBtn, 14, new Thickness(16, 0, 16, 0), height: 36);
        _uninstallCancelBtn.Clicked += DismissUninstallModal;

        var topBtnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        topBtnRow.Children.Add(_uninstallKeepBtn);
        topBtnRow.Children.Add(_uninstallFullBtn);

        var stack = new StackPanel { Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(_uninstallModalIcon);
        stack.Children.Add(_uninstallModalTitle);
        stack.Children.Add(_uninstallModalBody);
        stack.Children.Add(topBtnRow);
        stack.Children.Add(_uninstallCancelBtn);

        _uninstallModalCard = new Border
        {
            Width = 440,
            CornerRadius = new CornerRadius(24),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(24),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = stack
        };

        return new Grid
        {
            Background = new SolidColorBrush(Color.FromArgb(200, 6, 8, 12)),
            Visibility = Visibility.Collapsed,
            Children = { _uninstallModalCard }
        };
    }

    public void ShowUninstallModal()
    {
        if (!AppWindow.IsVisible)
            ShowAndFocus();
        _uninstallModalTitle.Text = Loc.Shared.UninstallModalTitle;
        _uninstallModalBody.Text = Loc.Shared.UninstallModalBody;
        _uninstallKeepTxt.Text = Loc.Shared.UninstallKeepBtn;
        _uninstallFullTxt.Text = Loc.Shared.UninstallFullBtn;
        _uninstallCancelTxt.Text = Loc.Shared.UninstallCancelBtn;
        _uninstallModalOverlay.Visibility = Visibility.Visible;
        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        MotionHelper.AnimateEntrance(_uninstallModalCard, fromOffsetY: 14f, durationMs: 170);
    }

    private void DismissUninstallModal()
    {
        _uninstallModalOverlay.Visibility = Visibility.Collapsed;
    }

    private TextBlock CreateSectionLabel(string text)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontFamily = AppFonts.Ui,
            FontSize = AppFonts.Size(11),
            FontWeight = FontWeights.Normal,
            CharacterSpacing = Loc.Shared.IsArabic ? 0 : 40
        };
        _studioSectionLabels.Add(tb);
        return tb;
    }

    private void AddStudioThemePill(StackPanel host, GlassThemeId id, string title)
    {
        var lbl = CreateCenteredPillLabel(title, useZenDots: true, fontSize: 10);
        var btn = new GlassPillButton(lbl, title, 14, new Thickness(12, 0, 12, 0), height: 32);
        btn.Clicked += () => { ThemeManager.Shared.SetTheme(id); AppSettings.Save(); };
        _studioThemeButtons.Add((id, btn, lbl));
        host.Children.Add(btn);
    }

    private void AddClockStylePill(StackPanel host, ClockStyleKind style, string title)
    {
        var lbl = CreateCenteredPillLabel(title, useZenDots: true, fontSize: 10.5);
        var btn = new GlassPillButton(lbl, title, 14, new Thickness(14, 0, 14, 0), height: 34);
        btn.Clicked += () =>
        {
            _clockWidget.SetStyle(style);
            ClockStyleChanged?.Invoke(style);
            AppSettings.Current.ClockStyle = style.ToString();
            AppSettings.Save();
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };
        _clockStyleButtons.Add((style, btn, lbl));
        host.Children.Add(btn);
    }

    private Grid CreateWidgetManagerRow(WidgetId wid)
    {
        var nameTxt = new TextBlock
        {
            Text = WidgetFactory.GetLocalizedName(wid),
            FontFamily = AppFonts.ZenDots,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        GlassPillButton? hubBtn = null;
        TextBlock? hubTxt = null;
        if (wid != WidgetId.MiniPill)
        {
            hubTxt = CreateCenteredPillLabel(Loc.Shared.InHubBadge, useZenDots: true, fontSize: 9.5);
            hubBtn = new GlassPillButton(hubTxt, Loc.Shared.InHubBadge, 11, new Thickness(9, 0, 9, 0), height: 26, hoverScale: 1.05f, liftY: 0f);
            hubBtn.Clicked += () => ToggleWorkspaceWidgetVisibility(wid);
        }

        var deskTxt = CreateCenteredPillLabel(Loc.Shared.OnDesktopBadge, useZenDots: true, fontSize: 9.5);
        var deskBtn = new GlassPillButton(deskTxt, Loc.Shared.OnDesktopBadge, 11, new Thickness(9, 0, 9, 0), height: 26, hoverScale: 1.05f, liftY: 0f);
        deskBtn.Clicked += () =>
        {
            bool currentlyOnDesktop = IsDesktopWidgetActive?.Invoke(wid) ?? false;
            DesktopWidgetToggled?.Invoke(wid, !currentlyOnDesktop);
        };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (hubBtn is not null)
            actions.Children.Add(hubBtn);
        actions.Children.Add(deskBtn);

        var row = new Grid
        {
            ColumnSpacing = 8,
            Padding = new Thickness(4, 3, 4, 3)
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(nameTxt, 0);
        Grid.SetColumn(actions, 1);
        row.Children.Add(nameTxt);
        row.Children.Add(actions);

        _widgetManagerRows.Add((wid, nameTxt, hubBtn, hubTxt, deskBtn, deskTxt));
        return row;
    }

    private void AddWorkspaceWidget(WidgetId id, FrameworkElement widgetElement, int wideSpan, int compactSpan)
    {
        var pinIcon = VectorIcons.Pin(11);
        var pinBtn = new GlassPillButton(
            pinIcon,
            Loc.Shared.TipPinDesktop,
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
        pinBtn.Clicked += () =>
        {
            bool currentlyOnDesktop = IsDesktopWidgetActive?.Invoke(id) ?? false;
            DesktopWidgetToggled?.Invoke(id, !currentlyOnDesktop);
        };

        var container = new Grid();
        container.Children.Add(widgetElement);
        container.Children.Add(pinBtn);

        container.PointerEntered += (_, _) => pinBtn.Opacity = 0.95;
        container.PointerExited += (_, _) =>
        {
            bool pinned = IsDesktopWidgetActive?.Invoke(id) ?? false;
            pinBtn.Opacity = pinned ? 0.65 : 0;
        };

        _workspaceEntries.Add((id, container, pinBtn, pinIcon, wideSpan, compactSpan));
        _bentoGrid.Children.Add(container);
    }

    private void ToggleWorkspaceWidgetVisibility(WidgetId id)
    {
        string key = id.ToString();
        var hidden = AppSettings.Current.HiddenWorkspaceWidgets;
        if (!hidden.Remove(key))
            hidden.Add(key);
        AppSettings.Save();
        ApplyResponsiveGrid(_isCompactLayout);
        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
    }

    public void RefreshDesktopWidgetStates()
    {
        DispatcherQueue.TryEnqueue(() => ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false));
    }

    public void SyncDockState(bool enabled)
    {
        _floatingDockEnabled = enabled;
        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
    }

    private void SetupSafeHeaderDrag(Grid headerGrid)
    {
        headerGrid.PointerPressed += (_, e) =>
        {
            if (e.Handled || !ReferenceEquals(e.OriginalSource, headerGrid))
                return;
            if (!e.GetCurrentPoint(headerGrid).Properties.IsLeftButtonPressed)
                return;

            if (NativeMethods.GetCursorPos(out _dragStartCursor))
            {
                _dragCandidate = true;
                _isDragging = false;
                _dragStartWindowPos = AppWindow.Position;
                headerGrid.CapturePointer(e.Pointer);
            }
        };

        headerGrid.PointerMoved += (_, e) =>
        {
            if (!_dragCandidate)
                return;

            if (!e.GetCurrentPoint(headerGrid).Properties.IsLeftButtonPressed)
            {
                CancelDrag(headerGrid, e.Pointer);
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

        headerGrid.PointerReleased += (_, e) => CancelDrag(headerGrid, e.Pointer);
        headerGrid.PointerCaptureLost += (_, _) =>
        {
            _dragCandidate = false;
            _isDragging = false;
        };
    }

    private void CancelDrag(Grid headerGrid, Pointer pointer)
    {
        _dragCandidate = false;
        _isDragging = false;
        try { headerGrid.ReleasePointerCapture(pointer); } catch { }
    }

    public void ShowAndFocus()
    {
        if (AppWindow is null)
            return;
        if (!AppWindow.IsVisible)
            PositionCentered();

        AppWindow.Show(true);
        Activate();
        NativeMethods.ApplyBorderlessGlassFrame(_handle);
        RefreshFastWidgets();
        RefreshMediaAndVolume();
        _tickTimer.Start();
        _slowTimer.Start();
        MotionHelper.AnimateEntrance(_contentHost, fromOffsetY: 12f, durationMs: 180);

        if (_pendingUpdate is { HasUpdate: true } pending &&
            !string.Equals(_dismissedUpdateVersion, pending.LatestVersion, StringComparison.OrdinalIgnoreCase))
        {
            ShowUpdateModal(pending);
        }
    }

    public void HideToTray()
    {
        _tickTimer.Stop();
        _slowTimer.Stop();
        AppWindow?.Hide();
    }

    public void ToggleVisibility()
    {
        if (AppWindow is null)
            return;
        if (AppWindow.IsVisible)
            HideToTray();
        else
            ShowAndFocus();
    }

    public void SetHotkeyState(bool active, string label = "Ctrl + Tab")
    {
        _hotkeyEnabled = active;
        if (_hotkeyToggleTxt is not null)
            _hotkeyToggleTxt.Text = active ? Loc.Shared.ShortcutOn : Loc.Shared.ShortcutOff;
        _dockBar.SetShortcutLabel(label, active);
        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
    }

    private void ApplyLanguage()
    {
        Title = Loc.Shared.AppWindowTitle;
        var uiFont = AppFonts.Ui;
        var brandFont = AppFonts.Brand;

        _brandTitle.Text = Loc.Shared.BrandName;
        _brandTitle.FontFamily = brandFont;
        _brandTitle.FontSize = Loc.Shared.IsArabic ? 17 : 14;
        _brandTitle.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 30;
        _brandTitle.FontWeight = FontWeights.Normal;

        if (_navButtons.Count >= 4)
        {
            _navButtons[0].Label.Text = Loc.Shared.TabWorkspace;
            _navButtons[1].Label.Text = Loc.Shared.TabCustomize;
            _navButtons[2].Label.Text = Loc.Shared.TabShortcuts;
            _navButtons[3].Label.Text = Loc.Shared.TabStudio;
            foreach (var (_, _, lbl) in _navButtons)
            {
                lbl.FontFamily = uiFont;
                lbl.FontSize = AppFonts.Size(11, 2);
                lbl.FontWeight = FontWeights.Normal;
            }
        }

        foreach (var (_, _, lbl) in _themeButtons)
        {
            lbl.FontFamily = AppFonts.ZenDots;
            lbl.FontSize = 10.5;
        }

        if (_shortcutsView is not null) ApplyShortcutsLanguage();
        if (_studioView is not null) ApplyStudioLanguage();

        _updateModalTitle.Text = Loc.Shared.UpdateAvailableTitle; _updateModalTitle.FontFamily = uiFont;
        _updateModalNotes.FontFamily = uiFont;
        _updateModalStatus.FontFamily = uiFont;
        _updateNowTxt.Text = _updateStagedReady ? Loc.Shared.RestartNowBtn : Loc.Shared.UpdateNowBtn; _updateNowTxt.FontFamily = uiFont; _updateNowTxt.FontSize = AppFonts.Size(11, 1.5);
        _updateLaterTxt.Text = Loc.Shared.UpdateLaterBtn; _updateLaterTxt.FontFamily = uiFont; _updateLaterTxt.FontSize = AppFonts.Size(11, 1.5);

        _uninstallModalTitle.Text = Loc.Shared.UninstallModalTitle; _uninstallModalTitle.FontFamily = uiFont;
        _uninstallModalBody.Text = Loc.Shared.UninstallModalBody; _uninstallModalBody.FontFamily = uiFont;
        _uninstallKeepTxt.Text = Loc.Shared.UninstallKeepBtn; _uninstallKeepTxt.FontFamily = uiFont; _uninstallKeepTxt.FontSize = AppFonts.Size(11, 1.5);
        _uninstallFullTxt.Text = Loc.Shared.UninstallFullBtn; _uninstallFullTxt.FontFamily = uiFont; _uninstallFullTxt.FontSize = AppFonts.Size(11, 1.5);
        _uninstallCancelTxt.Text = Loc.Shared.UninstallCancelBtn; _uninstallCancelTxt.FontFamily = uiFont; _uninstallCancelTxt.FontSize = AppFonts.Size(11, 1.5);

        ToolTipService.SetToolTip(_settingsButton, Loc.Shared.TipSettings);
        ToolTipService.SetToolTip(_pinButton, Loc.Shared.TipPin);
        ToolTipService.SetToolTip(_hideButton, Loc.Shared.TipHide);
        ToolTipService.SetToolTip(_exitButton, Loc.Shared.TipExit);

        foreach (IThemedWidget widget in _widgets)
            widget.ApplyLanguage();

        if (_customizeView is not null) ApplyCustomizeLanguage();
        ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
    }

    private void ApplyShortcutsLanguage()
    {
        var uiFont = AppFonts.Ui;
        _shortcutsHeroTitle.Text = Loc.Shared.ShortcutsHeroTitle; _shortcutsHeroTitle.FontFamily = uiFont; _shortcutsHeroTitle.FontSize = AppFonts.Size(17.5, 1.5);
        _shortcutsHeroSub.Text = Loc.Shared.ShortcutsHeroSub; _shortcutsHeroSub.FontFamily = uiFont; _shortcutsHeroSub.FontSize = AppFonts.Size(12.5, 1);
        _trySwitcherLbl.Text = Loc.Shared.TryNowBtn; _trySwitcherLbl.FontFamily = uiFont; _trySwitcherLbl.FontSize = AppFonts.Size(11, 1.5);
        _tryMediaSwitcherLbl.Text = Loc.Shared.TrayOpenMediaSwitcher; _tryMediaSwitcherLbl.FontFamily = uiFont; _tryMediaSwitcherLbl.FontSize = AppFonts.Size(11, 1.5);
        _keybindSystemHeader.Text = Loc.Shared.KeybindSystemGroup; _keybindSystemHeader.FontFamily = uiFont; _keybindSystemHeader.FontSize = AppFonts.Size(11); _keybindSystemHeader.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 35;
        _keybindWidgetsHeader.Text = Loc.Shared.KeybindWidgetsGroup; _keybindWidgetsHeader.FontFamily = uiFont; _keybindWidgetsHeader.FontSize = AppFonts.Size(11); _keybindWidgetsHeader.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 35;

        foreach (var row in _keybindRows)
        {
            row.TitleTxt.Text = Loc.Shared.GetKeybindTitle(row.Action);
            row.TitleTxt.FontFamily = uiFont;
            row.TitleTxt.FontSize = AppFonts.Size(12, 1.5);
            row.PillTxt.FontSize = 10.5;
        }

        if (_shortcutTitles.Count >= 6)
        {
            _shortcutTitles[0].Text = Loc.Shared.ScCtrlTabTitle; _shortcutDescs[0].Text = Loc.Shared.ScCtrlTabDesc;
            _shortcutTitles[1].Text = Loc.Shared.ScShiftTabTitle; _shortcutDescs[1].Text = Loc.Shared.ScShiftTabDesc;
            _shortcutTitles[2].Text = Loc.Shared.ScSpaceTitle; _shortcutDescs[2].Text = Loc.Shared.ScSpaceDesc;
            _shortcutTitles[3].Text = Loc.Shared.ScEscTitle; _shortcutDescs[3].Text = Loc.Shared.ScEscDesc;
            _shortcutTitles[4].Text = Loc.Shared.ScDockTitle; _shortcutDescs[4].Text = Loc.Shared.ScDockDesc;
            _shortcutTitles[5].Text = Loc.Shared.ScStudioTitle; _shortcutDescs[5].Text = Loc.Shared.ScStudioDesc;
            for (int i = 0; i < 6; i++)
            {
                _shortcutTitles[i].FontFamily = uiFont;
                _shortcutTitles[i].FontSize = AppFonts.Size(14, 1.5);
                _shortcutDescs[i].FontFamily = uiFont;
                _shortcutDescs[i].FontSize = AppFonts.Size(12, 1);
            }
        }
    }

    private void ApplyStudioLanguage()
    {
        var uiFont = AppFonts.Ui;
        foreach (var (_, _, lbl) in _studioThemeButtons)
        {
            lbl.FontFamily = AppFonts.ZenDots;
            lbl.FontSize = 11;
        }

        _studioHeroTitle.Text = Loc.Shared.StudioTitle; _studioHeroTitle.FontFamily = uiFont; _studioHeroTitle.FontSize = AppFonts.Size(18, 1.5);
        _studioHeroSub.Text = Loc.Shared.StudioSubtitle; _studioHeroSub.FontFamily = uiFont; _studioHeroSub.FontSize = AppFonts.Size(12.5, 1);
        if (_studioSectionLabels.Count >= 9)
        {
            _studioSectionLabels[0].Text = Loc.Shared.LanguageLabel;
            _studioSectionLabels[1].Text = Loc.Shared.ThemeLabel;
            _studioSectionLabels[2].Text = Loc.Shared.OpacityLabel;
            _studioSectionLabels[3].Text = Loc.Shared.AccentLabel;
            _studioSectionLabels[4].Text = Loc.Shared.ClockStyleLabel;
            _studioSectionLabels[5].Text = Loc.Shared.BehaviorLabel;
            _studioSectionLabels[6].Text = Loc.Shared.WidgetsManagerLabel;
            _studioSectionLabels[7].Text = Loc.Shared.UpdatesSectionLabel;
            _studioSectionLabels[8].Text = Loc.Shared.AboutDevTitle;
            foreach (var lbl in _studioSectionLabels)
            {
                lbl.FontFamily = uiFont;
                lbl.FontSize = AppFonts.Size(11, 1.5);
                lbl.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 35;
                lbl.FontWeight = FontWeights.Normal;
            }
        }

        if (_clockStyleButtons.Count >= 3)
        {
            _clockStyleButtons[0].Label.Text = Loc.Shared.ClockZen;
            _clockStyleButtons[1].Label.Text = Loc.Shared.ClockSplit;
            _clockStyleButtons[2].Label.Text = Loc.Shared.ClockNeon;
            foreach (var (_, _, lbl) in _clockStyleButtons)
            {
                lbl.FontFamily = uiFont;
                lbl.FontSize = AppFonts.Size(11, 1.5);
            }
        }

        _accentDefaultTxt.Text = Loc.Shared.AccentDefaultBtn; _accentDefaultTxt.FontFamily = uiFont; _accentDefaultTxt.FontSize = AppFonts.Size(10.5, 1.5);
        _langEnTxt.FontFamily = AppFonts.ZenDots; _langEnTxt.FontSize = 11.5;
        _langArTxt.FontFamily = AppFonts.Changa; _langArTxt.FontSize = 14;
        _dockToggleTxt.Text = Loc.Shared.FloatingDockToggle; _dockToggleTxt.FontFamily = uiFont; _dockToggleTxt.FontSize = AppFonts.Size(11, 1.5);
        _hotkeyToggleTxt.Text = _hotkeyEnabled ? Loc.Shared.ShortcutOn : Loc.Shared.ShortcutOff; _hotkeyToggleTxt.FontFamily = uiFont; _hotkeyToggleTxt.FontSize = AppFonts.Size(11, 1.5);
        _soundsToggleTxt.Text = Loc.Shared.SoundsToggle; _soundsToggleTxt.FontFamily = uiFont; _soundsToggleTxt.FontSize = AppFonts.Size(11, 1.5);
        _startupToggleTxt.Text = _startupEnabled ? Loc.Shared.StartupToggleOn : Loc.Shared.StartupToggleOff; _startupToggleTxt.FontFamily = uiFont; _startupToggleTxt.FontSize = AppFonts.Size(11, 1.5);
        _lockWidgetsTxt.Text = Loc.Shared.LockWidgetsToggle; _lockWidgetsTxt.FontFamily = uiFont; _lockWidgetsTxt.FontSize = AppFonts.Size(10.5, 1.5);
        _setupDesktopTxt.Text = Loc.Shared.SetupDesktopBtn; _setupDesktopTxt.FontFamily = uiFont; _setupDesktopTxt.FontSize = AppFonts.Size(11, 1.5);
        _cleanDesktopTxt.Text = Loc.Shared.CleanDesktopBtn; _cleanDesktopTxt.FontFamily = uiFont; _cleanDesktopTxt.FontSize = AppFonts.Size(11, 1.5);
        _clearDesktopTxt.Text = Loc.Shared.ClearDesktopBtn; _clearDesktopTxt.FontFamily = uiFont; _clearDesktopTxt.FontSize = AppFonts.Size(11, 1.5);

        _updGithubTxt.Text = Loc.Shared.UpdateSourceGitHub; _updGithubTxt.FontFamily = uiFont; _updGithubTxt.FontSize = AppFonts.Size(10.5, 1.5);
        _updStoreTxt.Text = Loc.Shared.UpdateSourceMsStore; _updStoreTxt.FontFamily = uiFont; _updStoreTxt.FontSize = AppFonts.Size(10.5, 1.5);
        _updAutoTxt.Text = Loc.Shared.AutoUpdateToggle; _updAutoTxt.FontFamily = uiFont; _updAutoTxt.FontSize = AppFonts.Size(10.5, 1.5);
        _updCheckTxt.Text = PackageEnvironment.IsPackaged ? Loc.Shared.OpenStoreUpdatesBtn : Loc.Shared.CheckUpdatesBtn;
        _updCheckTxt.FontFamily = uiFont;
        _updCheckTxt.FontSize = AppFonts.Size(11, 1.5);
        _updApplyQuickTxt.Text = _updateStagedReady ? Loc.Shared.RestartNowBtn : Loc.Shared.UpdateNowBtn;
        _updApplyQuickTxt.FontFamily = uiFont;
        _updApplyQuickTxt.FontSize = AppFonts.Size(11, 1.5);
        UpdateChannelBannerText();
        _updChannelTxt.FontFamily = uiFont;
        _updChannelTxt.FontSize = AppFonts.Size(11.5, 1);
        _updStatusTxt.FontFamily = uiFont; _updStatusTxt.FontSize = AppFonts.Size(11.5, 1.5);
        _aboutDevBodyTxt.Text = Loc.Shared.AboutDevBody; _aboutDevBodyTxt.FontFamily = uiFont;
        _visitBlogTxt.Text = Loc.Shared.VisitBlogBtn; _visitBlogTxt.FontFamily = uiFont;
        _resetDefaultsTxt.Text = Loc.Shared.ResetDefaultsBtn; _resetDefaultsTxt.FontFamily = uiFont; _resetDefaultsTxt.FontSize = AppFonts.Size(11, 1.5);
        _uninstallAppTxt.Text = Loc.Shared.UninstallBtn; _uninstallAppTxt.FontFamily = uiFont; _uninstallAppTxt.FontSize = AppFonts.Size(11, 1.5);

        foreach (var row in _widgetManagerRows)
        {
            row.NameTxt.Text = WidgetFactory.GetLocalizedName(row.Id);
            row.NameTxt.FontFamily = uiFont;
            row.NameTxt.FontSize = AppFonts.Size(11.5, 1.5);
            if (row.HubTxt is not null)
            {
                row.HubTxt.Text = Loc.Shared.InHubBadge;
                row.HubTxt.FontFamily = uiFont;
                row.HubTxt.FontSize = AppFonts.Size(10, 1.5);
            }
            row.DesktopTxt.Text = Loc.Shared.OnDesktopBadge;
            row.DesktopTxt.FontFamily = uiFont;
            row.DesktopTxt.FontSize = AppFonts.Size(10, 1.5);
        }
    }

    private void OnRootResized(double width)
    {
        bool compact = width < 780;
        _brandTitle.Visibility = width < 820 ? Visibility.Collapsed : Visibility.Visible;
        if (compact != _isCompactLayout)
        {
            _isCompactLayout = compact;
            ApplyResponsiveGrid(compact);
        }
    }

    private void ApplyResponsiveGrid(bool compact)
    {
        _bentoGrid.ColumnDefinitions.Clear();
        _bentoGrid.RowDefinitions.Clear();

        int cols = compact ? 2 : 3;
        for (int c = 0; c < cols; c++)
            _bentoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var hidden = AppSettings.Current.HiddenWorkspaceWidgets;
        int curRow = 0;
        int curCol = 0;
        bool placedAny = false;

        foreach (var entry in _workspaceEntries)
        {
            string entryKey = entry.Id.ToString();
            bool visible = !hidden.Exists(k => string.Equals(k, entryKey, StringComparison.OrdinalIgnoreCase));
            entry.Container.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (!visible)
                continue;

            int span = Math.Min(cols, compact ? entry.CompactSpan : entry.WideSpan);
            if (curCol + span > cols)
            {
                curRow++;
                curCol = 0;
            }

            SetCell(entry.Container, curRow, curCol, span);
            curCol += span;
            placedAny = true;
            if (curCol >= cols)
            {
                curRow++;
                curCol = 0;
            }
        }

        int totalRows = !placedAny ? 1 : (curCol > 0 ? curRow + 1 : curRow);
        for (int r = 0; r < totalRows; r++)
            _bentoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
    }

    private static void SetCell(FrameworkElement element, int row, int col, int colSpan)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, col);
        Grid.SetColumnSpan(element, colSpan);
    }

    private void PositionCentered()
    {
        nint fg = NativeMethods.GetForegroundWindow();
        NativeMethods.GetMonitorWorkArea(fg, useCursorIfZero: true, out int workLeft, out int workTop, out int workWidth, out int workHeight);

        AppWindow.Move(new PointInt32(workLeft + workWidth / 4, workTop + workHeight / 4));
        double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;
        int minW = (int)Math.Round(660 * scale);
        int minH = (int)Math.Round(500 * scale);
        int w = Math.Clamp((int)Math.Round(DefaultLogicalWidth * scale), Math.Min(minW, workWidth - 24), workWidth - 24);
        int h = Math.Clamp((int)Math.Round(DefaultLogicalHeight * scale), Math.Min(minH, workHeight - 24), workHeight - 24);
        int x = workLeft + (workWidth - w) / 2;
        int y = workTop + (workHeight - h) / 2;

        AppWindow.MoveAndResize(new RectInt32(x, y, w, h));
    }

    private void RefreshFastWidgets()
    {
        _clockWidget.Update();
        TelemetrySnapshot snap = _telemetry.Sample();
        _cpuWidget.Update(snap);
        _ramWidget.Update(snap);
        _batteryWidget.Update(snap);
        _storageWidget.Update(snap);
        _networkWidget.Update(_networkTelemetry.Sample());
    }

    private void RefreshMediaAndVolume()
    {
        _mediaWidget.RefreshAsync(DispatcherQueue);
        _quickControlWidget.RefreshVolume();
    }

    private void ApplyTheme(GlassTheme theme, bool debounceBackdrop)
    {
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
        _orbPrimary.Fill = theme.OrbPrimaryBrush;
        _orbSecondary.Fill = theme.OrbSecondaryBrush;

        _brandTitle.Foreground = theme.TextPrimaryBrush;

        _navCapsule.Background = theme.PillBrush;
        _navCapsule.BorderBrush = theme.GlassBorderBrush;
        foreach (var (tab, btn, lbl) in _navButtons)
        {
            bool active = tab == _activeTab;
            btn.SetAppearance(active ? theme.AccentBrush : new SolidColorBrush(Colors.Transparent), active ? theme.AccentBorderBrush : new SolidColorBrush(Colors.Transparent));
            lbl.Foreground = active ? theme.WhiteBrush : theme.TextSecondaryBrush;
        }

        StyleThemeList(_themeButtons, theme);

        _controlsCapsule.Background = theme.PillBrush;
        _controlsCapsule.BorderBrush = theme.GlassBorderBrush;
        StyleCornerButton(_settingsButton, _settingsIcon, theme, highlighted: _activeTab == DashboardTab.Studio);
        StyleCornerButton(_pinButton, _pinIcon, theme, highlighted: _isPinned);
        StyleCornerButton(_hideButton, _hideIcon, theme, highlighted: false);
        StyleCornerButton(_exitButton, _exitIcon, theme, highlighted: false);

        if (_shortcutsView is not null)
        {
            foreach (GlassCard c in _shortcutCards) c.ApplyTheme(theme);
            _shortcutsHeroTitle.Foreground = theme.TextPrimaryBrush;
            _shortcutsHeroSub.Foreground = theme.TextSecondaryBrush;
            _trySwitcherBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush);
            _trySwitcherLbl.Foreground = theme.WhiteBrush;
            _tryMediaSwitcherBtn.SetAppearance(theme.AccentGlowBrush, theme.AccentBorderBrush);
            _tryMediaSwitcherLbl.Foreground = theme.AccentBrush;
            _keybindSystemHeader.Foreground = theme.TextMutedBrush;
            _keybindWidgetsHeader.Foreground = theme.TextMutedBrush;

            foreach (var row in _keybindRows)
            {
                bool recording = _recordingAction == row.Action;
                string disp = recording ? Loc.Shared.KeybindRecordPrompt : GetKeybindDisplay(row.Action);
                bool activeBind = recording || (AppSettings.Current.Keybinds.TryGetValue(row.Action.ToString(), out var cfg) && !cfg.IsEmpty);
                row.TitleTxt.Foreground = theme.TextPrimaryBrush;
                row.PillTxt.Text = disp;
                row.PillTxt.FontFamily = recording ? AppFonts.Ui : AppFonts.ZenDots;
                row.PillBtn.SetAppearance(
                    recording ? theme.AccentBrush : (activeBind ? theme.AccentGlowBrush : theme.PillBrush),
                    activeBind ? theme.AccentBorderBrush : theme.GlassBorderBrush);
                row.PillTxt.Foreground = recording ? theme.WhiteBrush : (activeBind ? theme.AccentBrush : theme.TextMutedBrush);
            }

            for (int i = 0; i < _keycapBadges.Count; i++)
            {
                _keycapBadges[i].Background = theme.AccentGlowBrush;
                _keycapBadges[i].BorderBrush = theme.AccentBorderBrush;
                _keycapTexts[i].Foreground = theme.AccentBrush;
                _shortcutTitles[i].Foreground = theme.TextPrimaryBrush;
                _shortcutDescs[i].Foreground = theme.TextSecondaryBrush;
            }
        }

        if (_studioView is not null)
        {
            StyleThemeList(_studioThemeButtons, theme);
            foreach (GlassCard c in _studioCards) c.ApplyTheme(theme);
            _studioHeroTitle.Foreground = theme.TextPrimaryBrush;
            _studioHeroSub.Foreground = theme.TextSecondaryBrush;
            foreach (TextBlock lbl in _studioSectionLabels) lbl.Foreground = theme.TextMutedBrush;

            bool isEn = !Loc.Shared.IsArabic;
            _langEnBtn.SetAppearance(isEn ? theme.AccentBrush : theme.PillBrush, isEn ? theme.AccentBorderBrush : theme.GlassBorderBrush);
            _langEnTxt.Foreground = isEn ? theme.WhiteBrush : theme.TextSecondaryBrush;
            _langArBtn.SetAppearance(!isEn ? theme.AccentBrush : theme.PillBrush, !isEn ? theme.AccentBorderBrush : theme.GlassBorderBrush);
            _langArTxt.Foreground = !isEn ? theme.WhiteBrush : theme.TextSecondaryBrush;

            _updatingOpacitySlider = true;
            int opPct = (int)Math.Round(ThemeManager.Shared.GlassOpacity * 100);
            _opacitySlider.Value = opPct;
            _opacitySlider.Foreground = theme.AccentBrush;
            _opacityValueTxt.Text = $"{opPct}%";
            _opacityValueTxt.Foreground = theme.TextPrimaryBrush;
            _updatingOpacitySlider = false;

            foreach (var (hex, swBtn) in _accentSwatchButtons)
            {
                bool active = string.Equals(hex, ThemeManager.Shared.CustomAccentHex, StringComparison.OrdinalIgnoreCase);
                swBtn.SetAppearance(
                    hex is null && active ? theme.AccentBrush : theme.PillBrush,
                    active ? theme.AccentBorderBrush : theme.GlassBorderBrush);
                if (hex is null)
                    _accentDefaultTxt.Foreground = active ? theme.WhiteBrush : theme.TextSecondaryBrush;
            }

            foreach (var (style, btn, lbl) in _clockStyleButtons)
            {
                bool active = style == _clockWidget.Style;
                btn.SetAppearance(active ? theme.AccentBrush : theme.PillBrush, active ? theme.AccentBorderBrush : theme.GlassBorderBrush);
                lbl.Foreground = active ? theme.WhiteBrush : theme.TextSecondaryBrush;
            }

            StyleToggle(_dockToggleBtn, _dockToggleTxt, _floatingDockEnabled, theme);
            StyleToggle(_hotkeyToggleBtn, _hotkeyToggleTxt, _hotkeyEnabled, theme);
            StyleToggle(_soundsToggleBtn, _soundsToggleTxt, _soundsEnabled, theme);
            _startupToggleTxt.Text = _startupEnabled ? Loc.Shared.StartupToggleOn : Loc.Shared.StartupToggleOff;
            StyleToggle(_startupToggleBtn, _startupToggleTxt, _startupEnabled, theme);
            StyleToggle(_lockWidgetsBtn, _lockWidgetsTxt, _widgetsLocked, theme);
            _aboutDevBodyTxt.Foreground = theme.TextSecondaryBrush;
            _visitBlogBtn.SetAppearance(theme.AccentGlowBrush, theme.AccentBorderBrush);
            _visitBlogTxt.Foreground = theme.AccentBrush;
            _resetDefaultsBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
            _resetDefaultsTxt.Foreground = theme.TextSecondaryBrush;
            var dangerBg = new SolidColorBrush(Color.FromArgb(42, 239, 68, 68));
            var dangerBorder = new SolidColorBrush(Color.FromArgb(145, 239, 68, 68));
            var dangerFg = new SolidColorBrush(Color.FromArgb(255, 248, 113, 113));
            _uninstallAppBtn.SetAppearance(dangerBg, dangerBorder);
            _uninstallAppTxt.Foreground = dangerFg;

            bool isMsStore = string.Equals(AppSettings.Current.UpdateSource, "MicrosoftStore", StringComparison.OrdinalIgnoreCase);
            StyleToggle(_updGithubBtn, _updGithubTxt, !isMsStore, theme);
            StyleToggle(_updStoreBtn, _updStoreTxt, isMsStore, theme);
            StyleToggle(_updAutoBtn, _updAutoTxt, AppSettings.Current.AutoCheckUpdates, theme);
            _updCheckBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush);
            _updCheckTxt.Foreground = theme.WhiteBrush;
            _updApplyQuickBtn.SetAppearance(theme.AccentGlowBrush, theme.AccentBorderBrush);
            _updApplyQuickTxt.Foreground = theme.AccentBrush;
            if (_studioUpdateDot is not null) _studioUpdateDot.Fill = theme.AccentBrush;
            _updStatusTxt.Foreground = theme.TextSecondaryBrush;

            _updChannelFrame.Background = theme.PillBrush;
            _updChannelFrame.BorderBrush = theme.GlassBorderBrush;
            _updChannelTxt.Foreground = theme.TextSecondaryBrush;

            _setupDesktopBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush);
            _setupDesktopTxt.Foreground = theme.WhiteBrush;
            _cleanDesktopBtn.SetAppearance(theme.AccentGlowBrush, theme.AccentBorderBrush);
            _cleanDesktopTxt.Foreground = theme.AccentBrush;
            _clearDesktopBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
            _clearDesktopTxt.Foreground = theme.TextSecondaryBrush;

            var hidden = AppSettings.Current.HiddenWorkspaceWidgets;
            foreach (var row in _widgetManagerRows)
            {
                row.NameTxt.Foreground = theme.TextPrimaryBrush;
                if (row.HubBtn is not null && row.HubTxt is not null)
                {
                    string rowKey = row.Id.ToString();
                    bool inHub = !hidden.Exists(k => string.Equals(k, rowKey, StringComparison.OrdinalIgnoreCase));
                    StyleToggle(row.HubBtn, row.HubTxt, inHub, theme);
                }
                bool onDesk = IsDesktopWidgetActive?.Invoke(row.Id) ?? false;
                StyleToggle(row.DesktopBtn, row.DesktopTxt, onDesk, theme);
            }
        }

        Color modalBg = theme.Id == GlassThemeId.FrostedAlabaster
            ? Color.FromArgb(248, 244, 247, 252)
            : Color.FromArgb(246, 17, 19, 27);
        var modalBgBrush = new SolidColorBrush(modalBg);

        if (_navUpdateDot is not null) _navUpdateDot.Fill = theme.AccentBrush;
        if (_gearUpdateDot is not null) _gearUpdateDot.Fill = theme.AccentBrush;

        _updateModalCard.Background = modalBgBrush;
        _updateModalCard.BorderBrush = theme.AccentBorderBrush;
        _updateModalTitle.Foreground = theme.TextPrimaryBrush;
        _updateVerPill.Background = theme.AccentGlowBrush;
        _updateVerPill.BorderBrush = theme.AccentBorderBrush;
        _updateModalVer.Foreground = theme.AccentBrush;
        _updateNotesFrame.Background = theme.PillBrush;
        _updateNotesFrame.BorderBrush = theme.GlassBorderBrush;
        _updateModalNotes.Foreground = theme.TextPrimaryBrush;
        _updateModalStatus.Foreground = theme.AccentBrush;
        _updateNowBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush);
        _updateNowTxt.Foreground = theme.WhiteBrush;
        _updateLaterBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        _updateLaterTxt.Foreground = theme.TextSecondaryBrush;

        _uninstallModalCard.Background = modalBgBrush;
        _uninstallModalCard.BorderBrush = new SolidColorBrush(Color.FromArgb(160, 239, 68, 68));
        VectorIcons.SetStroke(_uninstallModalIcon, new SolidColorBrush(Color.FromArgb(255, 248, 113, 113)));
        _uninstallModalTitle.Foreground = theme.TextPrimaryBrush;
        _uninstallModalBody.Foreground = theme.TextSecondaryBrush;
        _uninstallKeepBtn.SetAppearance(theme.AccentGlowBrush, theme.AccentBorderBrush);
        _uninstallKeepTxt.Foreground = theme.AccentBrush;
        _uninstallFullBtn.SetAppearance(new SolidColorBrush(Color.FromArgb(215, 220, 38, 38)), new SolidColorBrush(Color.FromArgb(255, 248, 113, 113)));
        _uninstallFullTxt.Foreground = theme.WhiteBrush;
        _uninstallCancelBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        _uninstallCancelTxt.Foreground = theme.TextSecondaryBrush;

        if (_customizeView is not null) ApplyCustomizeTheme(theme);

        foreach (var entry in _workspaceEntries)
        {
            bool pinned = IsDesktopWidgetActive?.Invoke(entry.Id) ?? false;
            entry.PinBtn.SetAppearance(
                pinned ? theme.AccentGlowBrush : theme.PillBrush,
                pinned ? theme.AccentBorderBrush : theme.GlassBorderBrush);
            VectorIcons.SetStroke(entry.PinIcon, pinned ? theme.AccentBrush : theme.TextSecondaryBrush);
            ToolTipService.SetToolTip(entry.PinBtn, pinned ? Loc.Shared.TipRemoveDesktop : Loc.Shared.TipPinDesktop);
            if (pinned && entry.PinBtn.Opacity < 0.65)
                entry.PinBtn.Opacity = 0.65;
            else if (!pinned && entry.PinBtn.Opacity <= 0.66)
                entry.PinBtn.Opacity = 0;
        }

        foreach (IThemedWidget widget in _widgets)
            widget.ApplyTheme(theme);
    }

    private static void StyleToggle(GlassPillButton btn, TextBlock lbl, bool active, GlassTheme theme)
    {
        btn.SetAppearance(active ? theme.AccentGlowBrush : theme.PillBrush, active ? theme.AccentBorderBrush : theme.GlassBorderBrush);
        lbl.Foreground = active ? theme.AccentBrush : theme.TextSecondaryBrush;
    }

    private static void StyleThemeList(List<(GlassThemeId Id, GlassPillButton Button, TextBlock Label)> list, GlassTheme theme)
    {
        foreach (var (id, button, label) in list)
        {
            bool active = id == theme.Id;
            button.SetAppearance(active ? theme.AccentBrush : theme.PillBrush, active ? theme.AccentBorderBrush : theme.GlassBorderBrush);
            label.Foreground = active ? theme.WhiteBrush : theme.TextSecondaryBrush;
        }
    }

    private void AddNavTab(StackPanel host, DashboardTab tab, string title)
    {
        var label = CreateCenteredPillLabel(title, useZenDots: true, fontSize: 9.5);
        UIElement content = label;
        if (tab == DashboardTab.Studio)
        {
            _navUpdateDot = new Ellipse
            {
                Width = 7,
                Height = 7,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 5,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { label, _navUpdateDot }
            };
        }
        var btn = new GlassPillButton(content, title, cornerRadius: 14, padding: new Thickness(10, 0, 10, 0), height: 28, hoverScale: 1.04f, liftY: -1f);
        btn.Clicked += () => SwitchTab(tab);
        _navButtons.Add((tab, btn, label));
        host.Children.Add(btn);
    }

    private void AddThemePill(StackPanel host, GlassThemeId id, string title)
    {
        var label = CreateCenteredPillLabel(title, useZenDots: true, fontSize: 9);
        var btn = new GlassPillButton(label, $"Switch to {title} Glass Theme", cornerRadius: 15, padding: new Thickness(10, 0, 10, 0), height: 28, hoverScale: 1.04f, liftY: -1f);
        btn.Clicked += () => { ThemeManager.Shared.SetTheme(id); AppSettings.Save(); };
        _themeButtons.Add((id, btn, label));
        host.Children.Add(btn);
    }

    private static TextBlock CreateCenteredPillLabel(string text, bool useZenDots, double fontSize) => new()
    {
        Text = text,
        FontFamily = useZenDots ? AppFonts.Ui : AppFonts.Changa,
        FontSize = fontSize,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        TextAlignment = TextAlignment.Center,
        Margin = new Thickness(0, 1, 0, 0)
    };

    private static GlassPillButton CreateCornerButton(FrameworkElement icon, string tooltip) => new(
        content: icon,
        tooltip: tooltip,
        cornerRadius: 15,
        width: 30,
        height: 30,
        hoverScale: 1.10f,
        liftY: -1f);

    private static void StyleCornerButton(GlassPillButton btn, FrameworkElement icon, GlassTheme theme, bool highlighted)
    {
        btn.SetAppearance(
            background: highlighted ? theme.AccentGlowBrush : new SolidColorBrush(Colors.Transparent),
            borderBrush: highlighted ? theme.AccentBorderBrush : new SolidColorBrush(Colors.Transparent));
        VectorIcons.SetStroke(icon, highlighted ? theme.AccentBrush : theme.TextSecondaryBrush);
    }
}
