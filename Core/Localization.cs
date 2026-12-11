using System;

namespace WinUI.Core;

internal enum AppLanguage
{
    English,
    Arabic
}

internal sealed class Loc
{
    public static Loc Shared { get; } = new();

    public AppLanguage Current { get; private set; } = AppLanguage.English;
    public bool IsArabic => Current == AppLanguage.Arabic;

    public event Action<AppLanguage>? LanguageChanged;

    public void SetLanguage(AppLanguage language, bool notify = true)
    {
        if (Current == language)
            return;

        Current = language;
        if (notify)
            LanguageChanged?.Invoke(language);
    }

    // Navigation & Brand
    public string BrandName => IsArabic ? "نسّق" : "NASSEQ";
    public string AppWindowTitle => IsArabic ? "نسّق — مساحة العمل الزجاجية" : "Nasseq — Liquid Workspace";
    public string AppSubtitle => IsArabic ? "مساحة عمل زجاجية" : "Liquid Hub";
    public string TabWorkspace => IsArabic ? "الواجهة" : "Workspace";
    public string TabCustomize => IsArabic ? "تخصيص السطح" : "Customize";
    public string TabShortcuts => IsArabic ? "الاختصارات" : "Keybinds";
    public string TabStudio => IsArabic ? "الإعدادات" : "Settings";

    // Clock & Telemetry
    public string MorningClock => IsArabic ? "صباح الخير · الساعة الحية" : "GOOD MORNING · LIVE CLOCK";
    public string AfternoonClock => IsArabic ? "مساء الخير · الساعة الحية" : "GOOD AFTERNOON · LIVE CLOCK";
    public string EveningClock => IsArabic ? "مساء النور · الساعة الحية" : "GOOD EVENING · LIVE CLOCK";
    public string CpuTitle => IsArabic ? "المعالج CPU" : "CPU LOAD";
    public string CpuIdle => IsArabic ? "سلس · خامل" : "Smooth · Idle";
    public string CpuActive => IsArabic ? "حمل متوسط" : "Active Load";
    public string CpuHigh => IsArabic ? "استخدام مرتفع" : "High Utilization";
    public string RamTitle => IsArabic ? "الذاكرة RAM" : "RAM";
    public string Charging => IsArabic ? "يشحن الآن" : "Charging";
    public string Discharging => IsArabic ? "على البطارية" : "Discharging";
    public string DesktopPower => IsArabic ? "طاقة مكتبية" : "Desktop Power";
    public string StorageTitle => IsArabic ? "التخزين" : "STORAGE";

    // Widgets
    public string MediaTitle => IsArabic ? "الوسائط الحالية" : "NOW PLAYING";
    public string MediaIdleTitle => IsArabic ? "لا يوجد تشغيل حالياً" : "Nothing Playing";
    public string MediaIdleArtist => IsArabic ? "شغّل Spotify أو YouTube" : "Play Spotify, Chrome or VLC";

    public string WeatherTitle => IsArabic ? "الطقس" : "WEATHER";
    public string WeatherLoading => IsArabic ? "جاري التحديث..." : "Updating...";
    public string WeatherOffline => IsArabic ? "غير متصل" : "Offline";

    public string NetworkTitle => IsArabic ? "الشبكة" : "NETWORK";
    public string DownloadLabel => IsArabic ? "تنزيل" : "DOWN";
    public string UploadLabel => IsArabic ? "رفع" : "UP";

    public string QuickControlTitle => IsArabic ? "التحكم السريع" : "QUICK CONTROL";
    public string VolumeLabel => IsArabic ? "الصوت" : "VOLUME";
    public string WifiBtn => IsArabic ? "واي فاي" : "Wi-Fi";
    public string BluetoothBtn => IsArabic ? "بلوتوث" : "Bluetooth";
    public string DisplayBtn => IsArabic ? "الشاشة" : "Display";
    public string FocusBtn => IsArabic ? "عدم الإزعاج" : "Focus";

