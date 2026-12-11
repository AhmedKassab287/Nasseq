using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace WinUI.Controls;

/// <summary>
/// Vector circular progress ring with track, rounded stroke caps, and center overlay.
/// </summary>
internal sealed class RingGauge : Grid
{
    private readonly double _size;
    private readonly double _thickness;
    private readonly Ellipse _track;
    private readonly Path _arc;
    private readonly Grid _centerHost;
    private int _percent;

    public RingGauge(double size = 96, double thickness = 8, UIElement? centerContent = null)
    {
        _size = size;
        _thickness = thickness;
        Width = size;
        Height = size;

        _track = new Ellipse
        {
            Width = size,
            Height = size,
            StrokeThickness = thickness
        };

        _arc = new Path
        {
            Width = size,
            Height = size,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };

        _centerHost = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (centerContent is not null)
            _centerHost.Children.Add(centerContent);

        Children.Add(_track);
        Children.Add(_arc);
        Children.Add(_centerHost);
    }

    public void SetBrushes(Brush trackBrush, Brush accentBrush)
    {
        _track.Stroke = trackBrush;
        _arc.Stroke = accentBrush;
    }

    public void SetCenterContent(UIElement element)
    {
        _centerHost.Children.Clear();
        _centerHost.Children.Add(element);
    }

    public void SetPercent(int percent)
    {
        _percent = Math.Clamp(percent, 0, 100);
        if (_percent <= 0)
        {
            _arc.Data = null;
            return;
        }

        double inset = _thickness / 2.0;
        double radius = (_size - _thickness) / 2.0;
        double cx = _size / 2.0;
        double cy = _size / 2.0;

        // Clamp just under 360 so PathFigure arc never collapses to zero.
        double angleDeg = _percent >= 100 ? 359.5 : _percent * 3.6;
        double startRad = -Math.PI / 2.0;
        double endRad = startRad + angleDeg * Math.PI / 180.0;

        var startPoint = new Point(cx + radius * Math.Cos(startRad), cy + radius * Math.Sin(startRad));
        var endPoint = new Point(cx + radius * Math.Cos(endRad), cy + radius * Math.Sin(endRad));

        var figure = new PathFigure
        {
            StartPoint = startPoint,
            IsClosed = false,
            IsFilled = false
        };
        figure.Segments.Add(new ArcSegment
        {
            Point = endPoint,
            Size = new Size(radius, radius),
            IsLargeArc = angleDeg > 180.0,
            SweepDirection = SweepDirection.Clockwise
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        _arc.Data = geometry;
    }
}
