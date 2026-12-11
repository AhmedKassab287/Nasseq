using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using WinUI.Theming;
using WinUI.Widgets;
using WinUI.Windows;

namespace WinUI.Core;

internal enum BuiltInPresetKind
{
    ObsidianCrimson,
    AppleFrosted,
    ArcticFlow,
    MinimalGlass
}

internal sealed record ThemeWallpaperInfo(
    string FileName,
    GlassThemeId ThemeId,
    string NameAr,
    string NameEn,
    string HexA,
    string HexB);

/// <summary>
/// Manages Desktop Wallpapers per Glass Theme, custom saved presets, and curated desktop arrangements.
/// </summary>
internal static class DesktopPresetService
{
    private static readonly string WallpapersDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Nasseq", "Wallpapers");

    public static IReadOnlyList<ThemeWallpaperInfo> BuiltInWallpapers { get; } =
    [
        new("obsidian-crimson.png", GlassThemeId.ObsidianRed, "أوبسيديان الأحمر", "Obsidian Crimson", "#120B18", "#FF3B4E"),
        new("obsidian-velvet.png", GlassThemeId.ObsidianRed, "نيبولا بنفسجي", "Obsidian Violet", "#120E24", "#A855F7"),
        new("arctic-flow.png", GlassThemeId.ArcticCyan, "أركتيك السماوي", "Arctic Cyan", "#08182C", "#38BDF8"),
        new("arctic-aurora.png", GlassThemeId.ArcticCyan, "أورورا الجليدي", "Arctic Aurora", "#071E26", "#10B981"),
        new("apple-frosted.png", GlassThemeId.FrostedAlabaster, "ألاباستر الضبابي", "Alabaster Frosted", "#DCE6F5", "#60A5FA"),
        new("alabaster-mist.png", GlassThemeId.FrostedAlabaster, "لؤلؤي وردي", "Alabaster Rose", "#EFE5F5", "#EC4899")
    ];

    public static string GetBuiltInWallpaperPath(string fileName) => Path.Combine(WallpapersDir, fileName);

    public static void ApplyThemeDefaultWallpaper(GlassThemeId themeId)
    {
        EnsureBuiltInWallpapers();
        string file = themeId switch
        {
            GlassThemeId.ArcticCyan => "arctic-flow.png",
            GlassThemeId.FrostedAlabaster => "apple-frosted.png",
            _ => "obsidian-crimson.png"
        };
        SetWallpaper(GetBuiltInWallpaperPath(file));
    }

    public static string GetCurrentWindowsWallpaper()
    {
        try
        {
            var sb = new StringBuilder(512);
            if (NativeMethods.SystemParametersInfoGet(0x0073 /* SPI_GETDESKWALLPAPER */, (uint)sb.Capacity, sb, 0))
                return sb.ToString();
        }
        catch { }
        return string.Empty;
    }

    public static void CaptureOriginalWallpaperIfEmpty()
    {
        if (!string.IsNullOrWhiteSpace(AppSettings.Current.OriginalWallpaperPath))
            return;

        string current = GetCurrentWindowsWallpaper();
        if (!string.IsNullOrWhiteSpace(current) && File.Exists(current))
        {
            AppSettings.Current.OriginalWallpaperPath = current;
            AppSettings.Save();
        }
    }

    public static bool SetWallpaper(string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            return false;

        CaptureOriginalWallpaperIfEmpty();
        bool ok = NativeMethods.SystemParametersInfo(0x0014 /* SPI_SETDESKWALLPAPER */, 0, imagePath, 0x01 | 0x02 /* UPDATEINIFILE | SENDCHANGE */);
        if (ok)
        {
            AppSettings.Current.CurrentWallpaperPath = imagePath;
            AppSettings.Save();
        }
        return ok;
    }