    public string FocusTimerTitle => IsArabic ? "مؤقت التركيز" : "FOCUS TIMER";
    public string FocusStart => IsArabic ? "ابدأ" : "Start";
    public string FocusPause => IsArabic ? "إيقاف" : "Pause";
    public string FocusReset => IsArabic ? "إعادة" : "Reset";
    public string FocusDone => IsArabic ? "أحسنت! انتهى الوقت" : "Session Complete!";

    public string ClipboardTitle => IsArabic ? "الحافظة السريعة" : "CLIPBOARD";
    public string ClipboardEmpty => IsArabic ? "انسخ أي نص ليظهر هنا" : "Copy any text to save here";
    public string ClipboardCopied => IsArabic ? "تم النسخ!" : "Copied!";

    public string MiniPillName => IsArabic ? "شريط الساعة والموسيقى" : "Mini Clock & Media";

    // Shortcuts & Custom Keybinds Tab
    public string ShortcutsHeroTitle => IsArabic ? "الاختصارات والتحكم المخصص" : "KEYBINDS & SHORTCUTS";
    public string ShortcutsHeroSub => IsArabic
        ? "اضغط على أي اختصار لتعيين زر خاص (كتم المايك، تبديل اليوتيوب و Spotify، وإظهار الويدجتات فوراً)"
        : "Click any keybind to assign your own hotkey (Discord-style Mic Mute, Media Switcher, and instant Widgets)";
    public string TryNowBtn => IsArabic ? "جرّب المبدّل" : "Try Switcher";
    public string KeybindSystemGroup => IsArabic ? "اختصارات الصوت والمايك والميديا (تعمل داخل الألعاب وديسكورد و Meet)" : "AUDIO, MIC, MEDIA & SYSTEM HOTKEYS (WORKS IN GAMES, DISCORD & MEET)";
    public string KeybindWidgetsGroup => IsArabic ? "اختصارات إظهار/إخفاء الويدجتات على سطح المكتب مباشرة" : "QUICK DESKTOP WIDGET TOGGLE HOTKEYS";
    public string KeybindRecordPrompt => IsArabic ? "اضغط مفتاحاً أو زر ماوس... (Esc للمسح)" : "Press key or mouse button... (Esc clears)";
    public string KeybindNotSet => IsArabic ? "غير معيّن" : "Not Set";

