using System;
using System.Collections.Generic;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;
using WinUI.Widgets;

namespace WinUI.Windows;

internal sealed partial class DashboardWindow
{
    private readonly List<GlassCard> _custCards = [];
    private readonly List<TextBlock> _custHeaders = [];

    private TextBlock _custHeroTitle = null!;
    private TextBlock _custHeroSub = null!;
    private TextBlock _gridDesignerHdr = null!;
    private DesktopGridDesignerControl _gridDesigner = null!;

    // Saved Presets & Wallpapers
    private Grid _savedPresetsHost = null!;
    private Border _presetNameFrame = null!;
    private TextBox _presetNameBox = null!;
    private GlassPillButton _savePresetBtn = null!;
    private TextBlock _savePresetTxt = null!;
    private TextBlock _wpGalleryHdr = null!;
    private readonly List<(ThemeWallpaperInfo Info, GlassPillButton Btn, TextBlock Txt)> _wallpaperButtons = [];
    private GlassPillButton _pickWallpaperBtn = null!;
    private TextBlock _pickWallpaperTxt = null!;
    private GlassPillButton _restoreWallpaperBtn = null!;
    private TextBlock _restoreWallpaperTxt = null!;
    private GlassPillButton _autoWallpaperBtn = null!;
    private TextBlock _autoWallpaperTxt = null!;

    // Taskbar & Dynamic Dock/Sidebar
    private readonly List<(TaskbarStyleMode Mode, GlassPillButton Btn, TextBlock Txt)> _taskbarButtons = [];
    private GlassPillButton _taskbarSyncBtn = null!;
    private TextBlock _taskbarSyncTxt = null!;
    private readonly List<(DockPosition Pos, GlassPillButton Btn, TextBlock Txt)> _dockPosButtons = [];
    private readonly List<(DockVisualStyle Style, GlassPillButton Btn, TextBlock Txt)> _dockStyleButtons = [];
    private readonly List<(float Scale, GlassPillButton Btn, TextBlock Txt)> _dockSizeButtons = [];
    private GlassPillButton _dockEdgeAutoHideBtn = null!;
    private TextBlock _dockEdgeAutoHideTxt = null!;
    private TextBlock _dockSizeHdr = null!;
    private GlassPillButton _dockAddAppBtn = null!;
    private TextBlock _dockAddAppTxt = null!;
    private GlassPillButton _dockAddFolderBtn = null!;
    private TextBlock _dockAddFolderTxt = null!;
    private StackPanel _dockItemsHost = null!;

    // Smart Folders
    private Border _newFolderNameFrame = null!;
    private TextBox _newFolderNameBox = null!;
    private readonly List<(FolderStyleKind Style, GlassPillButton Btn, TextBlock Txt)> _newFolderStyleButtons = [];
    private readonly List<(string Hex, GlassPillButton Btn)> _newFolderAccentBtns = [];
    private FolderStyleKind _selectedFolderStyle = FolderStyleKind.AppleGrid;
    private string _selectedFolderAccent = "#38BDF8";
    private GlassPillButton _createFolderBtn = null!;
    private TextBlock _createFolderTxt = null!;
    private readonly List<(FolderAnchorEdge Edge, GlassPillButton Btn, TextBlock Txt)> _folderAlignButtons = [];
    private StackPanel _foldersListHost = null!;

    // StandBy & Win+L Sync
    private GlassPillButton _standByNowBtn = null!;
    private TextBlock _standByNowTxt = null!;
    private GlassPillButton _standByIdleBtn = null!;
    private TextBlock _standByIdleTxt = null!;
    private GlassPillButton _lockSyncNowBtn = null!;
    private TextBlock _lockSyncNowTxt = null!;
    private GlassPillButton _lockSyncAutoBtn = null!;
    private TextBlock _lockSyncAutoTxt = null!;

    public event Action<CustomDesktopPreset>? CustomPresetRequested;
    public event Action<TaskbarStyleMode>? TaskbarStyleChanged;
    public event Action? DockConfigChanged;
    public event Action<string, bool>? SmartFolderPinToggled;
    public event Action<string>? SmartFolderUpdated;
    public event Action<string>? SmartFolderDeleted;
    public event Action<FolderAnchorEdge>? FoldersAlignRequested;
    public event Action<WidgetId, int, int>? PlaceWidgetOnGridRequested;
    public event Action<string, int, int>? PlaceFolderOnGridRequested;
    public event Action? StandByRequested;
    public event Action? LockScreenSyncRequested;

