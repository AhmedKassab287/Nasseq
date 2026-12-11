using System;
using System.Globalization;
using Windows.UI;

namespace WinUI.Theming;

internal sealed class ThemeManager
{
    public static ThemeManager Shared { get; } = new();

    public GlassThemeId BaseThemeId { get; private set; } = GlassThemeId.ObsidianRed;
    public float GlassOpacity { get; private set; } = 0.28f;
    public string? CustomAccentHex { get; private set; }
    public GlassTheme Current { get; private set; } = GlassTheme.ObsidianRed;

    public event Action<GlassTheme>? ThemeChanged;

    public void SetTheme(GlassThemeId id)
    {
        BaseThemeId = id;
        RebuildAndNotify();
    }

    public void SetGlassOpacity(float opacity)
    {
        GlassOpacity = Math.Clamp(opacity, 0.08f, 0.72f);
        RebuildAndNotify();
    }

    public void SetCustomAccent(string? hex)
    {
        CustomAccentHex = hex;
        RebuildAndNotify();
    }

    public void ApplyLoaded(GlassThemeId id, float opacity, string? accentHex)
    {
        BaseThemeId = id;
        GlassOpacity = Math.Clamp(opacity, 0.08f, 0.72f);
        CustomAccentHex = accentHex;
        Current = BuildEffectiveTheme();
    }

    public void CycleNext()
    {
        GlassThemeId next = BaseThemeId switch
        {
            GlassThemeId.ObsidianRed => GlassThemeId.ArcticCyan,
            GlassThemeId.ArcticCyan => GlassThemeId.FrostedAlabaster,
            _ => GlassThemeId.ObsidianRed
        };
        SetTheme(next);
    }

    private void RebuildAndNotify()
    {
        Current = BuildEffectiveTheme();
        ThemeChanged?.Invoke(Current);
    }

    private GlassTheme BuildEffectiveTheme()
    {
        GlassTheme baseTheme = GlassTheme.GetBase(BaseThemeId);
        Color? custom = ParseHex(CustomAccentHex);
        return baseTheme.Customize(GlassOpacity, custom);
    }

    public static Color? ParseHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return null;

        string clean = hex.Trim().TrimStart('#');
        if (clean.Length == 6 && uint.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
        {
            return Color.FromArgb(255, (byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));
        }
        return null;
    }
}