    public string GetKeybindTitle(KeybindAction action) => action switch
    {
        KeybindAction.MicMute => IsArabic ? "كتم / فتح المايكروفون" : "Toggle Mic Mute",
        KeybindAction.SpeakerMute => IsArabic ? "كتم / فتح صوت النظام" : "Toggle Speaker Mute",
        KeybindAction.MediaPlayPause => IsArabic ? "تشغيل / إيقاف الفيديو والصوت" : "Media / Video Play-Pause",
        KeybindAction.MediaNext => IsArabic ? "الفيديو / المقطع التالي" : "Next Video / Track",
        KeybindAction.MediaPrev => IsArabic ? "الفيديو / المقطع السابق" : "Previous Video / Track",
        KeybindAction.VideoSeekForward => IsArabic ? "تقديم الفيديو (+10 ثوانٍ)" : "Seek Video Forward (+10s)",
        KeybindAction.VideoSeekBackward => IsArabic ? "إرجاع الفيديو (-10 ثوانٍ)" : "Seek Video Backward (-10s)",
        KeybindAction.VideoFullscreen => IsArabic ? "ملء الشاشة للفيديو (YouTube)" : "Video Fullscreen (YouTube)",
        KeybindAction.VolumeUp => IsArabic ? "رفع صوت النظام (+6%)" : "System Volume Up (+6%)",
        KeybindAction.VolumeDown => IsArabic ? "خفض صوت النظام (-6%)" : "System Volume Down (-6%)",
        KeybindAction.MediaSwitcher => IsArabic ? "مبدّل مشغلات الصوت والفيديو (YouTube / Spotify)" : "Audio/Media Player Switcher",
        KeybindAction.ToggleAllWidgets => IsArabic ? "إظهار / إخفاء جميع ويدجتات سطح المكتب" : "Toggle All Desktop Widgets",
        KeybindAction.CleanDesktop => IsArabic ? "تهيئة وعرض سطح مكتب نظيف" : "Clean Desktop Widgets View",
        KeybindAction.StandByMode => IsArabic ? "وضع الاستراحة / شاشة السكون الزجاجية" : "StandBy Glass Lock / Idle Screen",
        KeybindAction.ToggleClock => IsArabic ? "تبديل ويدجت الساعة" : "Toggle Widget: Clock",
        KeybindAction.ToggleCpu => IsArabic ? "تبديل ويدجت المعالج" : "Toggle Widget: CPU",
        KeybindAction.ToggleRam => IsArabic ? "تبديل ويدجت الذاكرة" : "Toggle Widget: RAM",
        KeybindAction.ToggleBattery => IsArabic ? "تبديل ويدجت البطارية" : "Toggle Widget: Battery",
        KeybindAction.ToggleStorage => IsArabic ? "تبديل ويدجت التخزين" : "Toggle Widget: Storage",
        KeybindAction.ToggleMedia => IsArabic ? "تبديل ويدجت الوسائط" : "Toggle Widget: Media",
        KeybindAction.ToggleWeather => IsArabic ? "تبديل ويدجت الطقس" : "Toggle Widget: Weather",
        KeybindAction.ToggleNetwork => IsArabic ? "تبديل ويدجت الشبكة" : "Toggle Widget: Network",
        KeybindAction.ToggleQuickControl => IsArabic ? "تبديل ويدجت التحكم السريع" : "Toggle Widget: Quick Control",
        KeybindAction.ToggleFocusTimer => IsArabic ? "تبديل ويدجت مؤقت التركيز" : "Toggle Widget: Focus Timer",
        KeybindAction.ToggleClipboard => IsArabic ? "تبديل ويدجت الحافظة" : "Toggle Widget: Clipboard",
        KeybindAction.ToggleMiniPill => IsArabic ? "تبديل شريط الساعة المصغر" : "Toggle Widget: Mini Pill",
        _ => action.ToString()
    };

    public string ScCtrlTabTitle => IsArabic ? "مبدّل البرامج الدائري" : "Circular App Switcher";
    public string ScCtrlTabDesc => IsArabic
        ? "افتح القائمة الدائرية واستمر بالضغط على Ctrl مع تكرار Tab للتنقل، ثم اترك Ctrl للفتح."
        : "Opens the liquid-glass ring. Hold Ctrl and tap Tab to step through apps, then release Ctrl to focus.";

    public string ScShiftTabTitle => IsArabic ? "الرجوع للبرنامج السابق" : "Reverse App Cycle";
    public string ScShiftTabDesc => IsArabic
        ? "أثناء تثبيت Ctrl، اضغط Shift + Tab للرجوع خطوة للخلف في القائمة الدائرية."
        : "While holding Ctrl in the switcher, press Shift + Tab to step backward smoothly.";

    public string ScSpaceTitle => IsArabic ? "إظهار / إخفاء واجهة نسّق" : "Toggle Nasseq Workspace";
    public string ScSpaceDesc => IsArabic
        ? "يفتح أو يخفي نافذة نسّق الرئيسية في أي وقت أثناء العمل."
        : "Summons or hides the main Nasseq hub window from anywhere on Windows.";

    public string ScEscTitle => IsArabic ? "إلغاء التبديل" : "Cancel Switcher";
    public string ScEscDesc => IsArabic
        ? "أغلق مبدّل النوافذ الدائري فوراً دون تغيير النافذة النشطة الحالية."
        : "Dismisses the circular switcher without changing your current window.";

    public string ScDockTitle => IsArabic ? "الـ Dock العائم أسفل الشاشة" : "Floating Always-On Dock";
    public string ScDockDesc => IsArabic
        ? "شريط مستقل أسفل الشاشة يعرض البرامج النشطة بنقاط مضيئة مع وصول سريع للتطبيقات."
        : "Independent bottom glass capsule with running app dots and instant launchers.";

