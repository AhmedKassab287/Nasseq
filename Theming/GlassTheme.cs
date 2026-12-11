using System;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace WinUI.Theming;

internal static class AppFonts
{
    [DllImport("gdi32.dll", EntryPoint = "AddFontResourceExW", CharSet = CharSet.Unicode)]
    private static extern int AddFontResourceEx(string name, uint fl, nint res);

    public static FontFamily ZenDots { get; } = CreateFont("ZenDots-Regular.ttf", "Zen Dots");
    public static FontFamily Changa { get; } = CreateChangaFont();
    public static FontFamily Ui => Core.Loc.Shared.IsArabic ? Changa : ZenDots;
    public static FontFamily Brand => Core.Loc.Shared.IsArabic ? Changa : ZenDots;

    public static double Size(double englishSize, double arabicBonus = 1.5) =>
        Core.Loc.Shared.IsArabic ? englishSize + arabicBonus : englishSize;

    private static FontFamily CreateChangaFont()
    {
        RegisterFontFile("Changa-Regular.ttf");
        RegisterFontFile("Changa-SemiBold.ttf");
        RegisterFontFile("Changa-Bold.ttf");
        return CreateFont("Changa-Medium.ttf", "Changa");
    }

    private static void RegisterFontFile(string fileName)
    {
        string absPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", fileName);
        if (System.IO.File.Exists(absPath))
            AddFontResourceEx(absPath, 0x10 /* FR_PRIVATE */, 0);
    }

    private static FontFamily CreateFont(string fileName, string familyName)
    {
        string absPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", fileName);
        if (System.IO.File.Exists(absPath))
        {
            AddFontResourceEx(absPath, 0x10 /* FR_PRIVATE */, 0);
            return new FontFamily($"Assets/Fonts/{fileName}#{familyName}");
        }

        return new FontFamily("Segoe UI Variable");
    }
}

internal enum GlassThemeId
{
    ObsidianRed,
    ArcticCyan,
    FrostedAlabaster
}

internal sealed class GlassTheme
{
    public GlassThemeId Id { get; }
    public string DisplayName { get; }
    public ElementTheme ElementTheme { get; }
    public Color AcrylicTint { get; }
    public float TintOpacity { get; }
    public float LuminosityOpacity { get; }
    public Color FallbackColor { get; }
    public Color Accent { get; }
    public Color TrackColor { get; }
    public Color OrbPrimary { get; }

    public Brush CardFillBrush { get; }
    public Brush CardElevatedBrush { get; }
    public Brush LiquidBubbleBrush { get; }
    public Brush LiquidBubbleElevatedBrush { get; }
    public Brush GlassBorderBrush { get; }
    public Brush OuterRimBrush { get; }
    public Brush AccentBorderBrush { get; }

    public SolidColorBrush AccentBrush { get; }
    public SolidColorBrush AccentGlowBrush { get; }
    public SolidColorBrush TextPrimaryBrush { get; }
    public SolidColorBrush TextSecondaryBrush { get; }
    public SolidColorBrush TextMutedBrush { get; }
    public SolidColorBrush PillBrush { get; }
    public SolidColorBrush TrackBrush { get; }
    public SolidColorBrush WhiteBrush { get; } = new(Colors.White);

    public RadialGradientBrush OrbPrimaryBrush { get; }
    public RadialGradientBrush OrbSecondaryBrush { get; }

    private readonly Color _cardFillTop;
    private readonly Color _cardFillBottom;
    private readonly Color _cardElevatedTop;
    private readonly Color _cardElevatedBottom;
    private readonly Color _cardBorderTop;
    private readonly Color _cardBorderBottom;
    private readonly Color _textPrimary;
    private readonly Color _textSecondary;
    private readonly Color _textMuted;
    private readonly Color _pillBackground;
    private readonly Color _orbSecondary;

