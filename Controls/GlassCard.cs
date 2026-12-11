using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI.Theming;

namespace WinUI.Controls;

/// <summary>
/// Reusable liquid-glass surface using pre-cached theme brushes and smooth spring hover.
/// </summary>
internal sealed class GlassCard : Grid
{
    private readonly Border _surface;

    public bool IsElevated { get; set; }
    public double CardCornerRadius => _surface.CornerRadius.TopLeft;

    public void SetDesktopFrameless()
    {
        _surface.BorderThickness = new Thickness(0);
    }

    public GlassCard(
        UIElement? child = null,
        double cornerRadius = 24,
        Thickness? padding = null,
        bool interactiveHover = true,
        bool elevated = false)
    {
        IsElevated = elevated;
        UseLayoutRounding = true;
        _surface = new Border
        {
            CornerRadius = new CornerRadius(cornerRadius),
            BorderThickness = new Thickness(1.5),
            Padding = padding ?? new Thickness(18),
            Child = child
        };
        Children.Add(_surface);

        if (interactiveHover)
            MotionHelper.AttachLiquidHover(this, hoverScale: 1.018f, liftY: -2f);

        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _surface.Background = IsElevated ? theme.CardElevatedBrush : theme.CardFillBrush;
        _surface.BorderBrush = IsElevated ? theme.AccentBorderBrush : theme.GlassBorderBrush;
    }
}