    public string ScStudioTitle => IsArabic ? "تخصيص الزجاج والألوان" : "Live Glass Studio";
    public string ScStudioDesc => IsArabic
        ? "عدّل الشفافية، لون الإضاءة المخصص، ستايل الساعة، واللغة مباشرة من تبويب التخصيص."
        : "Customize glass opacity, accent color swatches, clock style, and language in Studio.";

    // Studio & Settings
    public string StudioTitle => IsArabic ? "استوديو نسّق والإعدادات" : "NASSEQ STUDIO & SETTINGS";
    public string StudioSubtitle => IsArabic ? "تحكم كامل بالشفافية، الألوان، الساعة، التحديثات، والويدجتات" : "Customize transparency, accent color, clock face, updates & widgets";
    public string OpacityLabel => IsArabic ? "درجة الشفافية والضبابية" : "GLASS OPACITY & TINT";
    public string AccentLabel => IsArabic ? "لون الإضاءة المخصص" : "CUSTOM ACCENT COLOR";
    public string AccentDefaultBtn => IsArabic ? "تلقائي" : "Theme Default";
    public string ClockStyleLabel => IsArabic ? "ستايل الساعة" : "CLOCK STYLE";
    public string ClockZen => IsArabic ? "زين دوتس" : "Zen Display";
    public string ClockSplit => IsArabic ? "مقسم مزدوج" : "Split Duo";
    public string ClockNeon => IsArabic ? "نيون مبسط" : "Minimal Neon";

    public string BehaviorLabel => IsArabic ? "النظام والصوت والأوضاع" : "SYSTEM, AUDIO & MODES";
    public string FloatingDockToggle => IsArabic ? "تفعيل الـ Dock العائم" : "Floating Bottom Dock";
    public string SoundsToggle => IsArabic ? "أصوات مائية للواجهة" : "UI Water Sounds";
    public string StartupToggle => IsArabic ? "تشغيل تلقائي مع الحاسوب" : "Launch at Startup";
    public string StartupToggleOn => IsArabic ? "تشغيل مع الحاسوب: مفعّل" : "Auto-Start: ON";
    public string StartupToggleOff => IsArabic ? "تشغيل مع الحاسوب: معطّل" : "Auto-Start: OFF";
    public string WidgetsManagerLabel => IsArabic ? "التحكم بالويدجتات (داخل التطبيق وعلى سطح المكتب)" : "WIDGETS MANAGER (IN HUB & ON DESKTOP)";
    public string InHubBadge => IsArabic ? "بالواجهة" : "In Hub";
    public string OnDesktopBadge => IsArabic ? "على الشاشة" : "On Desktop";
    public string LockWidgetsToggle => IsArabic ? "قفل تحريك العناصر (مفعّل)" : "Lock Desktop Drag";
    public string SetupDesktopBtn => IsArabic ? "تهيئة سطح المكتب" : "Setup Desktop";
    public string CleanDesktopBtn => IsArabic ? "سطح مكتب نظيف" : "Clean Desktop View";
    public string ClearDesktopBtn => IsArabic ? "إزالة الكل" : "Clear All";
    public string TraySetupDesktop => IsArabic ? "تهيئة كل الويدجتات على سطح المكتب" : "Setup Desktop Widgets Layout";
    public string TrayStandBy => IsArabic ? "تشغيل وضع الاستراحة (StandBy)" : "Enter StandBy Screen";
    public string TipPinDesktop => IsArabic ? "تثبيت على سطح المكتب" : "Pin to Desktop";
    public string TipRemoveDesktop => IsArabic ? "إزالة من سطح المكتب" : "Remove from Desktop";

