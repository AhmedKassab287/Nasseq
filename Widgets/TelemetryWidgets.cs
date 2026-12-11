using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Widgets;

internal sealed class CpuRingWidget : IThemedWidget
{
    private readonly GlassCard _card;
    private readonly RingGauge _ring;
    private readonly TextBlock _percentText;
    private readonly TextBlock _titleText;
    private readonly TextBlock _statusText;
    private TelemetrySnapshot? _lastSnap;

    public FrameworkElement Element => _card;

    public CpuRingWidget()
    {
        _percentText = new TextBlock
        {
            FontFamily = AppFonts.ZenDots,
            FontSize = 16,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _ring = new RingGauge(size: 82, thickness: 8, centerContent: _percentText);

        _titleText = new TextBlock
        {
            Text = Loc.Shared.CpuTitle,
            FontFamily = AppFonts.ZenDots,
            FontSize = 10.5,
            CharacterSpacing = 60
        };
        _statusText = new TextBlock
        {
            Text = Loc.Shared.CpuIdle,
            FontSize = 13,
            FontWeight = FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var info = new StackPanel
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center
        };
        info.Children.Add(_titleText);
        info.Children.Add(_statusText);

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 14,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(_ring);
        row.Children.Add(info);

        var fit = new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = row
        };

        _card = new GlassCard(fit, cornerRadius: 24, padding: new Thickness(18));
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void Update(TelemetrySnapshot snap)
    {
        _lastSnap = snap;
        _ring.SetPercent(snap.CpuPercent);
        _percentText.Text = $"{snap.CpuPercent}%";
        _titleText.Text = Loc.Shared.CpuTitle;
        _statusText.Text = snap.CpuPercent switch
        {
            < 35 => Loc.Shared.CpuIdle,
            < 75 => Loc.Shared.CpuActive,
            _ => Loc.Shared.CpuHigh
        };
    }

    public void ApplyLanguage()
    {
        _titleText.Text = Loc.Shared.CpuTitle;
        _titleText.FontFamily = AppFonts.Ui;
        _titleText.FontSize = AppFonts.Size(11, 2);
        _titleText.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 45;
        _statusText.FontFamily = AppFonts.Ui;
        _statusText.FontSize = AppFonts.Size(13, 1);
        if (_lastSnap is { } snap)
            Update(snap);
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _ring.SetBrushes(theme.TrackBrush, theme.AccentBrush);
        _percentText.Foreground = theme.TextPrimaryBrush;
        _titleText.Foreground = theme.TextMutedBrush;
        _statusText.Foreground = theme.TextSecondaryBrush;
    }
}

internal sealed class RamMatrixWidget : IThemedWidget
{
    private readonly GlassCard _card;
    private readonly TextBlock _percentText;
    private readonly TextBlock _labelText;
    private readonly TextBlock _gbText;
    private readonly DotMatrixGauge _matrix;

    public FrameworkElement Element => _card;

    public RamMatrixWidget()
    {
        _percentText = new TextBlock
        {
            Text = "0%",
            FontFamily = AppFonts.ZenDots,
            FontSize = 23,
            LineHeight = 26
        };
        _labelText = new TextBlock
        {
            Text = Loc.Shared.RamTitle,
            FontFamily = AppFonts.ZenDots,
            FontSize = 10.5,
            CharacterSpacing = 60
        };
        _gbText = new TextBlock
        {
            Text = "0 / 0 GB",
            FontSize = 11.5
        };

        var header = new Grid { ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Spacing = 2 };
        left.Children.Add(_percentText);
        left.Children.Add(_labelText);

        Grid.SetColumn(left, 0);
        Grid.SetColumn(_gbText, 1);
        _gbText.VerticalAlignment = VerticalAlignment.Top;
        header.Children.Add(left);
        header.Children.Add(_gbText);

        _matrix = new DotMatrixGauge(dotSize: 10, spacing: 6);
        var matrixFit = new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = _matrix
        };

