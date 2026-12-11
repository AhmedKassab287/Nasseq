using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using WinUI.Theming;

namespace WinUI.Core;

internal enum ClockStyleKind
{
    ZenDisplay,
    SplitMatrix,
    MinimalNeon
}

internal enum KeybindAction
{
    MicMute,
    SpeakerMute,
    MediaPlayPause,
    MediaNext,
    MediaPrev,
    VideoSeekForward,
    VideoSeekBackward,
    VideoFullscreen,
    VolumeUp,
    VolumeDown,
    MediaSwitcher,
    ToggleAllWidgets,
    CleanDesktop,
    StandByMode,
    ToggleClock,
    ToggleCpu,
    ToggleRam,
    ToggleBattery,
    ToggleStorage,
    ToggleMedia,
    ToggleWeather,
    ToggleNetwork,
    ToggleQuickControl,
    ToggleFocusTimer,
    ToggleClipboard,
    ToggleMiniPill
}

internal sealed class KeybindConfig
{
    public uint VirtualKey { get; set; }
    public bool Ctrl { get; set; }
    public bool Shift { get; set; }
    public bool Alt { get; set; }

    public bool IsEmpty => VirtualKey == 0;

    public string FormatDisplay()
    {
        if (IsEmpty)
            return Loc.Shared.KeybindNotSet;

        var sb = new StringBuilder();
        if (Ctrl) sb.Append("Ctrl + ");
        if (Alt) sb.Append("Alt + ");
        if (Shift) sb.Append("Shift + ");
        sb.Append(FormatVirtualKey(VirtualKey));
        return sb.ToString();
    }

    public static string FormatVirtualKey(uint vk) => vk switch
    {
        0x01 => "Mouse Left",
        0x02 => "Mouse Right",
        0x04 => "Mouse Mid",
        0x05 => "Mouse4",
        0x06 => "Mouse5",
        0x20 => "Space",
        0x09 => "Tab",
        0x0D => "Enter",
        0x1B => "Esc",
        0x13 => "Pause",
        0x2D => "Insert",
        0x2E => "Delete",
        0x24 => "Home",
        0x23 => "End",
        0x21 => "PgUp",
        0x22 => "PgDn",
        0x26 => "Up",
        0x28 => "Down",
        0x25 => "Left",
        0x27 => "Right",
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x60 and <= 0x69 => $"Num{vk - 0x60}",
        0xC0 => "`",
        0xBD => "-",
        0xBB => "=",
        0xDB => "[",
        0xDD => "]",
        0xDC => "\\",
        0xBA => ";",
        0xDE => "'",
        0xBC => ",",
        0xBE => ".",
        0xBF => "/",
        _ => $"Key(0x{vk:X2})"
    };
}

internal enum DockPosition
{
    Bottom,
    Top,
    Left,
    Right,
    Free
}

internal enum DockVisualStyle
{
    FloatingCapsule,
    AppleDock,
    SidebarNav,
    MinimalRail
}

internal enum TaskbarStyleMode
{
    Default,
    Transparent,
    GlassBlur,
    AutoHide
}

internal enum FolderStyleKind
{
    AppleGrid,
    GlassCard,
    NeonOrb,
    MinimalStrip
}

internal sealed class DockAppEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string ProcessHint { get; set; } = string.Empty;
    public string Glyph { get; set; } = "\uE8B7";
}

internal sealed class SmartFolderItem
{
    public string Label { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
}

internal sealed class SmartFolderConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "Apps";
    public FolderStyleKind Style { get; set; } = FolderStyleKind.AppleGrid;
    public string AccentHex { get; set; } = "#38BDF8";
    public bool PinnedOnDesktop { get; set; } = true;
    public int X { get; set; } = -1;
    public int Y { get; set; } = -1;
    public List<SmartFolderItem> Items { get; set; } = [];
}

internal sealed class CustomDesktopPreset
{
    public string Name { get; set; } = "Custom";
    public string Theme { get; set; } = "ObsidianRed";
    public string? CustomAccentHex { get; set; }
    public float GlassOpacity { get; set; } = 0.30f;
    public string WallpaperPath { get; set; } = string.Empty;
    public string TaskbarStyle { get; set; } = "Default";
    public bool SyncTaskbarWithTheme { get; set; } = true;
    public bool AutoWallpaperWithTheme { get; set; } = true;
    public bool DockEnabled { get; set; }
    public string DockPosition { get; set; } = "Bottom";
    public string DockStyle { get; set; } = "FloatingCapsule";
    public Dictionary<string, DesktopWidgetPlacement> DesktopWidgets { get; set; } = new();
}

internal sealed class DesktopWidgetPlacement
{
    public bool Enabled { get; set; }
    public int X { get; set; } = -1;
    public int Y { get; set; } = -1;
}