    // Customize Tab (Taskbar, Dynamic Dock/Sidebar, Smart Folders, Desktop Presets, Wallpapers, StandBy & Win+L)
    public string CustHeroTitle => IsArabic ? "تخصيص سطح المكتب" : "DESKTOP STUDIO";
    public string CustHeroSub => IsArabic
        ? "تحكم بالشريط العائم، المجلدات الذكية، الخلفيات الجاهزة وشاشة السكون بكل بساطة"
        : "Customize Dock, Smart Folders, Presets, Wallpapers & StandBy with one click";

    public string PresetsTitle => IsArabic ? "الخلفيات والقوالب المحفوظة" : "WALLPAPERS & SAVED DESIGNS";
    public string ThemeWallpapersLbl => IsArabic ? "خلفيات المظاهر الزجاجية" : "GLASS THEME WALLPAPERS";
    public string AutoWallpaperLbl => IsArabic ? "تغيير الخلفية تلقائياً مع المظهر" : "Match Wallpaper to Theme";
    public string TaskbarThemeSyncLbl => IsArabic ? "تلوين الشريط مع المظهر والشفافية" : "Tint Taskbar with Theme & Opacity";
    public string PresetCrimson => IsArabic ? "أوبسيديان الداكن" : "Obsidian Crimson";
    public string PresetApple => IsArabic ? "أسلوب Apple النظيف" : "Apple Frosted";
    public string PresetArctic => IsArabic ? "أركتيك السماوي" : "Arctic Flow";
    public string PresetMinimal => IsArabic ? "بساطة زجاجية" : "Minimal Glass";
    public string PickWallpaperBtn => IsArabic ? "اختيار خلفية من جهازك" : "Pick Custom Wallpaper";
    public string RestoreWallpaperBtn => IsArabic ? "استعادة الخلفية الأصلية" : "Restore Original";
    public string SavePresetBtn => IsArabic ? "حفظ تصميمي كقالب" : "Save Preset";
    public string PresetAppliedToast => IsArabic ? "تم تطبيق القالب" : "Preset Applied";

    public string TaskbarTitle => IsArabic ? "شريط المهام (TASKBAR)" : "WINDOWS TASKBAR";
    public string TbDefault => IsArabic ? "الافتراضي" : "Default";
    public string TbTransparent => IsArabic ? "شفاف" : "Transparent";
    public string TbBlur => IsArabic ? "ضبابي" : "Glass Blur";
    public string TbAutoHide => IsArabic ? "إخفاء تلقائي" : "Auto-Hide";

    public string DockCustTitle => IsArabic ? "الشريط العائم والجانبي" : "FLOATING DOCK & SIDEBAR";
    public string DockPosBottom => IsArabic ? "أسفل" : "Bottom";
    public string DockPosTop => IsArabic ? "أعلى" : "Top";
    public string DockPosLeft => IsArabic ? "يسار" : "Left";
    public string DockPosRight => IsArabic ? "يمين" : "Right";
    public string DockPosFree => IsArabic ? "حر" : "Free";
    public string DockStyleCapsule => IsArabic ? "كبسولة" : "Capsule";
    public string DockStyleApple => IsArabic ? "Apple Dock" : "Apple Dock";
    public string DockStyleSidebar => IsArabic ? "شريط جانبي" : "Sidebar";
    public string DockStyleMinimal => IsArabic ? "نحيف" : "Minimal";
    public string DockAutoHideLbl => IsArabic ? "إخفاء عند الحافة" : "Edge Auto-Hide";
    public string DockIconSizeLbl => IsArabic ? "حجم الأيقونات" : "ICON SIZE";
    public string DockAddAppBtn => IsArabic ? "إضافة تطبيق" : "Add App";
    public string DockAddFolderBtn => IsArabic ? "إضافة مجلد" : "Add Folder";
    public string DockItemsLbl => IsArabic ? "التطبيقات المضافة بالشريط" : "DOCK APPS";

