using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;
using WinUI.Widgets;
using WinUI.Windows;

namespace WinUI;

public partial class App : Application
{
    private Mutex? _instance;
    private DashboardWindow? _dashboard;
    private SwitcherWindow? _switcher;
    private MediaSwitcherWindow? _mediaSwitcher;
    private OsdToastWindow? _osd;
    private FloatingDockWindow? _floatingDock;
    private DesktopWidgetManager? _widgetManager;
    private SmartFolderManager? _folders;
    private TaskbarService? _taskbar;
    private StandByWindow? _standBy;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _idleTimer;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _updateTimer;
    private HotkeyManager? _hotkeys;
    private readonly MediaSessionService _mediaService = new();
    private readonly WeatherService _weatherService = new();
    private Win32TrayHost? _tray;
    private GlassThemeId _lastBaseThemeId;
    private bool _exiting;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            try
            {
                string dir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AuraGlass");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(dir, "last-error.log"),
                    $"{DateTime.Now:O}\n{e.Exception}\n");
            }
            catch { }
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _instance = new Mutex(true, @"Local\WinUI.GlassWorkspace", out bool firstInstance);
        if (!firstInstance)
        {
            string[] fwdArgs = Environment.GetCommandLineArgs();
            int cmd = Array.Exists(fwdArgs, a => a == "--new-folder") ? 2
                : Array.Exists(fwdArgs, a => a == "--customize") ? 1
                : Array.Exists(fwdArgs, a => a is "--show" or "--switcher") ? 3
                : 4;
            NativeMethods.SendIpcCommandToRunningInstance(cmd);
            _instance.Dispose();
            Exit();
            return;
        }

        // Load saved language, theme, opacity, sound & custom accent before creating windows
        AppSettingsData saved = AppSettings.Load();
        SoundService.Enabled = saved.UiSoundsEnabled;
        if (Enum.TryParse<AppLanguage>(saved.Language, out var savedLang))
            Loc.Shared.SetLanguage(savedLang, notify: false);
        GlassThemeId savedTheme = Enum.TryParse<GlassThemeId>(saved.Theme, out var parsedTheme)
            ? parsedTheme
            : GlassThemeId.ObsidianRed;
        ThemeManager.Shared.ApplyLoaded(savedTheme, saved.GlassOpacity, saved.CustomAccentHex);
        _lastBaseThemeId = savedTheme;

        _switcher = new SwitcherWindow();
        _mediaSwitcher = new MediaSwitcherWindow();
        _osd = new OsdToastWindow();
        _dashboard = new DashboardWindow();
        _floatingDock = new FloatingDockWindow();
        _widgetManager = new DesktopWidgetManager();
        _folders = new SmartFolderManager();
        _taskbar = new TaskbarService(_dashboard.DispatcherQueue);
        _standBy = new StandByWindow();

        DesktopPresetService.CaptureOriginalWallpaperIfEmpty();
        TaskbarStyleMode initTb = Enum.TryParse<TaskbarStyleMode>(saved.TaskbarStyle, out var tbStyle)
            ? tbStyle
            : TaskbarStyleMode.Default;
        _taskbar.ApplyMode(initTb);

        ThemeManager.Shared.ThemeChanged += t =>
        {
            if (t.Id == _lastBaseThemeId)
                return;
            _lastBaseThemeId = t.Id;
            if (AppSettings.Current.AutoWallpaperWithTheme)
            {
                _ = Task.Run(() => DesktopPresetService.ApplyThemeDefaultWallpaper(t.Id))
                    .ContinueWith(_ => _dashboard?.RefreshCustomizeLists());
            }
        };

        _hotkeys = new HotkeyManager(
            onSwitcherTriggered: backward => _switcher.DispatcherQueue.TryEnqueue(
                () => _switcher.Open(holdModifier: true, _hotkeys?.Mode ?? SwitcherShortcutMode.CtrlTab, backward)),
            onHubToggle: () => _dashboard.DispatcherQueue.TryEnqueue(() => _dashboard.ToggleVisibility()));

        _hotkeys.SetEnabled(saved.ShortcutEnabled);
        _hotkeys.CustomKeybindPressed += HandleCustomKeybind;
        _hotkeys.MouseKeybindRecorded += (vk, ctrl, shift, alt) =>
            _dashboard?.DispatcherQueue.TryEnqueue(() => _dashboard.CompleteExternalKeybindRecord(vk, ctrl, shift, alt));
        _dashboard.SetHotkeyState(saved.ShortcutEnabled);

        _dashboard.IsDesktopWidgetActive = id => _widgetManager?.IsOnDesktop(id) ?? false;
        _dashboard.DesktopWidgetToggled += (id, enabled) => _widgetManager?.SetWidgetEnabled(id, enabled);
        _dashboard.SetupDesktopRequested += () => _widgetManager?.SetupDesktopAll();
        _dashboard.CleanDesktopRequested += ActivateCleanDesktopView;
        _dashboard.ClearDesktopRequested += () => _widgetManager?.ClearAllDesktopWidgets();
        _dashboard.ClockStyleChanged += style => _widgetManager?.BroadcastClockStyle(style);
        _widgetManager.DesktopWidgetsChanged += () => { _dashboard?.RefreshDesktopWidgetStates(); _dashboard?.RefreshCustomizeLists(); };
        _widgetManager.LockStateChanged += () => _dashboard?.RefreshCustomizeLists();

        _dashboard.CustomPresetRequested += preset =>
        {
            if (_widgetManager is null || _floatingDock is null || _taskbar is null) return;
            DesktopPresetService.ApplyCustomPreset(preset, _widgetManager, _floatingDock, _taskbar, en => _dashboard.SyncDockState(en));
            _dashboard.RefreshCustomizeLists();
            _dashboard.RefreshDesktopWidgetStates();
            _osd?.ShowToast(preset.Name, VectorIcons.LayoutGrid(15), true);
        };
        _dashboard.TaskbarStyleChanged += mode =>
        {
            _taskbar?.ApplyMode(mode);
            _floatingDock?.RebuildDock();
            _dashboard.RefreshCustomizeLists();
        };
        _dashboard.DockConfigChanged += () => _floatingDock?.RebuildDock();
        _dashboard.SmartFolderPinToggled += (id, pin) => _folders?.SetFolderPinned(id, pin);
        _dashboard.SmartFolderUpdated += id => _folders?.RefreshFolder(id);
        _dashboard.SmartFolderDeleted += id => _folders?.DeleteFolder(id);
        _dashboard.StandByRequested += () => { _dashboard?.HideToTray(); _standBy?.ShowStandBy(); };
        _dashboard.LockScreenSyncRequested += () => _ = SyncLockScreenAsync(showToast: true);

        _dashboard.OpenSwitcherRequested += () => _switcher.Open(holdModifier: false, _hotkeys.Mode);
        _dashboard.OpenMediaSwitcherRequested += () => _mediaSwitcher?.OpenOrStep();
        _dashboard.KeybindRecordingChanged += rec => { if (_hotkeys is not null) _hotkeys.IsRecordingKeybind = rec; };
        _dashboard.HotkeyEnabledToggled += enabled => SetSwitcherHotkeyEnabled(enabled);
        _dashboard.FloatingDockChanged += enabled => _floatingDock.SetEnabled(enabled);
        _dashboard.RestartForUpdateRequested += () =>
        {
            if (UpdateService.ApplyStagedAndRestart())
                ShutDown();
        };
        _dashboard.UninstallRequested += UninstallNow;
        _dashboard.ResetDefaultsRequested += ResetToDefaults;
        _dashboard.ExitRequested += ShutDown;

        _mediaSwitcher.SwitchedPlayer += app => _osd?.ShowToast(app, VectorIcons.MusicNote(15), true);

        _floatingDock.OpenSwitcherRequested += () => _switcher.Open(holdModifier: false, _hotkeys.Mode);
        _floatingDock.OpenMediaSwitcherRequested += () => _mediaSwitcher?.OpenOrStep();
        _floatingDock.ToggleHubRequested += () => _dashboard.ToggleVisibility();
        _floatingDock.OpenCustomizeRequested += () => _dashboard.DispatcherQueue.TryEnqueue(() =>
        {
            _dashboard.ShowAndFocus();
            _dashboard.SwitchTab(DashboardTab.Customize);
        });
        _floatingDock.DockAppsModified += () => _dashboard?.RefreshCustomizeLists();
        _floatingDock.DockGeometryChanged += () => _dashboard.DispatcherQueue.TryEnqueue(() =>
        {
            _widgetManager?.RelocateAllIfColliding();
            _folders?.RelocateAllIfColliding();
        });
        _dashboard.FoldersAlignRequested += edge => _folders?.AlignAllFolders(edge);
        _dashboard.PlaceWidgetOnGridRequested += (wid, x, y) => { _widgetManager?.MoveWidgetToPixel(wid, x, y); _dashboard?.RefreshCustomizeLists(); };
        _dashboard.PlaceFolderOnGridRequested += (fid, x, y) => { _folders?.MoveFolderToPixel(fid, x, y); _dashboard?.RefreshCustomizeLists(); };
        _folders.NoSpaceForFolderRequested += () => _osd?.ShowToast(
            Loc.Shared.IsArabic ? "لا توجد مساحة فارغة على سطح المكتب" : "No free desktop space left for more folders",
            VectorIcons.LayoutGrid(15), false);

        if (saved.FloatingDockEnabled)
            _floatingDock.SetEnabled(true);

        _widgetManager.RestoreFromSettings();
        _folders.RestoreFromSettings();
        _folders.FoldersChanged += () => _dashboard?.RefreshCustomizeLists();
        _dashboard.RefreshDesktopWidgetStates();

        _idleTimer = _dashboard.DispatcherQueue.CreateTimer();
        _idleTimer.Interval = TimeSpan.FromSeconds(10);
        _idleTimer.Tick += (_, _) => CheckIdleStandBy();
        _idleTimer.Start();

        Microsoft.Win32.SystemEvents.SessionSwitch += OnSystemSessionSwitch;

        BuildTrayIcon();
        Loc.Shared.LanguageChanged += _ =>
        {
            UpdateTrayLabels();
            DesktopContextMenuService.SyncRegistration();
        };
        DesktopContextMenuService.SyncRegistration();

        NativeMethods.RegisterIpcHandler(cmd => _dashboard?.DispatcherQueue.TryEnqueue(() =>
        {
            if (cmd == 1)
            {
                _dashboard?.ShowAndFocus();
                _dashboard?.SwitchTab(DashboardTab.Customize);
            }
            else if (cmd == 2)
            {
                _folders?.CreateQuickFolderAndRename();
            }
            else if (cmd == 3)
            {
                _switcher?.Open(holdModifier: false, _hotkeys?.Mode ?? SwitcherShortcutMode.CtrlTab);
            }
            else
            {
                _dashboard?.ShowAndFocus();
            }
        }));

        string[] cmdArgs = Environment.GetCommandLineArgs();
        bool startInTray = Array.Exists(cmdArgs, a => a == "--tray");
        if (PackageEnvironment.IsPackaged)
        {
            try
            {
                var actArgs = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs();
                if (actArgs.Kind == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.StartupTask)
                    startInTray = true;
            }
            catch { }
            _ = StartupService.RefreshPackagedStateAsync();
        }
        bool openSwitcherNow = Array.Exists(cmdArgs, a => a is "--show" or "--switcher");

        if (openSwitcherNow)
        {
            _switcher.DispatcherQueue.TryEnqueue(() => _switcher.Open(holdModifier: false, _hotkeys.Mode));
        }
        else if (Array.Exists(cmdArgs, a => a == "--new-folder"))
        {
            _dashboard.DispatcherQueue.TryEnqueue(() => _folders?.CreateQuickFolderAndRename());
        }
        else if (Array.Exists(cmdArgs, a => a == "--media-switcher"))
        {
            _dashboard.DispatcherQueue.TryEnqueue(() => _mediaSwitcher?.OpenOrStep());
        }
        else if (Array.Exists(cmdArgs, a => a == "--setup-desktop"))
        {
            _dashboard.DispatcherQueue.TryEnqueue(() => _widgetManager?.SetupDesktopAll());
        }
        else if (Array.Exists(cmdArgs, a => a == "--uninstall"))
        {
            _dashboard.DispatcherQueue.TryEnqueue(() =>
            {
                _dashboard.ShowAndFocus();
                _dashboard.SwitchTab(DashboardTab.Studio);
                _dashboard.ShowUninstallModal();
            });
        }
        else if (Array.Exists(cmdArgs, a => a == "--standby"))
        {
            _dashboard.DispatcherQueue.TryEnqueue(() => _standBy?.ShowStandBy());
        }
        else if (!startInTray)
        {
            _dashboard.DispatcherQueue.TryEnqueue(() =>
            {
                _dashboard.ShowAndFocus();
                if (Array.Exists(cmdArgs, a => a == "--customize"))
                    _dashboard.SwitchTab(DashboardTab.Customize);
                else if (Array.Exists(cmdArgs, a => a == "--shortcuts"))
                    _dashboard.SwitchTab(DashboardTab.Shortcuts);
                else if (Array.Exists(cmdArgs, a => a == "--studio"))
                    _dashboard.SwitchTab(DashboardTab.Studio);
            });
        }

        if (!_hotkeys.IsSwitcherActive && saved.ShortcutEnabled)
        {
            _tray?.ShowBalloonTip(
                4000,
                "Nasseq — نسّق",
                "Ctrl + Tab hotkey could not be registered automatically. Use the tray icon to open the switcher.");
        }

        if (saved.AutoCheckUpdates && !PackageEnvironment.IsPackaged)
        {
            _ = CheckUpdatesOnStartupAsync();
            _updateTimer = _dashboard.DispatcherQueue.CreateTimer();
            _updateTimer.Interval = TimeSpan.FromHours(4);
            _updateTimer.Tick += (_, _) =>
            {
                if (AppSettings.Current.AutoCheckUpdates)
                    _ = CheckUpdatesOnStartupAsync(immediate: true);
            };
            _updateTimer.Start();
        }
    }

    private async Task CheckUpdatesOnStartupAsync(bool immediate = false)
    {
        if (!immediate)
            await Task.Delay(800);
        if (_dashboard is null || _exiting) return;
        UpdateCheckResult res = await _dashboard.TriggerUpdateCheckAsync(showUpToDateMsg: false);
        if (res.HasUpdate && !_exiting)
        {
            _tray?.ShowBalloonTip(
                6000,
                Loc.Shared.UpdateAvailableTitle,
                $"v{res.CurrentVersion} -> v{res.LatestVersion}");
            _osd?.ShowToast(
                $"{Loc.Shared.UpdateAvailableTitle} (v{res.LatestVersion})",
                VectorIcons.Download(15),
                highlightAccent: true);
        }
    }

    private void HandleCustomKeybind(KeybindAction action)
    {
        _dashboard?.DispatcherQueue.TryEnqueue(async () =>
        {
            switch (action)
            {
                case KeybindAction.MicMute:
                {
                    bool muted = SystemControlsService.ToggleMicMute();
                    SoundService.PlayDroplet();
                    _osd?.ShowToast(
                        muted ? Loc.Shared.OsdMicMuted : Loc.Shared.OsdMicLive,
                        muted ? VectorIcons.MicOff(16) : VectorIcons.Mic(16),
                        !muted);
                    break;
                }
                case KeybindAction.SpeakerMute:
                {
                    bool muted = SystemControlsService.ToggleMute();
                    SoundService.PlayDroplet();
                    _osd?.ShowToast(
                        muted ? Loc.Shared.OsdVolMuted : Loc.Shared.OsdVolLive,
                        muted ? VectorIcons.VolumeMute(16) : VectorIcons.Volume(16),
                        !muted);
                    break;
                }
                case KeybindAction.MediaPlayPause:
                    await _mediaService.TogglePlayPauseAsync();
                    _osd?.ShowToast(Loc.Shared.MediaTitle, VectorIcons.Play(15), true);
                    break;
                case KeybindAction.MediaNext:
                    await _mediaService.NextAsync();
                    _osd?.ShowToast(Loc.Shared.GetKeybindTitle(KeybindAction.MediaNext), VectorIcons.NextTrack(15), true);
                    break;
                case KeybindAction.MediaPrev:
                    await _mediaService.PreviousAsync();
                    _osd?.ShowToast(Loc.Shared.GetKeybindTitle(KeybindAction.MediaPrev), VectorIcons.PrevTrack(15), true);
                    break;
                case KeybindAction.VideoSeekForward:
                    await _mediaService.SeekAsync(10);
                    _osd?.ShowToast("+10s · YouTube / Media", VectorIcons.NextTrack(15), true);
                    break;
                case KeybindAction.VideoSeekBackward:
                    await _mediaService.SeekAsync(-10);
                    _osd?.ShowToast("-10s · YouTube / Media", VectorIcons.PrevTrack(15), true);
                    break;
                case KeybindAction.VideoFullscreen:
                    await _mediaService.ToggleVideoFullscreenAsync();
                    _osd?.ShowToast(Loc.Shared.GetKeybindTitle(KeybindAction.VideoFullscreen), VectorIcons.LayoutGrid(15), true);
                    break;
                case KeybindAction.VolumeUp:
                {
                    int vol = SystemControlsService.StepMasterVolume(6);
                    _osd?.ShowToast($"{vol}%", VectorIcons.Volume(16), true);
                    break;
                }
                case KeybindAction.VolumeDown:
                {
                    int vol = SystemControlsService.StepMasterVolume(-6);
                    _osd?.ShowToast($"{vol}%", VectorIcons.Volume(16), false);
                    break;
                }
                case KeybindAction.MediaSwitcher:
                    _mediaSwitcher?.OpenOrStep(holdModifier: true);
                    break;
                case KeybindAction.ToggleAllWidgets:
                {
                    if (_widgetManager is not null)
                    {
                        bool shown = _widgetManager.ToggleAllWidgetsQuick();
                        SoundService.PlayDroplet();
                        _osd?.ShowToast(
                            shown ? Loc.Shared.OsdWidgetsShown : Loc.Shared.OsdWidgetsHidden,
                            VectorIcons.LayoutGrid(15),
                            shown);
                    }
                    break;
                }
                case KeybindAction.CleanDesktop:
                    ActivateCleanDesktopView();
                    break;
                case KeybindAction.StandByMode:
                    _dashboard?.HideToTray();
                    _standBy?.ShowStandBy();
                    break;
                default:
                {
                    if (TryMapWidgetKeybind(action, out WidgetId wid) && _widgetManager is not null)
                    {
                        bool on = _widgetManager.ToggleSingleWidget(wid);
                        SoundService.PlayDroplet();
                        _osd?.ShowToast(WidgetFactory.GetLocalizedName(wid), VectorIcons.Pin(14), on);
                    }
                    break;
                }
            }
        });
    }

    private static bool TryMapWidgetKeybind(KeybindAction action, out WidgetId id)
    {
        id = action switch
        {
            KeybindAction.ToggleClock => WidgetId.Clock,
            KeybindAction.ToggleCpu => WidgetId.Cpu,
            KeybindAction.ToggleRam => WidgetId.Ram,
            KeybindAction.ToggleBattery => WidgetId.Battery,
            KeybindAction.ToggleStorage => WidgetId.Storage,
            KeybindAction.ToggleMedia => WidgetId.Media,
            KeybindAction.ToggleWeather => WidgetId.Weather,
            KeybindAction.ToggleNetwork => WidgetId.Network,
            KeybindAction.ToggleQuickControl => WidgetId.QuickControl,
            KeybindAction.ToggleFocusTimer => WidgetId.FocusTimer,
            KeybindAction.ToggleClipboard => WidgetId.Clipboard,
            KeybindAction.ToggleMiniPill => WidgetId.MiniPill,
            _ => (WidgetId)(-1)
        };
        return (int)id >= 0;
    }

    private void BuildTrayIcon()
    {
        string icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Branding", "nasseq.ico");
        _tray = new Win32TrayHost(
            icoPath,
            "Nasseq — نسّق",
            () => _dashboard?.DispatcherQueue.TryEnqueue(() => _dashboard?.ToggleVisibility()),
            BuildTrayMenuEntries);
    }

    private IReadOnlyList<TrayMenuEntry> BuildTrayMenuEntries() =>
    [
        new(Loc.Shared.TrayOpenHub, () => _dashboard?.ShowAndFocus()),
        new(Loc.Shared.TrayOpenSwitcher, () => _switcher?.Open(holdModifier: false, _hotkeys?.Mode ?? SwitcherShortcutMode.CtrlTab)),
        new(Loc.Shared.TrayOpenMediaSwitcher, () => _mediaSwitcher?.OpenOrStep()),
        new(Loc.Shared.TraySetupDesktop, ActivateCleanDesktopView),
        new(Loc.Shared.TrayStandBy, () => { _dashboard?.HideToTray(); _standBy?.ShowStandBy(); }),
        new(Loc.Shared.TrayToggleDock, () =>
        {
            bool next = !AppSettings.Current.FloatingDockEnabled;
            AppSettings.Current.FloatingDockEnabled = next;
            _floatingDock?.SetEnabled(next);
            _dashboard?.SyncDockState(next);
            AppSettings.Save();
        }, IsChecked: AppSettings.Current.FloatingDockEnabled),
        new(Loc.Shared.TrayCheckUpdates, () => { _dashboard?.ShowAndFocus(); _dashboard?.SwitchTab(DashboardTab.Studio); _ = _dashboard?.TriggerUpdateCheckAsync(true); }),
        new(Loc.Shared.SettingsTitle, () => _dashboard?.OpenSettings()),
        TrayMenuEntry.Separator,
        TrayMenuEntry.SubMenu(Loc.Shared.TrayTheme,
        [
            new("Obsidian Red", () => ChangeTheme(GlassThemeId.ObsidianRed), IsChecked: ThemeManager.Shared.Current.Id == GlassThemeId.ObsidianRed),
            new("Arctic Cyan", () => ChangeTheme(GlassThemeId.ArcticCyan), IsChecked: ThemeManager.Shared.Current.Id == GlassThemeId.ArcticCyan),
            new("Frosted Alabaster", () => ChangeTheme(GlassThemeId.FrostedAlabaster), IsChecked: ThemeManager.Shared.Current.Id == GlassThemeId.FrostedAlabaster)
        ]),
        TrayMenuEntry.SubMenu(Loc.Shared.TrayLanguage,
        [
            new("English", () => ChangeLanguage(AppLanguage.English), IsChecked: Loc.Shared.Current == AppLanguage.English),
            new("العربية", () => ChangeLanguage(AppLanguage.Arabic), IsChecked: Loc.Shared.Current == AppLanguage.Arabic)
        ]),
        new(
            _hotkeys?.IsEnabled ?? AppSettings.Current.ShortcutEnabled
                ? Loc.Shared.TrayPauseHotkey
                : Loc.Shared.TrayResumeHotkey,
            () =>
            {
                if (_hotkeys is not null)
                    SetSwitcherHotkeyEnabled(!_hotkeys.IsEnabled);
            }),
        TrayMenuEntry.Separator,
        new(Loc.Shared.TrayExit, ShutDown)
    ];

    private void UpdateTrayLabels()
    {
        // Win32TrayHost builds localized menu items dynamically on each right-click.
    }

    private static void ChangeTheme(GlassThemeId id)
    {
        ThemeManager.Shared.SetTheme(id);
        AppSettings.Save();
    }

    private static void ChangeLanguage(AppLanguage lang)
    {
        Loc.Shared.SetLanguage(lang);
        AppSettings.Save();
    }

    private void SetSwitcherHotkeyEnabled(bool enabled)
    {
        if (_hotkeys is null)
            return;

        _hotkeys.SetEnabled(enabled);
        _dashboard?.SetHotkeyState(enabled);
        AppSettings.Current.ShortcutEnabled = enabled;
        AppSettings.Save();
    }

    private void ActivateCleanDesktopView()
    {
        _widgetManager?.SetupDesktopAll();
        _dashboard?.HideToTray();
        NativeMethods.MinimizeOtherAppWindows();
    }

    private async Task SyncLockScreenAsync(bool showToast)
    {
        WeatherSnapshot? w = null;
        try { w = await _weatherService.GetAsync(); } catch { }
        bool ok = await LockScreenSyncService.SyncNowAsync(w);
        if (showToast && ok)
            _osd?.ShowToast(Loc.Shared.LockSyncedToast, VectorIcons.Pin(14), true);
    }

    private void OnSystemSessionSwitch(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock && AppSettings.Current.AutoSyncLockScreen)
            _ = SyncLockScreenAsync(showToast: false);
    }

    private void CheckIdleStandBy()
    {
        int mins = AppSettings.Current.StandByIdleMinutes;
        if (mins <= 0 || _standBy is null || _standBy.AppWindow.IsVisible)
            return;

        var info = new NativeMethods.LastInputInfo { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.LastInputInfo>() };
        if (NativeMethods.GetLastInputInfo(ref info))
        {
            uint idleMs = unchecked((uint)Environment.TickCount - info.dwTime);
            if (idleMs >= (uint)(mins * 60_000))
                _standBy.ShowStandBy();
        }
    }

    private void ResetToDefaults()
    {
        try
        {
            _folders?.CloseAll();
            _widgetManager?.CloseAll();
            _floatingDock?.SetEnabled(false);
            _taskbar?.ApplyMode(TaskbarStyleMode.Default);

            AppSettings.ResetToDefaults();
            ThemeManager.Shared.ApplyLoaded(GlassThemeId.ObsidianRed, AppSettings.Current.GlassOpacity, null);
            Loc.Shared.SetLanguage(AppLanguage.English, notify: true);
            SoundService.Enabled = AppSettings.Current.UiSoundsEnabled;

            _floatingDock?.RebuildDock();
            _widgetManager?.RestoreFromSettings();
            _folders?.RestoreFromSettings();
            _dashboard?.RefreshDesktopWidgetStates();
            _dashboard?.RefreshCustomizeLists();
            _dashboard?.SyncDockState(false);
            _osd?.ShowToast(Loc.Shared.IsArabic ? "تمت استعادة الإعدادات الافتراضية" : "Reset to defaults", VectorIcons.Refresh(14), true);
        }
        catch { }
    }

    private void UninstallNow(bool removeAllData)
    {
        try { _taskbar?.ApplyMode(TaskbarStyleMode.Default); } catch { }
        UninstallService.PrepareAndSpawnCleanup(removeAllData);
        ShutDown();
        Environment.Exit(0);
    }

    private void ShutDown()
    {
        if (_exiting)
            return;

        _exiting = true;
        Microsoft.Win32.SystemEvents.SessionSwitch -= OnSystemSessionSwitch;
        _idleTimer?.Stop();
        _updateTimer?.Stop();
        _hotkeys?.Dispose();
        _tray?.Dispose();
        _taskbar?.Dispose();
        _floatingDock?.DisposeWindow();
        _folders?.CloseAll();
        _standBy?.Dismiss();
        _widgetManager?.CloseAll();
        try { _switcher?.AppWindow?.Hide(); _switcher?.Close(); } catch { }
        try { _mediaSwitcher?.AppWindow?.Hide(); _mediaSwitcher?.Close(); } catch { }
        try { _osd?.AppWindow?.Hide(); _osd?.Close(); } catch { }
        try { _dashboard?.AppWindow?.Hide(); _dashboard?.Close(); } catch { }
        _instance?.ReleaseMutex();
        _instance?.Dispose();
        Exit();
    }
}