internal sealed class AppSettingsData
{
    public string Language { get; set; } = "English";
    public string Theme { get; set; } = "ObsidianRed";
    public string? CustomAccentHex { get; set; }
    public float GlassOpacity { get; set; } = 0.28f;
    public string ClockStyle { get; set; } = "ZenDisplay";
    public bool FloatingDockEnabled { get; set; }
    public string DockPosition { get; set; } = "Bottom";
    public string DockVisualStyle { get; set; } = "FloatingCapsule";
    public bool DockAutoHide { get; set; }
    public float DockIconScale { get; set; } = 1.0f;
    public int DockFreeX { get; set; } = -1;
    public int DockFreeY { get; set; } = -1;
    public string TaskbarStyle { get; set; } = "Default";
    public bool SyncTaskbarWithTheme { get; set; } = true;
    public bool AutoWallpaperWithTheme { get; set; } = true;
    public int StandByIdleMinutes { get; set; }
    public bool AutoSyncLockScreen { get; set; }
    public string OriginalWallpaperPath { get; set; } = string.Empty;
    public string CurrentWallpaperPath { get; set; } = string.Empty;
    public bool ShortcutEnabled { get; set; } = true;
    public bool UiSoundsEnabled { get; set; } = true;
    public bool WidgetsLocked { get; set; } = true;
    public bool DesktopContextMenuEnabled { get; set; } = true;
    public string UpdateSource { get; set; } = "GitHub";
    public string GitHubRepo { get; set; } = "AhmedKassab287/Nasseq";
    public string MicrosoftStoreId { get; set; } = string.Empty;
    public bool AutoCheckUpdates { get; set; } = true;
    public List<string> HiddenWorkspaceWidgets { get; set; } = [];
    public Dictionary<string, DesktopWidgetPlacement> DesktopWidgets { get; set; } = new();
    public Dictionary<string, KeybindConfig> Keybinds { get; set; } = CreateDefaultKeybinds();
    public List<DockAppEntry> DockApps { get; set; } = CreateDefaultDockApps();
    public List<SmartFolderConfig> SmartFolders { get; set; } = CreateDefaultFolders();
    public List<CustomDesktopPreset> SavedPresets { get; set; } = [];

    public static List<DockAppEntry> CreateDefaultDockApps() =>
    [
        new() { Name = "Explorer", Target = "explorer.exe", ProcessHint = "explorer", Glyph = "\uE8B7" },
        new() { Name = "Terminal", Target = "wt.exe", ProcessHint = "WindowsTerminal", Glyph = "\uE756" },
        new() { Name = "Browser", Target = "https://www.google.com", ProcessHint = "brave|chrome|msedge|firefox", Glyph = "\uE774" },
        new() { Name = "Settings", Target = "ms-settings:", ProcessHint = "SystemSettings", Glyph = "\uE713" },
        new() { Name = "Task Manager", Target = "taskmgr.exe", ProcessHint = "Taskmgr", Glyph = "\uE9D9" },
        new() { Name = "Calculator", Target = "calc.exe", ProcessHint = "CalculatorApp", Glyph = "\uE8EF" }
    ];

    public static List<SmartFolderConfig> CreateDefaultFolders() =>
    [
        new()
        {
            Name = "Essentials",
            Style = FolderStyleKind.AppleGrid,
            AccentHex = "#38BDF8",
            PinnedOnDesktop = false,
            Items =
            [
                new() { Label = "Explorer", Target = "explorer.exe" },
                new() { Label = "Terminal", Target = "wt.exe" },
                new() { Label = "Calculator", Target = "calc.exe" },
                new() { Label = "Notepad", Target = "notepad.exe" }
            ]
        }
    ];