    public string FoldersTitle => IsArabic ? "المجلدات الذكية على سطح المكتب" : "SMART DESKTOP FOLDERS";
    public string FolderCreateBtn => IsArabic ? "إنشاء مجلد" : "New Folder";
    public string FolderStyleApple => IsArabic ? "شبكة 2×2" : "2×2 Grid";
    public string FolderStyleCard => IsArabic ? "بطاقة" : "Glass Card";
    public string FolderStyleOrb => IsArabic ? "دائرة" : "Neon Orb";
    public string FolderStyleStrip => IsArabic ? "شريط" : "Strip";
    public string FolderAddItemBtn => IsArabic ? "إضافة برنامج" : "Add App";
    public string FolderSkinRealBtn => IsArabic ? "تلوين المجلد" : "Folder Icon";
    public string FolderPinnedOn => IsArabic ? "على الشاشة" : "Pinned";
    public string FolderPinnedOff => IsArabic ? "إظهار" : "Pin";

    public string StandByTitle => IsArabic ? "شاشة السكون ومزامنة القفل (WIN + L)" : "STANDBY SCREEN & WIN+L LOCK SYNC";
    public string StandByOpenBtn => IsArabic ? "تشغيل شاشة السكون الآن" : "Open StandBy Screen";
    public string StandByIdleOff => IsArabic ? "تشغيل تلقائي: معطّل" : "Auto-Idle: Off";
    public string StandByIdleMins => IsArabic ? "تلقائي بعد {0} د" : "Auto after {0}m";
    public string LockSyncNowBtn => IsArabic ? "مزامنة شاشة القفل (Win+L)" : "Sync Lock Screen (Win+L)";
    public string LockSyncAutoBtn => IsArabic ? "مزامنة تلقائية قبل القفل" : "Auto-Sync on Lock";
    public string StandByUnlockBtn => IsArabic ? "إلغاء السكون والعودة" : "Wake / Return";
    public string StandByWinLockBtn => IsArabic ? "قفل ويندوز (Win + L)" : "Lock Windows (Win+L)";
    public string LockSyncedToast => IsArabic ? "تم تحديث خلفية القفل" : "Lock Screen Synced";

    public string ShortcutOn => IsArabic ? "Ctrl+Tab: مفعّل" : "Ctrl+Tab: ON";
    public string ShortcutOff => IsArabic ? "Ctrl+Tab: متوقف" : "Ctrl+Tab: OFF";

    public string SettingsTitle => IsArabic ? "الإعدادات" : "SETTINGS";
    public string SettingsSubtitle => IsArabic ? "تخصيص اللغة والمظهر والاختصارات" : "Language, appearance & shortcuts";
    public string LanguageLabel => IsArabic ? "لغة الواجهة" : "INTERFACE LANGUAGE";
    public string ThemeLabel => IsArabic ? "المظهر الزجاجي" : "GLASS THEME";
    public string HotkeyLabel => IsArabic ? "اختصار مبدّل النوافذ (Ctrl + Tab)" : "WINDOW SWITCHER (Ctrl + Tab)";
    public string CloseLabel => IsArabic ? "تم" : "Done";

    // Switchers (App & Media)
    public string SwitcherEmpty => IsArabic ? "لا توجد نوافذ مفتوحة" : "No open windows";
    public string SwitcherHoldHint => IsArabic ? "Tab للتالي · اترك Ctrl" : "Tab next · Release Ctrl";
    public string SwitcherAltHint => IsArabic ? "Q للتالي · اترك Alt" : "Q next · Release Alt";
    public string SwitcherInteractiveHint => IsArabic ? "الأسهم أو النقر · Esc" : "Arrows / Click · Esc";
    public string MediaSwitcherEmpty => IsArabic ? "لا توجد مشغلات صوت أو فيديو نشطة" : "No active audio or video players";
    public string MediaSwitcherHint => IsArabic ? "اختر مشغّلاً للتبديل والتشغيل · Esc" : "Pick player to switch & control · Esc";
    public string MediaPlayingBadge => IsArabic ? "يعمل الآن" : "Playing";
    public string MediaPausedBadge => IsArabic ? "متوقف مؤقتاً" : "Paused";