    private GlassTheme(
        GlassThemeId id,
        string displayName,
        ElementTheme elementTheme,
        Color acrylicTint,
        float tintOpacity,
        float luminosityOpacity,
        Color fallbackColor,
        Color cardFillTop,
        Color cardFillBottom,
        Color cardElevatedTop,
        Color cardElevatedBottom,
        Color cardBorderTop,
        Color cardBorderBottom,
        Color accent,
        Color accentSoft,
        Color accentGlow,
        Color textPrimary,
        Color textSecondary,
        Color textMuted,
        Color pillBackground,
        Color trackColor,
        Color orbPrimary,
        Color orbSecondary)
    {
        Id = id;
        DisplayName = displayName;
        ElementTheme = elementTheme;
        AcrylicTint = acrylicTint;
        TintOpacity = tintOpacity;
        LuminosityOpacity = luminosityOpacity;
        FallbackColor = fallbackColor;
        Accent = accent;
        TrackColor = trackColor;
        OrbPrimary = orbPrimary;

        _cardFillTop = cardFillTop;
        _cardFillBottom = cardFillBottom;
        _cardElevatedTop = cardElevatedTop;
        _cardElevatedBottom = cardElevatedBottom;
        _cardBorderTop = cardBorderTop;
        _cardBorderBottom = cardBorderBottom;
        _textPrimary = textPrimary;
        _textSecondary = textSecondary;
        _textMuted = textMuted;
        _pillBackground = pillBackground;
        _orbSecondary = orbSecondary;

        CardFillBrush = CreateLinear(cardFillTop, cardFillBottom);
        CardElevatedBrush = CreateLinear(cardElevatedTop, cardElevatedBottom);
        LiquidBubbleBrush = CreateLinear(
            Color.FromArgb(145, cardFillTop.R, cardFillTop.G, cardFillTop.B),
            Color.FromArgb(72, cardFillBottom.R, cardFillBottom.G, cardFillBottom.B),
            0.15, 0, 0.85, 1);
        LiquidBubbleElevatedBrush = CreateLinear(
            Color.FromArgb(210, cardElevatedTop.R, cardElevatedTop.G, cardElevatedTop.B),
            Color.FromArgb(135, accent.R, accent.G, accent.B),
            0.15, 0, 0.85, 1);
        GlassBorderBrush = CreateLinear(cardBorderTop, cardBorderBottom);
        bool isLight = elementTheme == ElementTheme.Light;
        OuterRimBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop { Color = isLight ? Color.FromArgb(145, 72, 86, 112) : Color.FromArgb(175, 255, 255, 255), Offset = 0.0 },
                new GradientStop { Color = Color.FromArgb(135, accent.R, accent.G, accent.B), Offset = 0.32 },
                new GradientStop { Color = isLight ? Color.FromArgb(95, 84, 98, 126) : Color.FromArgb(85, 255, 255, 255), Offset = 0.68 },
                new GradientStop { Color = Color.FromArgb(145, accentSoft.R, accentSoft.G, accentSoft.B), Offset = 1.0 }
            }
        };
        AccentBorderBrush = CreateLinear(accent, accentSoft);

        AccentBrush = new SolidColorBrush(accent);
        AccentGlowBrush = new SolidColorBrush(accentGlow);
        TextPrimaryBrush = new SolidColorBrush(textPrimary);
        TextSecondaryBrush = new SolidColorBrush(textSecondary);
        TextMutedBrush = new SolidColorBrush(textMuted);
        PillBrush = new SolidColorBrush(pillBackground);
        TrackBrush = new SolidColorBrush(trackColor);

        OrbPrimaryBrush = CreateOrb(orbPrimary);
        OrbSecondaryBrush = CreateOrb(orbSecondary);
    }

    public GlassTheme Customize(float glassOpacity, Color? customAccent)
    {
        float tint = Math.Clamp(glassOpacity, 0.08f, 0.72f);
        float lum = Math.Clamp(tint * 0.96f, 0.08f, 0.75f);
        Color accent = customAccent ?? Accent;
        Color accentSoft = Color.FromArgb(120, accent.R, accent.G, accent.B);
        Color accentGlow = Color.FromArgb(56, accent.R, accent.G, accent.B);
        Color orbPri = Color.FromArgb(58, accent.R, accent.G, accent.B);

        Color elevatedTop = customAccent.HasValue
            ? Color.FromArgb(_cardElevatedTop.A, (byte)((_cardFillTop.R + accent.R) / 2), (byte)((_cardFillTop.G + accent.G) / 2), (byte)((_cardFillTop.B + accent.B) / 2))
            : _cardElevatedTop;

        return new GlassTheme(
            Id, DisplayName, ElementTheme,
            AcrylicTint, tint, lum, FallbackColor,
            _cardFillTop, _cardFillBottom,
            elevatedTop, _cardElevatedBottom,
            _cardBorderTop, _cardBorderBottom,
            accent, accentSoft, accentGlow,
            _textPrimary, _textSecondary, _textMuted,
            _pillBackground, TrackColor,
            orbPri, _orbSecondary);
    }

    private static LinearGradientBrush CreateLinear(
        Color top, Color bottom,
        double sx = 0, double sy = 0, double ex = 1, double ey = 1) => new()
    {
        StartPoint = new Point(sx, sy),
        EndPoint = new Point(ex, ey),
        GradientStops =
        {
            new GradientStop { Color = top, Offset = 0.0 },
            new GradientStop { Color = bottom, Offset = 1.0 }
        }
    };

    private static RadialGradientBrush CreateOrb(Color centerColor) => new()
    {
        Center = new Point(0.5, 0.5),
        GradientOrigin = new Point(0.5, 0.5),
        RadiusX = 0.5,
        RadiusY = 0.5,
        GradientStops =
        {
            new GradientStop { Color = centerColor, Offset = 0.0 },
            new GradientStop { Color = Color.FromArgb(0, centerColor.R, centerColor.G, centerColor.B), Offset = 1.0 }
        }
    };

    public static GlassTheme GetBase(GlassThemeId id) => id switch
    {
        GlassThemeId.ArcticCyan => ArcticCyan,
        GlassThemeId.FrostedAlabaster => FrostedAlabaster,
        _ => ObsidianRed
    };

    public static GlassTheme ObsidianRed { get; } = new(
        id: GlassThemeId.ObsidianRed,
        displayName: "Obsidian",
        elementTheme: ElementTheme.Dark,
        acrylicTint: Color.FromArgb(255, 14, 16, 22),
        tintOpacity: 0.28f,
        luminosityOpacity: 0.26f,
        fallbackColor: Color.FromArgb(255, 18, 19, 24),
        cardFillTop: Color.FromArgb(118, 36, 39, 50),
        cardFillBottom: Color.FromArgb(84, 18, 20, 28),
        cardElevatedTop: Color.FromArgb(176, 56, 34, 44),
        cardElevatedBottom: Color.FromArgb(134, 28, 20, 26),
        cardBorderTop: Color.FromArgb(110, 255, 255, 255),
        cardBorderBottom: Color.FromArgb(56, 196, 204, 226),
        accent: Color.FromArgb(255, 255, 59, 78),
        accentSoft: Color.FromArgb(155, 255, 59, 78),
        accentGlow: Color.FromArgb(62, 255, 59, 78),
        textPrimary: Color.FromArgb(255, 250, 252, 255),
        textSecondary: Color.FromArgb(255, 220, 226, 238),
        textMuted: Color.FromArgb(255, 178, 186, 204),
        pillBackground: Color.FromArgb(132, 36, 40, 52),
        trackColor: Color.FromArgb(58, 255, 255, 255),
        orbPrimary: Color.FromArgb(56, 255, 48, 74),
        orbSecondary: Color.FromArgb(38, 108, 126, 175));

    public static GlassTheme ArcticCyan { get; } = new(
        id: GlassThemeId.ArcticCyan,
        displayName: "Arctic",
        elementTheme: ElementTheme.Dark,
        acrylicTint: Color.FromArgb(255, 8, 24, 40),
        tintOpacity: 0.26f,
        luminosityOpacity: 0.24f,
        fallbackColor: Color.FromArgb(255, 11, 27, 42),
        cardFillTop: Color.FromArgb(120, 20, 48, 74),
        cardFillBottom: Color.FromArgb(84, 12, 26, 44),
        cardElevatedTop: Color.FromArgb(176, 28, 72, 108),
        cardElevatedBottom: Color.FromArgb(136, 14, 38, 62),
        cardBorderTop: Color.FromArgb(120, 165, 230, 255),
        cardBorderBottom: Color.FromArgb(62, 92, 190, 240),
        accent: Color.FromArgb(255, 76, 208, 248),
        accentSoft: Color.FromArgb(155, 56, 189, 248),
        accentGlow: Color.FromArgb(64, 56, 189, 248),
        textPrimary: Color.FromArgb(255, 246, 252, 255),
        textSecondary: Color.FromArgb(255, 210, 234, 248),
        textMuted: Color.FromArgb(255, 160, 198, 224),
        pillBackground: Color.FromArgb(134, 20, 50, 78),
        trackColor: Color.FromArgb(60, 155, 222, 255),
        orbPrimary: Color.FromArgb(64, 46, 188, 255),
        orbSecondary: Color.FromArgb(42, 92, 128, 255));

    public static GlassTheme FrostedAlabaster { get; } = new(
        id: GlassThemeId.FrostedAlabaster,
        displayName: "Alabaster",
        elementTheme: ElementTheme.Light,
        acrylicTint: Color.FromArgb(255, 218, 226, 238),
        tintOpacity: 0.28f,
        luminosityOpacity: 0.36f,
        fallbackColor: Color.FromArgb(255, 214, 222, 234),
        cardFillTop: Color.FromArgb(158, 226, 233, 244),
        cardFillBottom: Color.FromArgb(128, 204, 214, 230),
        cardElevatedTop: Color.FromArgb(192, 232, 238, 248),
        cardElevatedBottom: Color.FromArgb(164, 232, 214, 224),
        cardBorderTop: Color.FromArgb(125, 78, 92, 118),
        cardBorderBottom: Color.FromArgb(72, 56, 68, 92),
        accent: Color.FromArgb(255, 225, 29, 72),
        accentSoft: Color.FromArgb(150, 225, 29, 72),
        accentGlow: Color.FromArgb(50, 225, 29, 72),
        textPrimary: Color.FromArgb(255, 16, 20, 30),
        textSecondary: Color.FromArgb(255, 48, 56, 72),
        textMuted: Color.FromArgb(255, 76, 86, 106),
        pillBackground: Color.FromArgb(168, 198, 208, 224),
        trackColor: Color.FromArgb(52, 24, 32, 48),
        orbPrimary: Color.FromArgb(38, 235, 62, 92),
        orbSecondary: Color.FromArgb(40, 130, 152, 196));
}

