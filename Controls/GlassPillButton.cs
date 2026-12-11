using System;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace WinUI.Controls;

/// <summary>
/// Lightweight liquid-glass pill/circle button.
/// Guarantees 1 click = 1 action and never leaks pointer events to window drag handlers.
/// </summary>
internal sealed class GlassPillButton : Grid
{
    private readonly Border _surface;
    private readonly Border _sheenOverlay;
    private bool _isPressed;

    public event Action? Clicked;

    public GlassPillButton(
        UIElement content,
        string tooltip,
        double cornerRadius = 16,
        Thickness? padding = null,
        double? width = null,
        double? height = null,
        float hoverScale = 1.05f,
        float liftY = -1.5f,
        bool autoCapsule = true)
    {
        if (width.HasValue)
            Width = width.Value;
        if (height.HasValue)
            Height = height.Value;

        UseLayoutRounding = true;
        UIElement surfaceChild = content;
        if (content is FrameworkElement fe)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Center;
            fe.VerticalAlignment = VerticalAlignment.Center;
            if (!width.HasValue)
            {
                surfaceChild = new Viewbox
                {
                    Stretch = Stretch.Uniform,
                    StretchDirection = StretchDirection.DownOnly,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = fe
                };
            }
        }
        _surface = new Border
        {
            CornerRadius = new CornerRadius(cornerRadius),
            BorderThickness = new Thickness(1.35),
            Padding = padding ?? new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Child = surfaceChild
        };

        _sheenOverlay = new Border
        {
            CornerRadius = new CornerRadius(cornerRadius),
            IsHitTestVisible = false,
            Opacity = 0.0,
            Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255))
        };

        Children.Add(_surface);
        Children.Add(_sheenOverlay);

        if (autoCapsule)
        {
            SizeChanged += (_, args) =>
            {
                double r = Math.Max(4, Math.Min(args.NewSize.Width, args.NewSize.Height) / 2.0);
                var cr = new CornerRadius(r);
                _surface.CornerRadius = cr;
                _sheenOverlay.CornerRadius = cr;
            };
        }

        ToolTipService.SetToolTip(this, tooltip);
        MotionHelper.AttachLiquidHover(this, hoverScale, liftY);

        PointerEntered += (_, e) =>
        {
            _sheenOverlay.Opacity = 1.0;
            e.Handled = true;
        };
        PointerExited += (_, e) =>
        {
            _isPressed = false;
            _sheenOverlay.Opacity = 0.0;
            e.Handled = true;
        };
        PointerCanceled += (_, _) =>
        {
            _isPressed = false;
            _sheenOverlay.Opacity = 0.0;
        };
        PointerCaptureLost += (_, _) =>
        {
            _isPressed = false;
            _sheenOverlay.Opacity = 0.0;
        };
        PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                _isPressed = true;
            e.Handled = true;
        };
        PointerReleased += (_, e) =>
        {
            var point = e.GetCurrentPoint(this);
            var pos = point.Position;
            bool inside = pos.X >= -2 && pos.X <= ActualWidth + 2 && pos.Y >= -2 && pos.Y <= ActualHeight + 2;
            bool fire = _isPressed && inside &&
                        point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonReleased;
            _isPressed = false;
            e.Handled = true;
            if (fire)
            {
                Core.SoundService.PlayDroplet();
                Clicked?.Invoke();
            }
        };
    }

    public void SetAppearance(Brush background, Brush borderBrush, Thickness? borderThickness = null)
    {
        _surface.Background = background;
        _surface.BorderBrush = borderBrush;
        if (borderThickness.HasValue)
            _surface.BorderThickness = borderThickness.Value;
    }
}