    // OSD Toasts
    public string OsdMicMuted => IsArabic ? "تم كتم المايك" : "MIC MUTED";
    public string OsdMicLive => IsArabic ? "المايك مفعّل" : "MIC LIVE";
    public string OsdVolMuted => IsArabic ? "تم كتم الصوت" : "SOUND MUTED";
    public string OsdVolLive => IsArabic ? "الصوت مفعّل" : "SOUND ON";
    public string OsdWidgetsShown => IsArabic ? "تم إظهار الويدجتات" : "WIDGETS SHOWN";
    public string OsdWidgetsHidden => IsArabic ? "تم إخفاء الويدجتات" : "WIDGETS HIDDEN";

    // Updates (GitHub & Microsoft Store)
    public string UpdatesSectionLabel => IsArabic ? "التحديثات التلقائية (GitHub و Microsoft Store)" : "UPDATES (GITHUB & MICROSOFT STORE)";
    public string UpdateSourceGitHub => IsArabic ? "مصدر: GitHub Releases" : "Source: GitHub";
    public string UpdateSourceMsStore => IsArabic ? "مصدر: Microsoft Store" : "Source: Microsoft Store";
    public string AutoUpdateToggle => IsArabic ? "فحص تلقائي عند التشغيل" : "Auto-Check on Launch";
    public string CheckUpdatesBtn => IsArabic ? "التحقق من التحديثات" : "Check for Updates";
    public string CheckingUpdates => IsArabic ? "جاري الفحص..." : "Checking...";
    public string UpdateUpToDate => IsArabic ? "نسّق محدّث لآخر إصدار" : "Nasseq is up to date";
    public string UpdateError => IsArabic ? "تعذر الوصول للخادم حالياً" : "Could not reach update server";
    public string UpdateAvailableTitle => IsArabic ? "يتوفر تحديث جديد لـ نسّق!" : "NEW NASSEQ UPDATE AVAILABLE!";
    public string UpdateNowBtn => IsArabic ? "تحديث الآن" : "Update Now";
    public string UpdateLaterBtn => IsArabic ? "لاحقاً" : "Later";
    public string UpdateDownloading => IsArabic ? "جاري تنزيل وتجهيز التحديث..." : "Downloading & staging update...";
    public string UpdateReadyTitle => IsArabic ? "التحديث جاهز للتشغيل!" : "UPDATE READY TO APPLY!";
    public string UpdateReadyMsg => IsArabic
        ? "تم تنزيل وتجهيز التحديث بنجاح دون حذف أي إعدادات. أعد تشغيل نسّق لإكمال التحديث."
        : "Update staged cleanly with all settings preserved. Restart Nasseq to finish updating.";
    public string RestartNowBtn => IsArabic ? "إعادة تشغيل الآن" : "Restart Now";
    public string UpdateRepoPlaceholder => IsArabic ? "مستودع GitHub (owner/repo) أو معرّف المتجر" : "GitHub repo (owner/repo) or Store ID";
    public string UpdateChannelGitHub => IsArabic ? "القناة الرسمية التلقائية: GitHub Releases (AhmedKassab287/Nasseq)" : "Official auto-update channel: GitHub Releases (AhmedKassab287/Nasseq)";
    public string UpdateChannelStore => IsArabic ? "القناة الرسمية التلقائية: Microsoft Store" : "Official auto-update channel: Microsoft Store";
    public string UpdateChannelManagedStore => IsArabic ? "تُدار التحديثات تلقائياً بواسطة متجر Microsoft Store" : "Updates are managed automatically by Microsoft Store";
    public string UpdateManagedByStoreStatus => IsArabic ? "نسّق مُدار عبر متجر Microsoft Store (التحديثات تلقائية)" : "Managed via Microsoft Store (automatic updates)";
    public string OpenStoreUpdatesBtn => IsArabic ? "تحديثات Microsoft Store" : "Microsoft Store Updates";
    public string AboutDevTitle => IsArabic ? "المطوّر والملكية الفكرية" : "DEVELOPER & COPYRIGHT";
    public string AboutDevBody => IsArabic
        ? "تطوير أحمد قصاب (AKASS) · جميع الحقوق محفوظة © 2026"
        : "Built by Ahmed Kassab (AKASS) · All rights reserved © 2026";
    public string VisitBlogBtn => IsArabic ? "مدونة akass.dev" : "akass.dev";
    public string ResetDefaultsBtn => IsArabic ? "إعادة ضبط المصنع" : "Reset Defaults";
    public string UninstallBtn => IsArabic ? "إزالة التثبيت" : "Uninstall Nasseq";
    public string UninstallModalTitle => IsArabic ? "إزالة تثبيت نسّق" : "UNINSTALL NASSEQ";
    public string UninstallModalBody => IsArabic
        ? "سيتم إيقاف نسّق وإزالة ملفات البرنامج، الاختصارات، قوائم سطح المكتب، والتشغيل التلقائي. هل تريد الإبقاء على إعداداتك أم الحذف بالكامل؟"
        : "Nasseq will close and remove app binaries, shortcuts, startup entry, and desktop shell items. Keep your settings or remove everything?";
    public string UninstallKeepBtn => IsArabic ? "إزالة (حفظ الإعدادات)" : "Uninstall & Keep Settings";
    public string UninstallFullBtn => IsArabic ? "حذف كامل" : "Full Remove";
    public string UninstallCancelBtn => IsArabic ? "إلغاء" : "Cancel";