    public static bool RestoreOriginalWallpaper()
    {
        string orig = AppSettings.Current.OriginalWallpaperPath;
        if (string.IsNullOrWhiteSpace(orig) || !File.Exists(orig))
            return false;

        bool ok = NativeMethods.SystemParametersInfo(0x0014, 0, orig, 0x01 | 0x02);
        if (ok)
        {
            AppSettings.Current.CurrentWallpaperPath = orig;
            AppSettings.Save();
        }
        return ok;
    }

    public static void ApplyBuiltInPreset(
        BuiltInPresetKind kind,
        DesktopWidgetManager widgetMgr,
        FloatingDockWindow dock,
        TaskbarService taskbar,
        SmartFolderManager folderMgr,
        Action<bool> syncDockToggle)
    {
        EnsureBuiltInWallpapers();

        switch (kind)
        {
            case BuiltInPresetKind.AppleFrosted:
                ThemeManager.Shared.SetTheme(GlassThemeId.FrostedAlabaster);
                ThemeManager.Shared.SetCustomAccent(null);
                ThemeManager.Shared.SetGlassOpacity(0.28f);
                AppSettings.Current.ClockStyle = ClockStyleKind.ZenDisplay.ToString();
                AppSettings.Current.DockPosition = DockPosition.Bottom.ToString();
                AppSettings.Current.DockVisualStyle = DockVisualStyle.AppleDock.ToString();
                AppSettings.Current.FloatingDockEnabled = true;
                taskbar.ApplyMode(TaskbarStyleMode.Transparent);
                SetWallpaper(Path.Combine(WallpapersDir, "apple-frosted.png"));
                EnablePresetWidgets(widgetMgr, WidgetId.Clock, WidgetId.Weather, WidgetId.Media, WidgetId.FocusTimer);
                if (AppSettings.Current.SmartFolders.Count > 0)
                {
                    AppSettings.Current.SmartFolders[0].X = -1;
                    AppSettings.Current.SmartFolders[0].Y = -1;
                    folderMgr.SetFolderPinned(AppSettings.Current.SmartFolders[0].Id, true);
                }
                break;

            case BuiltInPresetKind.ArcticFlow:
                ThemeManager.Shared.SetTheme(GlassThemeId.ArcticCyan);
                ThemeManager.Shared.SetCustomAccent("#38BDF8");
                ThemeManager.Shared.SetGlassOpacity(0.26f);
                AppSettings.Current.ClockStyle = ClockStyleKind.SplitMatrix.ToString();
                AppSettings.Current.DockPosition = DockPosition.Left.ToString();
                AppSettings.Current.DockVisualStyle = DockVisualStyle.SidebarNav.ToString();
                AppSettings.Current.FloatingDockEnabled = true;
                taskbar.ApplyMode(TaskbarStyleMode.GlassBlur);
                SetWallpaper(Path.Combine(WallpapersDir, "arctic-flow.png"));
                EnablePresetWidgets(widgetMgr, WidgetId.Clock, WidgetId.Cpu, WidgetId.Ram, WidgetId.Network, WidgetId.Storage);
                break;

            case BuiltInPresetKind.MinimalGlass:
                ThemeManager.Shared.SetTheme(GlassThemeId.ObsidianRed);
                ThemeManager.Shared.SetCustomAccent("#A855F7");
                ThemeManager.Shared.SetGlassOpacity(0.22f);
                AppSettings.Current.ClockStyle = ClockStyleKind.MinimalNeon.ToString();
                AppSettings.Current.DockPosition = DockPosition.Top.ToString();
                AppSettings.Current.DockVisualStyle = DockVisualStyle.MinimalRail.ToString();
                AppSettings.Current.FloatingDockEnabled = true;
                taskbar.ApplyMode(TaskbarStyleMode.Transparent);
                SetWallpaper(Path.Combine(WallpapersDir, "minimal-glass.png"));
                EnablePresetWidgets(widgetMgr, WidgetId.MiniPill, WidgetId.QuickControl);
                break;

            default: // ObsidianCrimson
                ThemeManager.Shared.SetTheme(GlassThemeId.ObsidianRed);
                ThemeManager.Shared.SetCustomAccent(null);
                ThemeManager.Shared.SetGlassOpacity(0.30f);
                AppSettings.Current.ClockStyle = ClockStyleKind.ZenDisplay.ToString();
                AppSettings.Current.DockPosition = DockPosition.Bottom.ToString();
                AppSettings.Current.DockVisualStyle = DockVisualStyle.FloatingCapsule.ToString();
                AppSettings.Current.FloatingDockEnabled = true;
                taskbar.ApplyMode(TaskbarStyleMode.GlassBlur);
                SetWallpaper(Path.Combine(WallpapersDir, "obsidian-crimson.png"));
                widgetMgr.SetupDesktopAll();
                break;
        }

        dock.SetEnabled(AppSettings.Current.FloatingDockEnabled);
        syncDockToggle(AppSettings.Current.FloatingDockEnabled);
        AppSettings.Save();
    }

