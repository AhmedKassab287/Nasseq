using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace WinUI.Controls;

/// <summary>
/// 6x4 LED dot-matrix telemetry gauge inspired by modern modular desktop widgets.
/// </summary>
internal sealed class DotMatrixGauge : Grid
{
    private const int Columns = 6;
    private const int Rows = 4;
    private readonly List<Ellipse> _dots = new(Columns * Rows);
    private Brush _activeBrush = new SolidColorBrush(Color.FromArgb(255, 56, 189, 248));
    private Brush _inactiveBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255));
    private int _percent;

    public DotMatrixGauge(double dotSize = 11, double spacing = 7)
    {
        RowSpacing = spacing;
        ColumnSpacing = spacing;
        HorizontalAlignment = HorizontalAlignment.Left;

        for (int r = 0; r < Rows; r++)
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int c = 0; c < Columns; c++)
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Fill column-major or row-major left-to-right so lighting dots feels progressive.
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                var dot = new Ellipse
                {
                    Width = dotSize,
                    Height = dotSize,
                    Fill = _inactiveBrush
                };
                SetRow(dot, r);
                SetColumn(dot, c);
                Children.Add(dot);
                _dots.Add(dot);
            }
        }
    }

    public void SetBrushes(Brush active, Brush inactive)
    {
        _activeBrush = active;
        _inactiveBrush = inactive;
        SetPercent(_percent);
    }

    public void SetPercent(int percent)
    {
        _percent = Math.Clamp(percent, 0, 100);
        int litCount = (int)Math.Round(_percent / 100.0 * _dots.Count);
        for (int i = 0; i < _dots.Count; i++)
        {
            bool lit = i < litCount;
            _dots[i].Fill = lit ? _activeBrush : _inactiveBrush;
            _dots[i].Opacity = lit ? 1.0 : 0.55;
        }
    }
}