    // Tooltips
    public string TipSettings => IsArabic ? "الإعدادات واللغات" : "Settings & Languages";
    public string TipPin => IsArabic ? "تثبيت بالأعلى" : "Pin Always on Top";
    public string TipHide => IsArabic ? "إخفاء بجانب الساعة (Ctrl+Space)" : "Hide to Tray (Ctrl+Space)";
    public string TipExit => IsArabic ? "إغلاق التطبيق" : "Exit Application";
    public string TipSwitcher => IsArabic ? "مبدّل النوافذ (Ctrl + Tab)" : "Window Switcher (Ctrl + Tab)";
    public string TipExplorer => IsArabic ? "مستكشف الملفات" : "File Explorer";
    public string TipTerminal => IsArabic ? "الطرفية" : "Terminal";
    public string TipWinSettings => IsArabic ? "إعدادات ويندوز" : "Windows Settings";
    public string TipTaskMgr => IsArabic ? "إدارة المهام" : "Task Manager";
    public string TipCalc => IsArabic ? "الحاسبة" : "Calculator";
    public string TipBrowser => IsArabic ? "المتصفح" : "Web Browser";
    public string TipHub => IsArabic ? "إظهار / إخفاء الواجهة" : "Toggle Nasseq Hub";

    // Tray
    public string TrayOpenHub => IsArabic ? "فتح واجهة نسّق (Ctrl + Space)" : "Open Nasseq (Ctrl + Space)";
    public string TrayOpenSwitcher => IsArabic ? "فتح مبدّل النوافذ (Ctrl + Tab)" : "Open Window Switcher (Ctrl + Tab)";
    public string TrayOpenMediaSwitcher => IsArabic ? "مبدّل مشغلات الصوت والفيديو" : "Media Players Switcher";
    public string TrayCheckUpdates => IsArabic ? "التحقق من التحديثات" : "Check for Updates";
    public string TrayToggleDock => IsArabic ? "إظهار / إخفاء الـ Dock العائم" : "Toggle Floating Dock";
    public string TrayTheme => IsArabic ? "تغيير الثيم الزجاجي" : "Glass Theme";
    public string TrayLanguage => IsArabic ? "اللغة / Language" : "Language / اللغة";
    public string TrayPauseHotkey => IsArabic ? "إيقاف اختصار Ctrl + Tab" : "Pause Ctrl + Tab";
    public string TrayResumeHotkey => IsArabic ? "تفعيل اختصار Ctrl + Tab" : "Enable Ctrl + Tab";
    public string TrayExit => IsArabic ? "خروج" : "Exit";
}