/// <summary>
/// Custom DesktopAcrylic SystemBackdrop with fast, non-blocking updates.
/// </summary>
internal sealed class CustomAcrylicBackdrop : SystemBackdrop
{
    private DesktopAcrylicController? _controller;
    private SystemBackdropConfiguration? _configuration;
    private GlassTheme _theme;

    public CustomAcrylicBackdrop(GlassTheme initialTheme)
    {
        _theme = initialTheme;
    }

    public void UpdateTheme(GlassTheme theme)
    {
        _theme = theme;
        ApplyProperties();
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);

        if (_controller is not null || !DesktopAcrylicController.IsSupported())
            return;

        _configuration = new SystemBackdropConfiguration
        {
            IsInputActive = true,
            IsHighContrast = false,
            Theme = SystemBackdropTheme.Dark
        };

        _controller = new DesktopAcrylicController
        {
            Kind = DesktopAcrylicKind.Thin
        };

        ApplyProperties();
        _controller.SetSystemBackdropConfiguration(_configuration);
        _controller.AddSystemBackdropTarget(connectedTarget);
    }

    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        // Managed explicitly via UpdateTheme so rapid theme switches never collide.
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);

        _controller?.RemoveSystemBackdropTarget(disconnectedTarget);
        _controller?.Dispose();
        _controller = null;
        _configuration = null;
    }

    private void ApplyProperties()
    {
        if (_controller is null)
            return;

        try
        {
            _controller.TintColor = _theme.AcrylicTint;
            _controller.TintOpacity = _theme.TintOpacity;
            _controller.LuminosityOpacity = _theme.LuminosityOpacity;
            _controller.FallbackColor = _theme.FallbackColor;
        }
        catch
        {
            // Ignore transient updates while window surface is hidden/recreating.
        }
    }
}