    public static CustomDesktopPreset SaveCurrentAsPreset(string name)
    {
        var copyWidgets = new Dictionary<string, DesktopWidgetPlacement>();
        foreach (var (k, v) in AppSettings.Current.DesktopWidgets)
            copyWidgets[k] = new DesktopWidgetPlacement { Enabled = v.Enabled, X = v.X, Y = v.Y };

        var preset = new CustomDesktopPreset
        {
            Name = name,
            Theme = ThemeManager.Shared.BaseThemeId.ToString(),
            CustomAccentHex = ThemeManager.Shared.CustomAccentHex,
            GlassOpacity = ThemeManager.Shared.GlassOpacity,
            WallpaperPath = GetCurrentWindowsWallpaper(),
            TaskbarStyle = AppSettings.Current.TaskbarStyle,
            DockEnabled = AppSettings.Current.FloatingDockEnabled,
            DockPosition = AppSettings.Current.DockPosition,
            DockStyle = AppSettings.Current.DockVisualStyle,
            DesktopWidgets = copyWidgets
        };

        AppSettings.Current.SavedPresets.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        AppSettings.Current.SavedPresets.Add(preset);
        AppSettings.Save();
        return preset;
    }

    public static void ApplyCustomPreset(
        CustomDesktopPreset preset,
        DesktopWidgetManager widgetMgr,
        FloatingDockWindow dock,
        TaskbarService taskbar,
        Action<bool> syncDockToggle)
    {
        if (Enum.TryParse<GlassThemeId>(preset.Theme, out var tid))
            ThemeManager.Shared.SetTheme(tid);
        ThemeManager.Shared.SetCustomAccent(preset.CustomAccentHex);
        ThemeManager.Shared.SetGlassOpacity(preset.GlassOpacity);

        if (!string.IsNullOrWhiteSpace(preset.WallpaperPath) && File.Exists(preset.WallpaperPath))
            SetWallpaper(preset.WallpaperPath);

        if (Enum.TryParse<TaskbarStyleMode>(preset.TaskbarStyle, out var tbMode))
            taskbar.ApplyMode(tbMode);

        AppSettings.Current.DockPosition = preset.DockPosition;
        AppSettings.Current.DockVisualStyle = preset.DockStyle;
        AppSettings.Current.FloatingDockEnabled = preset.DockEnabled;
        dock.SetEnabled(preset.DockEnabled);
        syncDockToggle(preset.DockEnabled);

        widgetMgr.ClearAllDesktopWidgets();
        foreach (var (k, v) in preset.DesktopWidgets)
        {
            if (v.Enabled && Enum.TryParse<WidgetId>(k, out var wid))
            {
                AppSettings.Current.DesktopWidgets[k] = new DesktopWidgetPlacement { Enabled = true, X = v.X, Y = v.Y };
                widgetMgr.SetWidgetEnabled(wid, true);
            }
        }
        AppSettings.Save();
    }