        var root = new StackPanel { Spacing = 12 };
        root.Children.Add(header);
        root.Children.Add(matrixFit);

        _card = new GlassCard(root, cornerRadius: 24, padding: new Thickness(18));
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void Update(TelemetrySnapshot snap)
    {
        _percentText.Text = $"{snap.RamPercent}%";
        _labelText.Text = Loc.Shared.RamTitle;
        _gbText.Text = string.Create(CultureInfo.InvariantCulture, $"{snap.RamUsedGb:0.0} / {snap.RamTotalGb:0} GB");
        _matrix.SetPercent(snap.RamPercent);
    }

    public void ApplyLanguage()
    {
        _labelText.Text = Loc.Shared.RamTitle;
        _labelText.FontFamily = AppFonts.Ui;
        _labelText.FontSize = AppFonts.Size(11, 2);
        _labelText.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 45;
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _percentText.Foreground = theme.TextPrimaryBrush;
        _labelText.Foreground = theme.AccentBrush;
        _gbText.Foreground = theme.TextMutedBrush;
        _matrix.SetBrushes(theme.AccentBrush, theme.TrackBrush);
    }
}

internal sealed class BatteryWidget : IThemedWidget
{
    private readonly GlassCard _card;
    private readonly TextBlock _percentText;
    private readonly TextBlock _statusText;
    private readonly FontIcon _boltIcon;
    private readonly Border _fillBar;
    private readonly Border _trackBar;
    private double _fillRatio = 1.0;
    private TelemetrySnapshot? _lastSnap;

    public FrameworkElement Element => _card;