    private ScrollViewer BuildCustomizeView()
    {
        _custHeroTitle = new TextBlock { Text = Loc.Shared.CustHeroTitle, FontFamily = AppFonts.Ui, FontSize = AppFonts.Size(20, 1.5) };
        _custHeroSub = new TextBlock { Text = Loc.Shared.CustHeroSub, FontFamily = AppFonts.Ui, FontSize = AppFonts.Size(13, 1), TextWrapping = TextWrapping.Wrap };
        var heroStack = new StackPanel { Spacing = 4 };
        heroStack.Children.Add(_custHeroTitle);
        heroStack.Children.Add(_custHeroSub);
        var heroCard = new GlassCard(heroStack, cornerRadius: 22, padding: new Thickness(20, 16, 20, 16), interactiveHover: false, elevated: true);
        _custCards.Add(heroCard);

        // Interactive Desktop Grid Layout Designer Card (full width, spacious!)
        _gridDesignerHdr = CreateCustHeader(Loc.Shared.IsArabic
            ? "ساحة تصميم سطح المكتب (الشبكة التفاعلية)"
            : "INTERACTIVE DESKTOP GRID DESIGNER");
        _gridDesigner = new DesktopGridDesignerControl();
        _gridDesigner.PlaceWidgetRequested += (wid, x, y) => PlaceWidgetOnGridRequested?.Invoke(wid, x, y);
        _gridDesigner.PlaceFolderRequested += (fid, x, y) => PlaceFolderOnGridRequested?.Invoke(fid, x, y);
        _gridDesigner.AutoArrangeRequested += () => SetupDesktopRequested?.Invoke();
        _gridDesigner.LockToggled += () =>
        {
            _widgetsLocked = !_widgetsLocked;
            AppSettings.Current.WidgetsLocked = _widgetsLocked;
            AppSettings.Save();
            _lockWidgetsTxt.Text = Loc.Shared.LockWidgetsToggle;
            ApplyTheme(ThemeManager.Shared.Current, false);
        };

        var gridStack = new StackPanel { Spacing = 10 };
        gridStack.Children.Add(_gridDesignerHdr);
        gridStack.Children.Add(_gridDesigner);
        var gridCard = new GlassCard(gridStack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _custCards.Add(gridCard);

        // Row A (2-Column Bento): Left = Saved Designs & Wallpapers | Right = Taskbar & StandBy
        var presetsLbl = CreateCustHeader(Loc.Shared.PresetsTitle);
        _savedPresetsHost = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        _savedPresetsHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _savedPresetsHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _presetNameBox = CreateCleanInputBox(Loc.Shared.IsArabic ? "اسم التصميم المخصص لحفظه..." : "Custom design name...");
        _presetNameFrame = WrapInputFrame(_presetNameBox);
        _presetNameFrame.Height = 40;

        _savePresetTxt = CreateCenteredPillLabel(Loc.Shared.SavePresetBtn, useZenDots: false, fontSize: 12);
        _savePresetBtn = new GlassPillButton(WithIcon("\uE74E", _savePresetTxt, 15), Loc.Shared.SavePresetBtn, 13, new Thickness(16, 0, 16, 0), height: 40);
        _savePresetBtn.Clicked += () =>
        {
            string name = string.IsNullOrWhiteSpace(_presetNameBox.Text) ? $"Setup {AppSettings.Current.SavedPresets.Count + 1}" : _presetNameBox.Text.Trim();
            DesktopPresetService.SaveCurrentAsPreset(name);
            _presetNameBox.Text = string.Empty;
            RebuildSavedPresetsList();
        };

        _pickWallpaperTxt = CreateCenteredPillLabel(Loc.Shared.PickWallpaperBtn, useZenDots: false, fontSize: 12);
        _pickWallpaperBtn = new GlassPillButton(WithIcon("\uE91B", _pickWallpaperTxt, 15), Loc.Shared.PickWallpaperBtn, 13, new Thickness(14, 0, 14, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _pickWallpaperBtn.Clicked += async () =>
        {
            string? img = await AppIconService.PickImageAsync(_handle);
            if (!string.IsNullOrWhiteSpace(img))
                DesktopPresetService.SetWallpaper(img);
        };

        _restoreWallpaperTxt = CreateCenteredPillLabel(Loc.Shared.RestoreWallpaperBtn, useZenDots: false, fontSize: 12);
        _restoreWallpaperBtn = new GlassPillButton(WithIcon("\uE777", _restoreWallpaperTxt, 15), Loc.Shared.RestoreWallpaperBtn, 13, new Thickness(14, 0, 14, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _restoreWallpaperBtn.Clicked += () => DesktopPresetService.RestoreOriginalWallpaper();

        var saveRow = new Grid { ColumnSpacing = 10 };
        saveRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        saveRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_presetNameFrame, 0);
        Grid.SetColumn(_savePresetBtn, 1);
        saveRow.Children.Add(_presetNameFrame);
        saveRow.Children.Add(_savePresetBtn);

        var wpGalleryHdr = new TextBlock
        {
            Text = Loc.Shared.ThemeWallpapersLbl,
            FontFamily = AppFonts.Ui,
            FontSize = AppFonts.Size(11.5, 1.5),
            CharacterSpacing = Loc.Shared.IsArabic ? 0 : 35
        };
        _wpGalleryHdr = wpGalleryHdr;

        var wpGalleryGrid = CreateUniformColumnsGrid(2, 3);
        var wallpapers = DesktopPresetService.BuiltInWallpapers;
        for (int i = 0; i < wallpapers.Count; i++)
        {
            ThemeWallpaperInfo wp = wallpapers[i];
            var cA = ThemeManager.ParseHex(wp.HexA)!.Value;
            var cB = ThemeManager.ParseHex(wp.HexB)!.Value;
            var orb = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                Background = new LinearGradientBrush
                {
                    StartPoint = new global::Windows.Foundation.Point(0, 0),
                    EndPoint = new global::Windows.Foundation.Point(1, 1),
                    GradientStops =
                    {
                        new GradientStop { Color = cA, Offset = 0 },
                        new GradientStop { Color = cB, Offset = 1 }
                    }
                }
            };
            var lbl = CreateCenteredPillLabel(Loc.Shared.IsArabic ? wp.NameAr : wp.NameEn, useZenDots: false, fontSize: 11);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(orb);
            row.Children.Add(lbl);

            var wpBtn = new GlassPillButton(row, Loc.Shared.IsArabic ? wp.NameAr : wp.NameEn, 12, new Thickness(10, 0, 10, 0), height: 34)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            wpBtn.Clicked += () =>
            {
                _ = System.Threading.Tasks.Task.Run(() =>
                {
                    DesktopPresetService.EnsureBuiltInWallpapers();
                    DesktopPresetService.SetWallpaper(DesktopPresetService.GetBuiltInWallpaperPath(wp.FileName));
                }).ContinueWith(_ => DispatcherQueue.TryEnqueue(() => ApplyTheme(ThemeManager.Shared.Current, false)));
            };
            Grid.SetRow(wpBtn, i / 3);
            Grid.SetColumn(wpBtn, i % 3);
            _wallpaperButtons.Add((wp, wpBtn, lbl));
            wpGalleryGrid.Children.Add(wpBtn);
        }

        _autoWallpaperTxt = CreateCenteredPillLabel(Loc.Shared.AutoWallpaperLbl, useZenDots: false, fontSize: 12);
        _autoWallpaperBtn = new GlassPillButton(WithIcon("\uE790", _autoWallpaperTxt, 15), Loc.Shared.AutoWallpaperLbl, 13, new Thickness(14, 0, 14, 0), height: 36)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _autoWallpaperBtn.Clicked += () =>
        {
            AppSettings.Current.AutoWallpaperWithTheme = !AppSettings.Current.AutoWallpaperWithTheme;
            AppSettings.Save();
            if (AppSettings.Current.AutoWallpaperWithTheme)
            {
                _ = System.Threading.Tasks.Task.Run(() => DesktopPresetService.ApplyThemeDefaultWallpaper(ThemeManager.Shared.BaseThemeId));
            }
            ApplyTheme(ThemeManager.Shared.Current, false);
        };

        var wpRow = CreateUniformColumnsGrid(1, 2);
        Grid.SetColumn(_pickWallpaperBtn, 0);
        Grid.SetColumn(_restoreWallpaperBtn, 1);
        wpRow.Children.Add(_pickWallpaperBtn);
        wpRow.Children.Add(_restoreWallpaperBtn);

        var c1Stack = new StackPanel { Spacing = 10 };
        c1Stack.Children.Add(presetsLbl);
        c1Stack.Children.Add(saveRow);
        c1Stack.Children.Add(_savedPresetsHost);
        c1Stack.Children.Add(_wpGalleryHdr);
        c1Stack.Children.Add(wpGalleryGrid);
        c1Stack.Children.Add(wpRow);
        c1Stack.Children.Add(_autoWallpaperBtn);
        var cardPresets = new GlassCard(c1Stack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _custCards.Add(cardPresets);

        // Right Card in Row A: Windows Taskbar & StandBy / Win+L
        var tbLbl = CreateCustHeader(Loc.Shared.TaskbarTitle);
        var tbGrid = CreateUniformColumnsGrid(2, 2);
        AddTaskbarPill(tbGrid, 0, 0, TaskbarStyleMode.Default, Loc.Shared.TbDefault);
        AddTaskbarPill(tbGrid, 0, 1, TaskbarStyleMode.Transparent, Loc.Shared.TbTransparent);
        AddTaskbarPill(tbGrid, 1, 0, TaskbarStyleMode.GlassBlur, Loc.Shared.TbBlur);
        AddTaskbarPill(tbGrid, 1, 1, TaskbarStyleMode.AutoHide, Loc.Shared.TbAutoHide);

        _taskbarSyncTxt = CreateCenteredPillLabel(Loc.Shared.TaskbarThemeSyncLbl, useZenDots: false, fontSize: 12);
        _taskbarSyncBtn = new GlassPillButton(WithIcon("\uE790", _taskbarSyncTxt, 15), Loc.Shared.TaskbarThemeSyncLbl, 13, new Thickness(14, 0, 14, 0), height: 36)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _taskbarSyncBtn.Clicked += () =>
        {
            AppSettings.Current.SyncTaskbarWithTheme = !AppSettings.Current.SyncTaskbarWithTheme;
            AppSettings.Save();
            Enum.TryParse<TaskbarStyleMode>(AppSettings.Current.TaskbarStyle, out var curTb);
            TaskbarStyleChanged?.Invoke(curTb);
            ApplyTheme(ThemeManager.Shared.Current, false);
        };

        var sbLbl = CreateCustHeader(Loc.Shared.StandByTitle);
        _standByNowTxt = CreateCenteredPillLabel(Loc.Shared.StandByOpenBtn, useZenDots: false, fontSize: 12);
        _standByNowBtn = new GlassPillButton(WithIcon("\uE708", _standByNowTxt, 15), Loc.Shared.StandByOpenBtn, 13, new Thickness(14, 0, 14, 0), height: 40)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _standByNowBtn.Clicked += () => StandByRequested?.Invoke();

        _standByIdleTxt = CreateCenteredPillLabel(FormatIdleLabel(), useZenDots: false, fontSize: 12);
        _standByIdleBtn = new GlassPillButton(WithIcon("\uE916", _standByIdleTxt, 15), FormatIdleLabel(), 13, new Thickness(14, 0, 14, 0), height: 40)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _standByIdleBtn.Clicked += () =>
        {
            AppSettings.Current.StandByIdleMinutes = AppSettings.Current.StandByIdleMinutes switch { 0 => 2, 2 => 5, 5 => 10, _ => 0 };
            AppSettings.Save();
            _standByIdleTxt.Text = FormatIdleLabel();
            ApplyTheme(ThemeManager.Shared.Current, false);
        };

        _lockSyncNowTxt = CreateCenteredPillLabel(Loc.Shared.LockSyncNowBtn, useZenDots: false, fontSize: 12);
        _lockSyncNowBtn = new GlassPillButton(WithIcon("\uE72E", _lockSyncNowTxt, 15), Loc.Shared.LockSyncNowBtn, 13, new Thickness(14, 0, 14, 0), height: 40)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _lockSyncNowBtn.Clicked += () => LockScreenSyncRequested?.Invoke();

        _lockSyncAutoTxt = CreateCenteredPillLabel(Loc.Shared.LockSyncAutoBtn, useZenDots: false, fontSize: 12);
        _lockSyncAutoBtn = new GlassPillButton(WithIcon("\uE895", _lockSyncAutoTxt, 15), Loc.Shared.LockSyncAutoBtn, 13, new Thickness(14, 0, 14, 0), height: 40)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _lockSyncAutoBtn.Clicked += () =>
        {
            AppSettings.Current.AutoSyncLockScreen = !AppSettings.Current.AutoSyncLockScreen;
            AppSettings.Save();
            ApplyTheme(ThemeManager.Shared.Current, false);
        };

        var sbGrid = CreateUniformColumnsGrid(2, 2);
        Grid.SetRow(_standByNowBtn, 0); Grid.SetColumn(_standByNowBtn, 0);
        Grid.SetRow(_standByIdleBtn, 0); Grid.SetColumn(_standByIdleBtn, 1);
        Grid.SetRow(_lockSyncNowBtn, 1); Grid.SetColumn(_lockSyncNowBtn, 0);
        Grid.SetRow(_lockSyncAutoBtn, 1); Grid.SetColumn(_lockSyncAutoBtn, 1);
        sbGrid.Children.Add(_standByNowBtn);
        sbGrid.Children.Add(_standByIdleBtn);
        sbGrid.Children.Add(_lockSyncNowBtn);
        sbGrid.Children.Add(_lockSyncAutoBtn);

        var cTaskStack = new StackPanel { Spacing = 10 };
        cTaskStack.Children.Add(tbLbl);
        cTaskStack.Children.Add(tbGrid);
        cTaskStack.Children.Add(_taskbarSyncBtn);
        cTaskStack.Children.Add(sbLbl);
        cTaskStack.Children.Add(sbGrid);
        var cardTaskStandBy = new GlassCard(cTaskStack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _custCards.Add(cardTaskStandBy);

        var topPairRow = new Grid { ColumnSpacing = 12 };
        topPairRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topPairRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(cardPresets, 0);
        Grid.SetColumn(cardTaskStandBy, 1);
        topPairRow.Children.Add(cardPresets);
        topPairRow.Children.Add(cardTaskStandBy);

        // Row B (2-Column Bento): Left = Floating Dock & Apps | Right = Smart Folders
        var dkLbl = CreateCustHeader(Loc.Shared.DockCustTitle);
        var posGrid = CreateUniformColumnsGrid(1, 5);
        AddDockPosPill(posGrid, 0, 0, DockPosition.Bottom, Loc.Shared.DockPosBottom);
        AddDockPosPill(posGrid, 0, 1, DockPosition.Top, Loc.Shared.DockPosTop);
        AddDockPosPill(posGrid, 0, 2, DockPosition.Left, Loc.Shared.DockPosLeft);
        AddDockPosPill(posGrid, 0, 3, DockPosition.Right, Loc.Shared.DockPosRight);
        AddDockPosPill(posGrid, 0, 4, DockPosition.Free, Loc.Shared.DockPosFree);

        var styleGrid = CreateUniformColumnsGrid(1, 4);
        AddDockStylePill(styleGrid, 0, 0, DockVisualStyle.FloatingCapsule, Loc.Shared.DockStyleCapsule);
        AddDockStylePill(styleGrid, 0, 1, DockVisualStyle.AppleDock, Loc.Shared.DockStyleApple);
        AddDockStylePill(styleGrid, 0, 2, DockVisualStyle.SidebarNav, Loc.Shared.DockStyleSidebar);
        AddDockStylePill(styleGrid, 0, 3, DockVisualStyle.MinimalRail, Loc.Shared.DockStyleMinimal);

        _dockEdgeAutoHideTxt = CreateCenteredPillLabel(Loc.Shared.DockAutoHideLbl, useZenDots: false, fontSize: 12);
        _dockEdgeAutoHideBtn = new GlassPillButton(WithIcon("\uE740", _dockEdgeAutoHideTxt, 15), Loc.Shared.DockAutoHideLbl, 12, new Thickness(14, 0, 14, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _dockEdgeAutoHideBtn.Clicked += () =>
        {
            AppSettings.Current.DockAutoHide = !AppSettings.Current.DockAutoHide;
            AppSettings.Save();
            DockConfigChanged?.Invoke();
            ApplyTheme(ThemeManager.Shared.Current, debounceBackdrop: false);
        };

        _dockSizeHdr = CreateCustHeader(Loc.Shared.DockIconSizeLbl);
        var sizeGrid = CreateUniformColumnsGrid(1, 4);
        AddDockSizePill(sizeGrid, 0, 0, 0.85f, Loc.Shared.IsArabic ? "صغير" : "Small");
        AddDockSizePill(sizeGrid, 0, 1, 1.0f, Loc.Shared.IsArabic ? "متوسط" : "Medium");
        AddDockSizePill(sizeGrid, 0, 2, 1.18f, Loc.Shared.IsArabic ? "كبير" : "Large");
        AddDockSizePill(sizeGrid, 0, 3, 1.35f, Loc.Shared.IsArabic ? "ضخم" : "XL");

        var dockItemsHdr = CreateCustHeader(Loc.Shared.DockItemsLbl);
        _dockAddAppTxt = CreateCenteredPillLabel(Loc.Shared.DockAddAppBtn, useZenDots: false, fontSize: 12);
        _dockAddAppBtn = new GlassPillButton(WithIcon("\uE710", _dockAddAppTxt, 15), Loc.Shared.DockAddAppBtn, 12, new Thickness(14, 0, 14, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _dockAddAppBtn.Clicked += async () =>
        {
            string? path = await AppIconService.PickAppOrFileAsync(_handle);
            if (string.IsNullOrWhiteSpace(path)) return;
            AppSettings.Current.DockApps.Add(new DockAppEntry
            {
                Name = AppIconService.InferDisplayName(path),
                Target = path,
                ProcessHint = AppIconService.InferDisplayName(path),
                Glyph = "\uE756"
            });
            AppSettings.Save();
            RebuildDockItemsList();
            DockConfigChanged?.Invoke();
        };

        _dockAddFolderTxt = CreateCenteredPillLabel(Loc.Shared.DockAddFolderBtn, useZenDots: false, fontSize: 12);
        _dockAddFolderBtn = new GlassPillButton(WithIcon("\uE8B7", _dockAddFolderTxt, 15), Loc.Shared.DockAddFolderBtn, 12, new Thickness(14, 0, 14, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _dockAddFolderBtn.Clicked += async () =>
        {
            string? dir = await AppIconService.PickFolderAsync(_handle);
            if (string.IsNullOrWhiteSpace(dir)) return;
            AppSettings.Current.DockApps.Add(new DockAppEntry
            {
                Name = AppIconService.InferDisplayName(dir),
                Target = dir,
                Glyph = "\uE8B7"
            });
            AppSettings.Save();
            RebuildDockItemsList();
            DockConfigChanged?.Invoke();
        };

        var dockAddRow = CreateUniformColumnsGrid(1, 2);
        Grid.SetColumn(_dockAddAppBtn, 0);
        Grid.SetColumn(_dockAddFolderBtn, 1);
        dockAddRow.Children.Add(_dockAddAppBtn);
        dockAddRow.Children.Add(_dockAddFolderBtn);

        _dockItemsHost = new StackPanel { Spacing = 6 };

        var cDockStack = new StackPanel { Spacing = 11 };
        cDockStack.Children.Add(dkLbl);
        cDockStack.Children.Add(posGrid);
        cDockStack.Children.Add(styleGrid);
        cDockStack.Children.Add(_dockEdgeAutoHideBtn);
        cDockStack.Children.Add(_dockSizeHdr);
        cDockStack.Children.Add(sizeGrid);
        cDockStack.Children.Add(dockItemsHdr);
        cDockStack.Children.Add(dockAddRow);
        cDockStack.Children.Add(_dockItemsHost);
        var cardDock = new GlassCard(cDockStack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _custCards.Add(cardDock);

        // Right Card in Row B: Smart Desktop Folders
        var fldLbl = CreateCustHeader(Loc.Shared.FoldersTitle);
        _newFolderNameBox = CreateCleanInputBox(Loc.Shared.IsArabic ? "اسم المجلد الجديد (مثل: الألعاب)" : "New folder name (e.g. Games)...");
        _newFolderNameFrame = WrapInputFrame(_newFolderNameBox);
        _newFolderNameFrame.Height = 40;

        var fldStyleGrid = CreateUniformColumnsGrid(1, 4);
        AddFolderStylePill(fldStyleGrid, 0, 0, FolderStyleKind.AppleGrid, Loc.Shared.FolderStyleApple);
        AddFolderStylePill(fldStyleGrid, 0, 1, FolderStyleKind.GlassCard, Loc.Shared.FolderStyleCard);
        AddFolderStylePill(fldStyleGrid, 0, 2, FolderStyleKind.NeonOrb, Loc.Shared.FolderStyleOrb);
        AddFolderStylePill(fldStyleGrid, 0, 3, FolderStyleKind.MinimalStrip, Loc.Shared.FolderStyleStrip);

        var fldAccentRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        foreach (string hex in AccentSwatches)
        {
            string h = hex;
            var dot = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(ThemeManager.ParseHex(h)!.Value) };
            var sw = new GlassPillButton(dot, h, 16, width: 34, height: 34);
            sw.Clicked += () => { _selectedFolderAccent = h; ApplyTheme(ThemeManager.Shared.Current, false); };
            _newFolderAccentBtns.Add((h, sw));
            fldAccentRow.Children.Add(sw);
        }

        _createFolderTxt = CreateCenteredPillLabel(Loc.Shared.FolderCreateBtn, useZenDots: false, fontSize: 12);
        _createFolderBtn = new GlassPillButton(WithIcon("\uE8F4", _createFolderTxt, 15), Loc.Shared.FolderCreateBtn, 13, new Thickness(16, 0, 16, 0), height: 40);
        _createFolderBtn.Clicked += () =>
        {
            string name = string.IsNullOrWhiteSpace(_newFolderNameBox.Text) ? $"Folder {AppSettings.Current.SmartFolders.Count + 1}" : _newFolderNameBox.Text.Trim();
            var newFld = new SmartFolderConfig
            {
                Name = name,
                Style = _selectedFolderStyle,
                AccentHex = _selectedFolderAccent,
                PinnedOnDesktop = true
            };
            AppSettings.Current.SmartFolders.Add(newFld);
            AppSettings.Save();
            _newFolderNameBox.Text = string.Empty;
            SmartFolderPinToggled?.Invoke(newFld.Id, true);
            RebuildSmartFoldersList();
            _gridDesigner?.Rebuild();
        };

        var fldCreateTop = new Grid { ColumnSpacing = 10 };
        fldCreateTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fldCreateTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_newFolderNameFrame, 0);
        Grid.SetColumn(_createFolderBtn, 1);
        fldCreateTop.Children.Add(_newFolderNameFrame);
        fldCreateTop.Children.Add(_createFolderBtn);

        var fldAlignGrid = CreateUniformColumnsGrid(1, 4);
        AddFolderAlignPill(fldAlignGrid, 0, 0, FolderAnchorEdge.Left, Loc.Shared.DockPosLeft);
        AddFolderAlignPill(fldAlignGrid, 0, 1, FolderAnchorEdge.Right, Loc.Shared.DockPosRight);
        AddFolderAlignPill(fldAlignGrid, 0, 2, FolderAnchorEdge.Top, Loc.Shared.DockPosTop);
        AddFolderAlignPill(fldAlignGrid, 0, 3, FolderAnchorEdge.Bottom, Loc.Shared.DockPosBottom);

        _foldersListHost = new StackPanel { Spacing = 8 };

        var cFldStack = new StackPanel { Spacing = 11 };
        cFldStack.Children.Add(fldLbl);
        cFldStack.Children.Add(fldCreateTop);
        cFldStack.Children.Add(fldStyleGrid);
        cFldStack.Children.Add(fldAccentRow);
        cFldStack.Children.Add(fldAlignGrid);
        cFldStack.Children.Add(_foldersListHost);
        var cardFolders = new GlassCard(cFldStack, cornerRadius: 22, padding: new Thickness(18), interactiveHover: false);
        _custCards.Add(cardFolders);

        var bottomPairRow = new Grid { ColumnSpacing = 12 };
        bottomPairRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottomPairRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(cardDock, 0);
        Grid.SetColumn(cardFolders, 1);
        bottomPairRow.Children.Add(cardDock);
        bottomPairRow.Children.Add(cardFolders);

        var root = new StackPanel { Spacing = 12, Padding = new Thickness(10, 8, 10, 16) };
        root.Children.Add(heroCard);
        root.Children.Add(gridCard);
        root.Children.Add(topPairRow);
        root.Children.Add(bottomPairRow);

        RebuildSavedPresetsList();
        RebuildDockItemsList();
        RebuildSmartFoldersList();

        return new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = root
        };
    }

    public void RefreshCustomizeLists()
    {
        if (_customizeView is null)
            return;

        DispatcherQueue.TryEnqueue(() =>
        {
            if (_customizeView is null)
                return;
            RebuildSavedPresetsList();
            RebuildDockItemsList();
            RebuildSmartFoldersList();
            _gridDesigner?.Rebuild();
            ApplyTheme(ThemeManager.Shared.Current, false);
        });
    }

    private void RebuildSavedPresetsList()
    {
        _savedPresetsHost.Children.Clear();
        _savedPresetsHost.RowDefinitions.Clear();
        GlassTheme theme = ThemeManager.Shared.Current;
        bool ar = Loc.Shared.IsArabic;
        var saved = AppSettings.Current.SavedPresets;
        int rows = (saved.Count + 1) / 2;
        for (int r = 0; r < rows; r++)
            _savedPresetsHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (int i = 0; i < saved.Count; i++)
        {
            CustomDesktopPreset copy = saved[i];
            var txt = CreateCenteredPillLabel(copy.Name, useZenDots: false, fontSize: AppFonts.Size(11.5, 1.5));
            txt.FontFamily = AppFonts.Ui;
            txt.Foreground = theme.AccentBrush;
            var applyBtn = new GlassPillButton(WithIcon("\uE771", txt, 14), copy.Name, 12, new Thickness(12, 0, 12, 0), height: 36)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            applyBtn.SetAppearance(theme.AccentGlowBrush, theme.AccentBorderBrush);
            applyBtn.Clicked += () => CustomPresetRequested?.Invoke(copy);

            var delBtn = MakeIconActionButton("\uE74D", ar ? "حذف التصميم المحفوظ" : "Delete Saved Design", () =>
            {
                AppSettings.Current.SavedPresets.RemoveAll(p => p.Name == copy.Name);
                AppSettings.Save();
                RebuildSavedPresetsList();
            }, theme, isDestructive: true);

            var itemRow = new Grid { ColumnSpacing = 6 };
            itemRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            itemRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(applyBtn, 0);
            Grid.SetColumn(delBtn, 1);
            itemRow.Children.Add(applyBtn);
            itemRow.Children.Add(delBtn);

            Grid.SetRow(itemRow, i / 2);
            Grid.SetColumn(itemRow, i % 2);
            _savedPresetsHost.Children.Add(itemRow);
        }
        _savedPresetsHost.Visibility = saved.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RebuildDockItemsList()
    {
        _dockItemsHost.Children.Clear();
        GlassTheme theme = ThemeManager.Shared.Current;
        var list = AppSettings.Current.DockApps;
        bool ar = Loc.Shared.IsArabic;

        for (int i = 0; i < list.Count; i++)
        {
            int idx = i;
            DockAppEntry app = list[i];

            var icoBmp = AppIconService.TryLoadExtractedIcon(app.Target);
            UIElement thumb = icoBmp is not null
                ? new Image { Source = icoBmp, Width = 26, Height = 26, Stretch = Stretch.Uniform }
                : new FontIcon
                {
                    FontFamily = new FontFamily("Segoe Fluent Icons"),
                    Glyph = string.IsNullOrWhiteSpace(app.Glyph) ? "\uE756" : app.Glyph,
                    FontSize = 18,
                    Foreground = theme.AccentBrush
                };

            var nameTxt = new TextBlock
            {
                Text = app.Name,
                FontFamily = AppFonts.Ui,
                FontSize = AppFonts.Size(13, 1.5),
                Foreground = theme.TextPrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            var labelRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
            labelRow.Children.Add(thumb);
            labelRow.Children.Add(nameTxt);

            var upBtn = MakeIconActionButton("\uE70E", ar ? "تحريك للأعلى" : "Move Up", () =>
            {
                if (idx <= 0) return;
                (list[idx - 1], list[idx]) = (list[idx], list[idx - 1]);
                AppSettings.Save(); RebuildDockItemsList(); DockConfigChanged?.Invoke();
            }, theme);

            var downBtn = MakeIconActionButton("\uE70D", ar ? "تحريك للأسفل" : "Move Down", () =>
            {
                if (idx >= list.Count - 1) return;
                (list[idx + 1], list[idx]) = (list[idx], list[idx + 1]);
                AppSettings.Save(); RebuildDockItemsList(); DockConfigChanged?.Invoke();
            }, theme);

            var delBtn = MakeIconActionButton("\uE74D", ar ? "حذف من الشريط" : "Remove", () =>
            {
                list.RemoveAt(idx);
                AppSettings.Save(); RebuildDockItemsList(); DockConfigChanged?.Invoke();
            }, theme, isDestructive: true);

            var acts = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            acts.Children.Add(upBtn);
            acts.Children.Add(downBtn);
            acts.Children.Add(delBtn);

            var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(6, 4, 6, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(labelRow, 0);
            Grid.SetColumn(acts, 1);
            row.Children.Add(labelRow);
            row.Children.Add(acts);
            _dockItemsHost.Children.Add(row);
        }
    }

    private void RebuildSmartFoldersList()
    {
        _foldersListHost.Children.Clear();
        GlassTheme theme = ThemeManager.Shared.Current;
        bool ar = Loc.Shared.IsArabic;

        foreach (SmartFolderConfig cfg in AppSettings.Current.SmartFolders)
        {
            SmartFolderConfig folder = cfg;
            global::Windows.UI.Color accentCol = ThemeManager.ParseHex(folder.AccentHex) ?? theme.Accent;

            var badgeDot = new FontIcon
            {
                FontFamily = new FontFamily("Segoe Fluent Icons"),
                Glyph = "\uE8B7",
                FontSize = 17,
                Foreground = new SolidColorBrush(accentCol),
                VerticalAlignment = VerticalAlignment.Center
            };

            var nameTxt = new TextBlock
            {
                Text = folder.Name,
                FontFamily = AppFonts.Ui,
                FontSize = AppFonts.Size(13.5, 1.5),
                FontWeight = FontWeights.SemiBold,
                Foreground = theme.TextPrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            var metaTxt = new TextBlock
            {
                Text = $"{GetFolderStyleName(folder.Style)} · {folder.Items.Count}",
                FontFamily = AppFonts.Ui,
                FontSize = AppFonts.Size(11, 1),
                Foreground = theme.TextSecondaryBrush,
                VerticalAlignment = VerticalAlignment.Center
            };

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(badgeDot);
            titleStack.Children.Add(nameTxt);
            titleStack.Children.Add(metaTxt);

            var pinTxt = CreateCenteredPillLabel(folder.PinnedOnDesktop ? Loc.Shared.FolderPinnedOn : Loc.Shared.FolderPinnedOff, useZenDots: false, fontSize: AppFonts.Size(11.5, 1.5));
            pinTxt.Foreground = folder.PinnedOnDesktop ? theme.AccentBrush : theme.TextSecondaryBrush;
            var pinBtn = new GlassPillButton(pinTxt, Loc.Shared.OnDesktopBadge, 11, new Thickness(12, 0, 12, 0), height: 34, autoCapsule: false);
            pinBtn.SetAppearance(folder.PinnedOnDesktop ? theme.AccentGlowBrush : theme.PillBrush, folder.PinnedOnDesktop ? theme.AccentBorderBrush : theme.GlassBorderBrush);
            pinBtn.Clicked += () =>
            {
                bool next = !folder.PinnedOnDesktop;
                SmartFolderPinToggled?.Invoke(folder.Id, next);
                RebuildSmartFoldersList();
                _gridDesigner?.Rebuild();
            };

            var delBtn = MakeIconActionButton("\uE74D", ar ? "حذف المجلد" : "Delete Folder", () =>
            {
                SmartFolderDeleted?.Invoke(folder.Id);
                RebuildSmartFoldersList();
                _gridDesigner?.Rebuild();
            }, theme, isDestructive: true);

            var topActs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            topActs.Children.Add(pinBtn);
            topActs.Children.Add(delBtn);

            var topRow = new Grid { ColumnSpacing = 10 };
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(titleStack, 0);
            Grid.SetColumn(topActs, 1);
            topRow.Children.Add(titleStack);
            topRow.Children.Add(topActs);

            var addLbl = CreateCenteredPillLabel(Loc.Shared.FolderAddItemBtn, useZenDots: false, fontSize: AppFonts.Size(11.5, 1.5));
            addLbl.Foreground = theme.TextPrimaryBrush;
            var addItemBtn = new GlassPillButton(WithIcon("\uE710", addLbl, 14), Loc.Shared.FolderAddItemBtn, 11, new Thickness(12, 0, 12, 0), height: 34)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            addItemBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
            addItemBtn.Clicked += async () =>
            {
                string? path = await AppIconService.PickAppOrFileAsync(_handle);
                if (string.IsNullOrWhiteSpace(path)) return;
                folder.Items.Add(new SmartFolderItem { Label = AppIconService.InferDisplayName(path), Target = path });
                AppSettings.Save();
                RebuildSmartFoldersList();
                SmartFolderUpdated?.Invoke(folder.Id);
                _gridDesigner?.Rebuild();
            };

            var skinLbl = CreateCenteredPillLabel(Loc.Shared.FolderSkinRealBtn, useZenDots: false, fontSize: AppFonts.Size(11.5, 1.5));
            skinLbl.Foreground = theme.TextPrimaryBrush;
            var skinBtn = new GlassPillButton(WithIcon("\uE790", skinLbl, 14), Loc.Shared.FolderSkinRealBtn, 11, new Thickness(12, 0, 12, 0), height: 34)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            skinBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
            skinBtn.Clicked += async () =>
            {
                string? dir = await AppIconService.PickFolderAsync(_handle);
                if (!string.IsNullOrWhiteSpace(dir))
                    FolderIconSkinService.ApplyFolderSkin(dir, folder.AccentHex);
            };

            var bottomActs = CreateUniformColumnsGrid(1, 2);
            Grid.SetColumn(addItemBtn, 0);
            Grid.SetColumn(skinBtn, 1);
            bottomActs.Children.Add(addItemBtn);
            bottomActs.Children.Add(skinBtn);

            var cardBody = new StackPanel { Spacing = 8 };
            cardBody.Children.Add(topRow);
            cardBody.Children.Add(bottomActs);

            var itemBorder = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1.1),
                BorderBrush = theme.GlassBorderBrush,
                Background = theme.PillBrush,
                Padding = new Thickness(12, 10, 12, 10),
                Child = cardBody
            };
            _foldersListHost.Children.Add(itemBorder);
        }
    }

    private static Grid CreateUniformColumnsGrid(int rows, int cols)
    {
        var g = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        for (int r = 0; r < rows; r++)
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int c = 0; c < cols; c++)
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        return g;
    }

    private static UIElement WithIcon(string glyph, TextBlock lbl, double iconSize = 15)
    {
        var ico = new FontIcon
        {
            FontFamily = new FontFamily("Segoe Fluent Icons"),
            Glyph = glyph,
            FontSize = iconSize,
            VerticalAlignment = VerticalAlignment.Center
        };
        var sp = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        sp.Children.Add(ico);
        sp.Children.Add(lbl);
        return sp;
    }

    private static GlassPillButton MakeIconActionButton(string glyph, string tooltip, Action onClick, GlassTheme theme, bool isDestructive = false)
    {
        var ico = new FontIcon
        {
            FontFamily = new FontFamily("Segoe Fluent Icons"),
            Glyph = glyph,
            FontSize = 16,
            Foreground = isDestructive ? theme.AccentBrush : theme.TextPrimaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var btn = new GlassPillButton(ico, tooltip, 10, width: 36, height: 36, hoverScale: 1.07f, liftY: 0f, autoCapsule: false);
        btn.SetAppearance(isDestructive ? theme.AccentGlowBrush : theme.PillBrush, isDestructive ? theme.AccentBorderBrush : theme.GlassBorderBrush);
        btn.Clicked += onClick;
        return btn;
    }

    private TextBlock CreateCustHeader(string text)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontFamily = AppFonts.Ui,
            FontSize = AppFonts.Size(12, 1.5),
            FontWeight = FontWeights.Normal,
            CharacterSpacing = Loc.Shared.IsArabic ? 0 : 35
        };
        _custHeaders.Add(tb);
        return tb;
    }

    private static TextBox CreateCleanInputBox(string placeholder)
    {
        var box = new TextBox
        {
            PlaceholderText = placeholder,
            FontFamily = AppFonts.Ui,
            FontSize = 12.5,
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            Padding = new Thickness(2, 6, 2, 6),
            VerticalAlignment = VerticalAlignment.Center
        };
        var trans = new SolidColorBrush(Colors.Transparent);
        box.Resources["TextControlBackground"] = trans;
        box.Resources["TextControlBackgroundPointerOver"] = trans;
        box.Resources["TextControlBackgroundFocused"] = trans;
        box.Resources["TextControlBorderBrush"] = trans;
        box.Resources["TextControlBorderBrushPointerOver"] = trans;
        box.Resources["TextControlBorderBrushFocused"] = trans;
        return box;
    }

    private static Border WrapInputFrame(TextBox box) => new()
    {
        CornerRadius = new CornerRadius(14),
        BorderThickness = new Thickness(1.5),
        Padding = new Thickness(10, 2, 10, 2),
        Height = 40,
        Child = box
    };

    private void AddTaskbarPill(Grid host, int row, int col, TaskbarStyleMode mode, string label)
    {
        var txt = CreateCenteredPillLabel(label, useZenDots: false, fontSize: 12);
        var btn = new GlassPillButton(txt, label, 13, new Thickness(10, 0, 10, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        btn.Clicked += () =>
        {
            if (mode == TaskbarStyleMode.Default)
                AppSettings.Current.SyncTaskbarWithTheme = false;
            else if (mode is TaskbarStyleMode.GlassBlur or TaskbarStyleMode.Transparent)
                AppSettings.Current.SyncTaskbarWithTheme = true;
            TaskbarStyleChanged?.Invoke(mode);
            AppSettings.Save();
            ApplyTheme(ThemeManager.Shared.Current, false);
        };
        Grid.SetRow(btn, row); Grid.SetColumn(btn, col);
        _taskbarButtons.Add((mode, btn, txt));
        host.Children.Add(btn);
    }

    private void AddDockPosPill(Grid host, int row, int col, DockPosition pos, string label)
    {
        var txt = CreateCenteredPillLabel(label, useZenDots: false, fontSize: 12);
        var btn = new GlassPillButton(txt, label, 12, new Thickness(8, 0, 8, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        btn.Clicked += () =>
        {
            AppSettings.Current.DockPosition = pos.ToString();
            AppSettings.Current.FloatingDockEnabled = true;
            _floatingDockEnabled = true;
            FloatingDockChanged?.Invoke(true);
            DockConfigChanged?.Invoke();
            AppSettings.Save();
            _gridDesigner?.Rebuild();
            ApplyTheme(ThemeManager.Shared.Current, false);
        };
        Grid.SetRow(btn, row); Grid.SetColumn(btn, col);
        _dockPosButtons.Add((pos, btn, txt));
        host.Children.Add(btn);
    }

    private void AddDockStylePill(Grid host, int row, int col, DockVisualStyle style, string label)
    {
        var txt = CreateCenteredPillLabel(label, useZenDots: false, fontSize: 11.5);
        var btn = new GlassPillButton(txt, label, 12, new Thickness(8, 0, 8, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        btn.Clicked += () =>
        {
            AppSettings.Current.DockVisualStyle = style.ToString();
            AppSettings.Current.FloatingDockEnabled = true;
            _floatingDockEnabled = true;
            FloatingDockChanged?.Invoke(true);
            DockConfigChanged?.Invoke();
            AppSettings.Save();
            _gridDesigner?.Rebuild();
            ApplyTheme(ThemeManager.Shared.Current, false);
        };
        Grid.SetRow(btn, row); Grid.SetColumn(btn, col);
        _dockStyleButtons.Add((style, btn, txt));
        host.Children.Add(btn);
    }

    private void AddDockSizePill(Grid host, int row, int col, float scaleVal, string label)
    {
        var txt = CreateCenteredPillLabel(label, useZenDots: false, fontSize: 12);
        var btn = new GlassPillButton(txt, label, 12, new Thickness(8, 0, 8, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        btn.Clicked += () =>
        {
            AppSettings.Current.DockIconScale = scaleVal;
            AppSettings.Current.FloatingDockEnabled = true;
            _floatingDockEnabled = true;
            FloatingDockChanged?.Invoke(true);
            DockConfigChanged?.Invoke();
            AppSettings.Save();
            ApplyTheme(ThemeManager.Shared.Current, false);
        };
        Grid.SetRow(btn, row); Grid.SetColumn(btn, col);
        _dockSizeButtons.Add((scaleVal, btn, txt));
        host.Children.Add(btn);
    }

    private void AddFolderStylePill(Grid host, int row, int col, FolderStyleKind style, string label)
    {
        var txt = CreateCenteredPillLabel(label, useZenDots: false, fontSize: 12);
        var btn = new GlassPillButton(txt, label, 12, new Thickness(8, 0, 8, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        btn.Clicked += () => { _selectedFolderStyle = style; ApplyTheme(ThemeManager.Shared.Current, false); };
        Grid.SetRow(btn, row); Grid.SetColumn(btn, col);
        _newFolderStyleButtons.Add((style, btn, txt));
        host.Children.Add(btn);
    }

    private void AddFolderAlignPill(Grid host, int row, int col, FolderAnchorEdge edge, string label)
    {
        var txt = CreateCenteredPillLabel(label, useZenDots: false, fontSize: 12);
        var btn = new GlassPillButton(txt, label, 12, new Thickness(8, 0, 8, 0), height: 38)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        btn.Clicked += () =>
        {
            FoldersAlignRequested?.Invoke(edge);
            _gridDesigner?.Rebuild();
        };
        Grid.SetRow(btn, row); Grid.SetColumn(btn, col);
        _folderAlignButtons.Add((edge, btn, txt));
        host.Children.Add(btn);
    }

    private string FormatIdleLabel() =>
        AppSettings.Current.StandByIdleMinutes <= 0
            ? Loc.Shared.StandByIdleOff
            : string.Format(Loc.Shared.StandByIdleMins, AppSettings.Current.StandByIdleMinutes);

    private static string GetFolderStyleName(FolderStyleKind style) => style switch
    {
        FolderStyleKind.AppleGrid => Loc.Shared.FolderStyleApple,
        FolderStyleKind.GlassCard => Loc.Shared.FolderStyleCard,
        FolderStyleKind.NeonOrb => Loc.Shared.FolderStyleOrb,
        _ => Loc.Shared.FolderStyleStrip
    };

    private void ApplyCustomizeLanguage()
    {
        var uiFont = AppFonts.Ui;
        _custHeroTitle.Text = Loc.Shared.CustHeroTitle; _custHeroTitle.FontFamily = uiFont; _custHeroTitle.FontSize = AppFonts.Size(20, 1.5);
        _custHeroSub.Text = Loc.Shared.CustHeroSub; _custHeroSub.FontFamily = uiFont; _custHeroSub.FontSize = AppFonts.Size(13, 1);

        _gridDesignerHdr.Text = Loc.Shared.IsArabic ? "ساحة تصميم سطح المكتب (الشبكة التفاعلية)" : "INTERACTIVE DESKTOP GRID DESIGNER";

        if (_custHeaders.Count >= 8)
        {
            _custHeaders[1].Text = Loc.Shared.PresetsTitle;
            _custHeaders[2].Text = Loc.Shared.TaskbarTitle;
            _custHeaders[3].Text = Loc.Shared.StandByTitle;
            _custHeaders[4].Text = Loc.Shared.DockCustTitle;
            _custHeaders[5].Text = Loc.Shared.DockIconSizeLbl;
            _custHeaders[6].Text = Loc.Shared.DockItemsLbl;
            _custHeaders[7].Text = Loc.Shared.FoldersTitle;
        }
        foreach (var h in _custHeaders)
        {
            h.FontFamily = uiFont;
            h.FontSize = AppFonts.Size(12, 1.5);
            h.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 35;
        }

        string[] sizeLabels = Loc.Shared.IsArabic ? ["صغير", "متوسط", "كبير", "ضخم"] : ["Small", "Medium", "Large", "XL"];
        for (int i = 0; i < Math.Min(4, _dockSizeButtons.Count); i++)
        {
            _dockSizeButtons[i].Txt.Text = sizeLabels[i];
            _dockSizeButtons[i].Txt.FontFamily = uiFont;
        }

        _savePresetTxt.Text = Loc.Shared.SavePresetBtn; _savePresetTxt.FontFamily = uiFont;
        _wpGalleryHdr.Text = Loc.Shared.ThemeWallpapersLbl; _wpGalleryHdr.FontFamily = uiFont;
        _wpGalleryHdr.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 35;
        foreach (var (info, _, lbl) in _wallpaperButtons)
        {
            lbl.Text = Loc.Shared.IsArabic ? info.NameAr : info.NameEn;
            lbl.FontFamily = uiFont;
        }
        _autoWallpaperTxt.Text = Loc.Shared.AutoWallpaperLbl; _autoWallpaperTxt.FontFamily = uiFont;
        _taskbarSyncTxt.Text = Loc.Shared.TaskbarThemeSyncLbl; _taskbarSyncTxt.FontFamily = uiFont;
        _pickWallpaperTxt.Text = Loc.Shared.PickWallpaperBtn; _pickWallpaperTxt.FontFamily = uiFont;
        _restoreWallpaperTxt.Text = Loc.Shared.RestoreWallpaperBtn; _restoreWallpaperTxt.FontFamily = uiFont;
        _presetNameBox.PlaceholderText = Loc.Shared.IsArabic ? "اسم التصميم المخصص لحفظه..." : "Custom design name...";

        string[] tbLabels = [Loc.Shared.TbDefault, Loc.Shared.TbTransparent, Loc.Shared.TbBlur, Loc.Shared.TbAutoHide];
        for (int i = 0; i < Math.Min(4, _taskbarButtons.Count); i++) { _taskbarButtons[i].Txt.Text = tbLabels[i]; _taskbarButtons[i].Txt.FontFamily = uiFont; }

        string[] posLabels = [Loc.Shared.DockPosBottom, Loc.Shared.DockPosTop, Loc.Shared.DockPosLeft, Loc.Shared.DockPosRight, Loc.Shared.DockPosFree];
        for (int i = 0; i < Math.Min(5, _dockPosButtons.Count); i++) { _dockPosButtons[i].Txt.Text = posLabels[i]; _dockPosButtons[i].Txt.FontFamily = uiFont; }

        string[] stLabels = [Loc.Shared.DockStyleCapsule, Loc.Shared.DockStyleApple, Loc.Shared.DockStyleSidebar, Loc.Shared.DockStyleMinimal];
        for (int i = 0; i < Math.Min(4, _dockStyleButtons.Count); i++) { _dockStyleButtons[i].Txt.Text = stLabels[i]; _dockStyleButtons[i].Txt.FontFamily = uiFont; }

        _dockEdgeAutoHideTxt.Text = Loc.Shared.DockAutoHideLbl; _dockEdgeAutoHideTxt.FontFamily = uiFont;
        _dockAddAppTxt.Text = Loc.Shared.DockAddAppBtn; _dockAddAppTxt.FontFamily = uiFont;
        _dockAddFolderTxt.Text = Loc.Shared.DockAddFolderBtn; _dockAddFolderTxt.FontFamily = uiFont;

        string[] flLabels = [Loc.Shared.FolderStyleApple, Loc.Shared.FolderStyleCard, Loc.Shared.FolderStyleOrb, Loc.Shared.FolderStyleStrip];
        for (int i = 0; i < Math.Min(4, _newFolderStyleButtons.Count); i++) { _newFolderStyleButtons[i].Txt.Text = flLabels[i]; _newFolderStyleButtons[i].Txt.FontFamily = uiFont; }
        string[] alLabels = [Loc.Shared.DockPosLeft, Loc.Shared.DockPosRight, Loc.Shared.DockPosTop, Loc.Shared.DockPosBottom];
        for (int i = 0; i < Math.Min(4, _folderAlignButtons.Count); i++) { _folderAlignButtons[i].Txt.Text = alLabels[i]; _folderAlignButtons[i].Txt.FontFamily = uiFont; }
        _createFolderTxt.Text = Loc.Shared.FolderCreateBtn; _createFolderTxt.FontFamily = uiFont;

        _standByNowTxt.Text = Loc.Shared.StandByOpenBtn; _standByNowTxt.FontFamily = uiFont;
        _standByIdleTxt.Text = FormatIdleLabel(); _standByIdleTxt.FontFamily = uiFont;
        _lockSyncNowTxt.Text = Loc.Shared.LockSyncNowBtn; _lockSyncNowTxt.FontFamily = uiFont;
        _lockSyncAutoTxt.Text = Loc.Shared.LockSyncAutoBtn; _lockSyncAutoTxt.FontFamily = uiFont;

        RebuildSavedPresetsList();
        RebuildDockItemsList();
        RebuildSmartFoldersList();
        _gridDesigner?.Rebuild();
    }

    private void ApplyCustomizeTheme(GlassTheme theme)
    {
        _widgetsLocked = AppSettings.Current.WidgetsLocked;
        foreach (var c in _custCards) c.ApplyTheme(theme);
        foreach (var h in _custHeaders) h.Foreground = theme.TextMutedBrush;
        _custHeroTitle.Foreground = theme.TextPrimaryBrush;
        _custHeroSub.Foreground = theme.TextSecondaryBrush;
        _gridDesigner?.ApplyTheme(theme);

        _savePresetBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush); _savePresetTxt.Foreground = theme.WhiteBrush;
        _wpGalleryHdr.Foreground = theme.TextMutedBrush;
        string curWp = AppSettings.Current.CurrentWallpaperPath;
        foreach (var (info, btn, lbl) in _wallpaperButtons)
        {
            bool active = string.Equals(curWp, DesktopPresetService.GetBuiltInWallpaperPath(info.FileName), StringComparison.OrdinalIgnoreCase);
            StyleToggle(btn, lbl, active, theme);
        }
        StyleToggle(_autoWallpaperBtn, _autoWallpaperTxt, AppSettings.Current.AutoWallpaperWithTheme, theme);
        _pickWallpaperBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush); _pickWallpaperTxt.Foreground = theme.TextPrimaryBrush;
        _restoreWallpaperBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush); _restoreWallpaperTxt.Foreground = theme.TextSecondaryBrush;

        StyleInputBox(_presetNameFrame, _presetNameBox, theme);
        StyleInputBox(_newFolderNameFrame, _newFolderNameBox, theme);

        Enum.TryParse<TaskbarStyleMode>(AppSettings.Current.TaskbarStyle, out var curTb);
        foreach (var (m, btn, txt) in _taskbarButtons) StyleToggle(btn, txt, m == curTb, theme);
        StyleToggle(_taskbarSyncBtn, _taskbarSyncTxt, AppSettings.Current.SyncTaskbarWithTheme, theme);

        Enum.TryParse<DockPosition>(AppSettings.Current.DockPosition, out var curPos);
        foreach (var (p, btn, txt) in _dockPosButtons) StyleToggle(btn, txt, p == curPos, theme);

        Enum.TryParse<DockVisualStyle>(AppSettings.Current.DockVisualStyle, out var curSt);
        foreach (var (s, btn, txt) in _dockStyleButtons) StyleToggle(btn, txt, s == curSt, theme);

        foreach (var (sc, btn, txt) in _dockSizeButtons)
            StyleToggle(btn, txt, Math.Abs(AppSettings.Current.DockIconScale - sc) < 0.08f, theme);

        StyleToggle(_dockEdgeAutoHideBtn, _dockEdgeAutoHideTxt, AppSettings.Current.DockAutoHide, theme);
        _dockAddAppBtn.SetAppearance(theme.AccentGlowBrush, theme.AccentBorderBrush); _dockAddAppTxt.Foreground = theme.AccentBrush;
        _dockAddFolderBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush); _dockAddFolderTxt.Foreground = theme.TextPrimaryBrush;

        foreach (var (fs, btn, txt) in _newFolderStyleButtons) StyleToggle(btn, txt, fs == _selectedFolderStyle, theme);
        foreach (var (hex, sw) in _newFolderAccentBtns)
        {
            bool sel = string.Equals(hex, _selectedFolderAccent, StringComparison.OrdinalIgnoreCase);
            sw.SetAppearance(theme.PillBrush, sel ? theme.AccentBorderBrush : theme.GlassBorderBrush);
        }
        _createFolderBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush); _createFolderTxt.Foreground = theme.WhiteBrush;
        foreach (var (_, btn, txt) in _folderAlignButtons)
        {
            btn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
            txt.Foreground = theme.TextPrimaryBrush;
        }

        _standByNowBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush); _standByNowTxt.Foreground = theme.WhiteBrush;
        StyleToggle(_standByIdleBtn, _standByIdleTxt, AppSettings.Current.StandByIdleMinutes > 0, theme);
        _lockSyncNowBtn.SetAppearance(theme.AccentGlowBrush, theme.AccentBorderBrush); _lockSyncNowTxt.Foreground = theme.AccentBrush;
        StyleToggle(_lockSyncAutoBtn, _lockSyncAutoTxt, AppSettings.Current.AutoSyncLockScreen, theme);

        RebuildSavedPresetsList();
        RebuildDockItemsList();
        RebuildSmartFoldersList();
    }

    private static void StyleInputBox(Border frame, TextBox box, GlassTheme theme)
    {
        frame.Background = theme.PillBrush;
        frame.BorderBrush = theme.GlassBorderBrush;
        box.RequestedTheme = theme.ElementTheme;
        box.Foreground = theme.TextPrimaryBrush;
        box.PlaceholderForeground = theme.TextSecondaryBrush;
        box.Resources["TextControlForeground"] = theme.TextPrimaryBrush;
        box.Resources["TextControlForegroundPointerOver"] = theme.TextPrimaryBrush;
        box.Resources["TextControlForegroundFocused"] = theme.TextPrimaryBrush;
        box.Resources["TextControlPlaceholderForeground"] = theme.TextSecondaryBrush;
        box.Resources["TextControlPlaceholderForegroundPointerOver"] = theme.TextSecondaryBrush;
        box.Resources["TextControlPlaceholderForegroundFocused"] = theme.TextMutedBrush;
    }
}