    public static Dictionary<string, KeybindConfig> CreateDefaultKeybinds() => new()
    {
        [nameof(KeybindAction.MicMute)] = new KeybindConfig { VirtualKey = 0x4D, Ctrl = true, Shift = true },
        [nameof(KeybindAction.SpeakerMute)] = new KeybindConfig { VirtualKey = 0x56, Ctrl = true, Shift = true },
        [nameof(KeybindAction.MediaPlayPause)] = new KeybindConfig { VirtualKey = 0x50, Ctrl = true, Shift = true },
        [nameof(KeybindAction.MediaNext)] = new KeybindConfig { VirtualKey = 0x27, Ctrl = true }, // Ctrl + Right
        [nameof(KeybindAction.MediaPrev)] = new KeybindConfig { VirtualKey = 0x25, Ctrl = true }, // Ctrl + Left
        [nameof(KeybindAction.VideoSeekForward)] = new KeybindConfig { VirtualKey = 0x27, Ctrl = true, Shift = true }, // Ctrl + Shift + Right
        [nameof(KeybindAction.VideoSeekBackward)] = new KeybindConfig { VirtualKey = 0x25, Ctrl = true, Shift = true }, // Ctrl + Shift + Left
        [nameof(KeybindAction.VideoFullscreen)] = new KeybindConfig { VirtualKey = 0x46, Ctrl = true, Alt = true }, // Ctrl + Alt + F
        [nameof(KeybindAction.VolumeUp)] = new KeybindConfig { VirtualKey = 0x26, Ctrl = true, Shift = true }, // Ctrl + Shift + Up
        [nameof(KeybindAction.VolumeDown)] = new KeybindConfig { VirtualKey = 0x28, Ctrl = true, Shift = true }, // Ctrl + Shift + Down
        [nameof(KeybindAction.MediaSwitcher)] = new KeybindConfig { VirtualKey = 0x53, Ctrl = true, Shift = true },
        [nameof(KeybindAction.ToggleAllWidgets)] = new KeybindConfig { VirtualKey = 0x57, Ctrl = true, Alt = true },
        [nameof(KeybindAction.StandByMode)] = new KeybindConfig { VirtualKey = 0x4C, Ctrl = true, Alt = true } // Ctrl + Alt + L
    };
}

internal static class AppSettings
{
    private static readonly string LocalApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string SettingsDir = Path.Combine(LocalApp, "Nasseq");
    private static readonly string LegacySettingsPath = Path.Combine(LocalApp, "AuraGlass", "settings.json");
    private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

    public static AppSettingsData Current { get; private set; } = new();

    public static AppSettingsData Load()
    {
        try
        {
            string? pathToRead = File.Exists(SettingsPath)
                ? SettingsPath
                : (File.Exists(LegacySettingsPath) ? LegacySettingsPath : null);

            if (pathToRead is not null)
            {
                string json = File.ReadAllText(pathToRead);
                Current = JsonSerializer.Deserialize<AppSettingsData>(json) ?? new AppSettingsData();
                Current.HiddenWorkspaceWidgets ??= [];
                Current.DesktopWidgets ??= new();
                Current.DockApps ??= AppSettingsData.CreateDefaultDockApps();
                if (Current.DockApps.Count == 0) Current.DockApps = AppSettingsData.CreateDefaultDockApps();
                Current.SmartFolders ??= AppSettingsData.CreateDefaultFolders();
                Current.SavedPresets ??= [];
                Current.Keybinds ??= AppSettingsData.CreateDefaultKeybinds();
                if (Current.Keybinds.Count == 0)
                    Current.Keybinds = AppSettingsData.CreateDefaultKeybinds();
                else
                {
                    foreach (var kv in AppSettingsData.CreateDefaultKeybinds())
                        Current.Keybinds.TryAdd(kv.Key, kv.Value);
                }
                if (string.IsNullOrWhiteSpace(Current.GitHubRepo) ||
                    Current.GitHubRepo.Contains("akass/", StringComparison.OrdinalIgnoreCase) ||
                    Current.GitHubRepo.Equals("AhmedKassab287/nasseq", StringComparison.Ordinal) ||
                    Current.GitHubRepo.Contains("owner/repo", StringComparison.OrdinalIgnoreCase))
                {
                    Current.GitHubRepo = "AhmedKassab287/Nasseq";
                }
                return Current;
            }
        }
        catch
        {
            // Ignore malformed or locked settings file.
        }
        Current = new AppSettingsData();
        return Current;
    }

    public static void Save()
    {
        try
        {
            Current.Language = Loc.Shared.Current.ToString();
            Current.Theme = ThemeManager.Shared.BaseThemeId.ToString();
            Current.GlassOpacity = ThemeManager.Shared.GlassOpacity;
            Current.CustomAccentHex = ThemeManager.Shared.CustomAccentHex;
            Current.UiSoundsEnabled = SoundService.Enabled;

            Directory.CreateDirectory(SettingsDir);
            string tmpPath = SettingsPath + ".tmp";
            File.WriteAllText(tmpPath, JsonSerializer.Serialize(Current));
            File.Move(tmpPath, SettingsPath, overwrite: true);
        }
        catch
        {
            // Non-fatal persistence error.
        }
    }

    public static void ResetToDefaults()
    {
        Current = new AppSettingsData();
        try
        {
            Directory.CreateDirectory(SettingsDir);
            string tmpPath = SettingsPath + ".tmp";
            File.WriteAllText(tmpPath, JsonSerializer.Serialize(Current));
            File.Move(tmpPath, SettingsPath, overwrite: true);
        }
        catch { }
    }

    public static void Save(AppLanguage language, GlassThemeId theme)
    {
        Loc.Shared.SetLanguage(language);
        ThemeManager.Shared.SetTheme(theme);
        Save();
    }
}