    public BatteryWidget()
    {
        _percentText = new TextBlock
        {
            Text = "100%",
            FontFamily = AppFonts.ZenDots,
            FontSize = 23,
            LineHeight = 26
        };
        _statusText = new TextBlock
        {
            Text = Loc.Shared.Charging,
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        _boltIcon = new FontIcon
        {
            FontFamily = new FontFamily("Segoe Fluent Icons"),
            Glyph = "\uE945",
            FontSize = 18
        };

        var top = new Grid { ColumnSpacing = 8 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var labels = new StackPanel { Spacing = 2 };
        labels.Children.Add(_percentText);
        labels.Children.Add(_statusText);

        Grid.SetColumn(labels, 0);
        Grid.SetColumn(_boltIcon, 1);
        _boltIcon.VerticalAlignment = VerticalAlignment.Top;
        top.Children.Add(labels);
        top.Children.Add(_boltIcon);

        _fillBar = new Border
        {
            Height = 24,
            CornerRadius = new CornerRadius(12),
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = 0
        };
        _trackBar = new Border
        {
            Height = 24,
            CornerRadius = new CornerRadius(12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = _fillBar
        };
        _trackBar.SizeChanged += (_, _) => SyncFillBarWidth();

        var root = new StackPanel { Spacing = 16 };
        root.Children.Add(top);
        root.Children.Add(_trackBar);

        _card = new GlassCard(root, cornerRadius: 24, padding: new Thickness(18));
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void Update(TelemetrySnapshot snap)
    {
        _lastSnap = snap;
        if (!snap.HasBattery)
        {
            _percentText.Text = "AC";
            _statusText.Text = Loc.Shared.DesktopPower;
            _boltIcon.Glyph = "\uE83E";
            _fillRatio = 1.0;
            SyncFillBarWidth();
            return;
        }

        _percentText.Text = $"{snap.BatteryPercent}%";
        _statusText.Text = snap.IsCharging ? Loc.Shared.Charging : Loc.Shared.Discharging;
        _boltIcon.Glyph = snap.IsCharging ? "\uE945" : "\uE83F";
        _fillRatio = Math.Clamp(snap.BatteryPercent / 100.0, 0.0, 1.0);
        SyncFillBarWidth();
    }

    public void ApplyLanguage()
    {
        _statusText.FontFamily = AppFonts.Ui;
        _statusText.FontSize = AppFonts.Size(12.5, 1.5);
        if (_lastSnap is { } snap)
            Update(snap);
    }

    private void SyncFillBarWidth()
    {
        if (_trackBar.ActualWidth <= 0)
            return;
        _fillBar.Width = Math.Max(24, _trackBar.ActualWidth * _fillRatio);
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _percentText.Foreground = theme.TextPrimaryBrush;
        _statusText.Foreground = theme.TextSecondaryBrush;
        _boltIcon.Foreground = theme.AccentBrush;
        _trackBar.Background = theme.TrackBrush;
        _fillBar.Background = theme.AccentBrush;
    }
}

internal sealed class StorageWidget : IThemedWidget
{
    private readonly GlassCard _card;
    private readonly RingGauge _driveA;
    private readonly RingGauge _driveB;
    private readonly TextBlock _driveALabel;
    private readonly TextBlock _driveBLabel;
    private readonly TextBlock _summaryText;
    private readonly TextBlock _headerText;

    public FrameworkElement Element => _card;

    public StorageWidget()
    {
        _driveALabel = new TextBlock { FontFamily = AppFonts.ZenDots, FontSize = 11.5, Text = "C:" };
        _driveBLabel = new TextBlock { FontFamily = AppFonts.ZenDots, FontSize = 11.5, Text = "D:" };
        _driveA = new RingGauge(size: 60, thickness: 7, centerContent: _driveALabel);
        _driveB = new RingGauge(size: 60, thickness: 7, centerContent: _driveBLabel);

        _summaryText = new TextBlock
        {
            FontFamily = AppFonts.ZenDots,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _headerText = new TextBlock
        {
            Text = Loc.Shared.StorageTitle,
            FontFamily = AppFonts.ZenDots,
            FontSize = 10.5,
            CharacterSpacing = 60
        };

        var ringsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        ringsRow.Children.Add(_driveA);
        ringsRow.Children.Add(_summaryText);
        ringsRow.Children.Add(_driveB);

        var ringsFit = new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = ringsRow
        };

        var root = new StackPanel { Spacing = 14 };
        root.Children.Add(_headerText);
        root.Children.Add(ringsFit);

        _card = new GlassCard(root, cornerRadius: 24, padding: new Thickness(18));
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void Update(TelemetrySnapshot snap)
    {
        _headerText.Text = Loc.Shared.StorageTitle;
        IReadOnlyList<DriveStat> drives = snap.Drives;
        if (drives.Count == 0)
        {
            _driveA.SetPercent(0);
            _driveB.SetPercent(0);
            _summaryText.Text = "--";
            return;
        }

        _driveALabel.Text = drives[0].Name;
        _driveA.SetPercent(drives[0].UsedPercent);

        if (drives.Count > 1)
        {
            _driveB.Visibility = Visibility.Visible;
            _driveBLabel.Text = drives[1].Name;
            _driveB.SetPercent(drives[1].UsedPercent);
            _summaryText.Text = $"{(drives[0].UsedPercent + drives[1].UsedPercent) / 2}%";
        }
        else
        {
            _driveB.Visibility = Visibility.Collapsed;
            _summaryText.Text = $"{drives[0].UsedPercent}%";
        }
    }

    public void ApplyLanguage()
    {
        _headerText.Text = Loc.Shared.StorageTitle;
        _headerText.FontFamily = AppFonts.Ui;
        _headerText.FontSize = AppFonts.Size(11, 2);
        _headerText.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 45;
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _headerText.Foreground = theme.TextMutedBrush;
        _summaryText.Foreground = theme.TextPrimaryBrush;
        _driveALabel.Foreground = theme.TextPrimaryBrush;
        _driveBLabel.Foreground = theme.TextPrimaryBrush;
        _driveA.SetBrushes(theme.TrackBrush, theme.AccentBrush);
        _driveB.SetBrushes(theme.TrackBrush, theme.AccentBrush);
    }
}