    private static void EnablePresetWidgets(DesktopWidgetManager mgr, params WidgetId[] ids)
    {
        mgr.ClearAllDesktopWidgets();
        var layout = DesktopWidgetManager.ArrangeSubsetCollisionFree(ids, AppSettings.Current.DockPosition);
        foreach (WidgetId id in ids)
        {
            var pos = layout.TryGetValue(id, out var p) ? p : DesktopWidgetManager.GetOrganizedSlot(id);
            AppSettings.Current.DesktopWidgets[id.ToString()] = new DesktopWidgetPlacement
            {
                Enabled = true,
                X = pos.X,
                Y = pos.Y
            };
            mgr.SetWidgetEnabled(id, true);
        }
    }

    public static void EnsureBuiltInWallpapers()
    {
        Directory.CreateDirectory(WallpapersDir);
        GenerateIfMissing("obsidian-crimson.png", Color.FromArgb(14, 12, 22), Color.FromArgb(24, 14, 28), Color.FromArgb(145, 255, 55, 85), Color.FromArgb(115, 142, 68, 225));
        GenerateIfMissing("obsidian-velvet.png", Color.FromArgb(14, 12, 28), Color.FromArgb(26, 16, 44), Color.FromArgb(140, 168, 85, 247), Color.FromArgb(110, 236, 72, 153));
        GenerateIfMissing("arctic-flow.png", Color.FromArgb(8, 22, 38), Color.FromArgb(14, 34, 58), Color.FromArgb(135, 42, 188, 250), Color.FromArgb(105, 86, 120, 250));
        GenerateIfMissing("arctic-aurora.png", Color.FromArgb(7, 24, 34), Color.FromArgb(10, 38, 44), Color.FromArgb(130, 16, 185, 129), Color.FromArgb(110, 56, 189, 248));
        GenerateIfMissing("apple-frosted.png", Color.FromArgb(206, 214, 232), Color.FromArgb(228, 220, 236), Color.FromArgb(135, 130, 185, 255), Color.FromArgb(120, 240, 165, 200));
        GenerateIfMissing("alabaster-mist.png", Color.FromArgb(228, 222, 238), Color.FromArgb(240, 234, 245), Color.FromArgb(130, 236, 72, 153), Color.FromArgb(115, 139, 92, 246));
        GenerateIfMissing("minimal-glass.png", Color.FromArgb(18, 20, 26), Color.FromArgb(28, 32, 42), Color.FromArgb(90, 120, 110, 215), Color.FromArgb(70, 68, 86, 125));
    }

    private static void GenerateIfMissing(string fileName, Color bgA, Color bgB, Color orb1, Color orb2)
    {
        string path = Path.Combine(WallpapersDir, fileName);
        if (File.Exists(path))
            return;

        try
        {
            const int w = 1920;
            const int h = 1080;
            using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var bgBrush = new LinearGradientBrush(new Point(0, 0), new Point(w, h), bgA, bgB);
            g.FillRectangle(bgBrush, 0, 0, w, h);

            DrawSoftOrb(g, 380, 260, 560, orb1);
            DrawSoftOrb(g, 1480, 760, 640, orb2);
            DrawSoftOrb(g, 1120, 240, 420, Color.FromArgb(orb1.A / 2, orb2.R, orb2.G, orb2.B));

            bmp.Save(path, ImageFormat.Png);
        }
        catch { }
    }

    private static void DrawSoftOrb(Graphics g, int cx, int cy, int radius, Color center)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(cx - radius, cy - radius, radius * 2, radius * 2);
        using var pgb = new PathGradientBrush(path)
        {
            CenterColor = center,
            SurroundColors = [Color.FromArgb(0, center.R, center.G, center.B)]
        };
        g.FillEllipse(pgb, cx - radius, cy - radius, radius * 2, radius * 2);
    }
}
