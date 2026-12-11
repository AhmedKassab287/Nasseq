using System;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Widgets;

/// <summary>
/// Responsive hero clock & calendar widget supporting 3 switchable visual styles.
/// </summary>
internal sealed class ClockWidget : IThemedWidget
{
    private readonly GlassCard _card;
    private readonly TextBlock _hoursText;
    private readonly TextBlock _colonText;
    private readonly TextBlock _minutesText;
    private readonly TextBlock _seconds;
    private readonly Border _secondsPill;
    private readonly TextBlock _greeting;
    private readonly Border _dateCard;
    private readonly TextBlock _monthText;
    private readonly TextBlock _dayNumberText;
    private readonly Border _weekdayPill;
    private readonly TextBlock _weekdayText;
    private readonly Border _secTrack;
    private readonly Border _secFill;
    private double _secRatio;
    private ClockStyleKind _style = ClockStyleKind.ZenDisplay;

    public FrameworkElement Element => _card;
    public ClockStyleKind Style => _style;

    public ClockWidget()
    {
        _greeting = new TextBlock
        {
            FontFamily = AppFonts.ZenDots,
            FontSize = 10,
            CharacterSpacing = 50,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        _hoursText = new TextBlock { FontFamily = AppFonts.ZenDots, FontSize = 46, LineHeight = 50 };
        _colonText = new TextBlock { FontFamily = AppFonts.ZenDots, FontSize = 42, LineHeight = 48, Text = ":" };
        _minutesText = new TextBlock { FontFamily = AppFonts.ZenDots, FontSize = 46, LineHeight = 50 };

        _seconds = new TextBlock
        {
            FontFamily = AppFonts.ZenDots,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
        _secondsPill = new Border
        {
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(9, 4, 9, 4),
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(10, 0, 0, 7),
            Child = _seconds
        };

        var timeRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center
        };
        timeRow.Children.Add(_hoursText);
        timeRow.Children.Add(_colonText);
        timeRow.Children.Add(_minutesText);
        timeRow.Children.Add(_secondsPill);

        var scaledTime = new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = timeRow
        };

        _secFill = new Border
        {
            Height = 4,
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(2),
            Width = 0
        };
        _secTrack = new Border
        {
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Margin = new Thickness(0, 10, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = _secFill
        };
        _secTrack.SizeChanged += (_, _) => SyncSecondsBarWidth();

        var leftCol = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center
        };
        leftCol.Children.Add(_greeting);
        leftCol.Children.Add(scaledTime);
        leftCol.Children.Add(_secTrack);

        _monthText = new TextBlock
        {
            FontFamily = AppFonts.ZenDots,
            FontSize = 9.5,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _dayNumberText = new TextBlock
        {
            FontFamily = AppFonts.ZenDots,
            FontSize = 27,
            HorizontalAlignment = HorizontalAlignment.Center,
            LineHeight = 29
        };
        _weekdayText = new TextBlock
        {
            FontFamily = AppFonts.Ui,
            FontSize = 10.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _weekdayPill = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 4, 12, 4),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 3, 0, 0),
            Child = _weekdayText
        };

        var dateStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        dateStack.Children.Add(_monthText);
        dateStack.Children.Add(_dayNumberText);
        dateStack.Children.Add(_weekdayPill);

        _dateCard = new Border
        {
            MinWidth = 98,
            MinHeight = 106,
            CornerRadius = new CornerRadius(20),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 9, 12, 10),
            VerticalAlignment = VerticalAlignment.Center,
            Child = dateStack
        };

        var layout = new Grid { ColumnSpacing = 14 };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(leftCol, 0);
        Grid.SetColumn(_dateCard, 1);
        layout.Children.Add(leftCol);
        layout.Children.Add(_dateCard);

        _card = new GlassCard(layout, cornerRadius: 24, padding: new Thickness(18, 13, 18, 13));
        Update();
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void SetStyle(ClockStyleKind style)
    {
        _style = style;
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void Update()
    {
        DateTime now = DateTime.Now;
        _hoursText.Text = now.ToString("HH", CultureInfo.InvariantCulture);
        _minutesText.Text = now.ToString("mm", CultureInfo.InvariantCulture);
        _seconds.Text = now.ToString("ss", CultureInfo.InvariantCulture);

        if (_style == ClockStyleKind.MinimalNeon)
            _colonText.Opacity = (now.Second % 2 == 0) ? 1.0 : 0.35;
        else
            _colonText.Opacity = 1.0;

        _greeting.Text = now.Hour switch
        {
            < 12 => Loc.Shared.MorningClock,
            < 18 => Loc.Shared.AfternoonClock,
            _ => Loc.Shared.EveningClock
        };

        var culture = Loc.Shared.IsArabic ? new CultureInfo("ar-SA") : CultureInfo.InvariantCulture;
        _monthText.Text = now.ToString("MMM yyyy", culture).ToUpperInvariant();
        _dayNumberText.Text = now.ToString("dd", CultureInfo.InvariantCulture);
        _weekdayText.Text = now.ToString("ddd", culture).ToUpperInvariant();

        _secRatio = now.Second / 59.0;
        SyncSecondsBarWidth();
    }

    public void ApplyLanguage()
    {
        var uiFont = AppFonts.Ui;
        int spacing = Loc.Shared.IsArabic ? 0 : 40;
        _greeting.FontFamily = uiFont;
        _greeting.FontSize = AppFonts.Size(11, 2);
        _greeting.CharacterSpacing = spacing;
        _monthText.FontFamily = uiFont;
        _monthText.FontSize = AppFonts.Size(10.5, 1.5);
        _weekdayText.FontFamily = uiFont;
        _weekdayText.FontSize = AppFonts.Size(10.5, 1.5);
        Update();
    }

    private void SyncSecondsBarWidth()
    {
        if (_secTrack.ActualWidth <= 0)
            return;
        _secFill.Width = Math.Max(6, _secTrack.ActualWidth * Math.Clamp(_secRatio, 0.0, 1.0));
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _greeting.Foreground = theme.TextMutedBrush;

        switch (_style)
        {
            case ClockStyleKind.SplitMatrix:
                _hoursText.Foreground = theme.AccentBrush;
                _colonText.Foreground = theme.TextMutedBrush;
                _minutesText.Foreground = theme.TextPrimaryBrush;
                _secTrack.Visibility = Visibility.Visible;
                _secondsPill.Visibility = Visibility.Visible;
                break;

            case ClockStyleKind.MinimalNeon:
                _hoursText.Foreground = theme.TextPrimaryBrush;
                _colonText.Foreground = theme.AccentBrush;
                _minutesText.Foreground = theme.TextPrimaryBrush;
                _secTrack.Visibility = Visibility.Collapsed;
                _secondsPill.Visibility = Visibility.Visible;
                break;

            default: // ZenDisplay
                _hoursText.Foreground = theme.TextPrimaryBrush;
                _colonText.Foreground = theme.TextPrimaryBrush;
                _minutesText.Foreground = theme.TextPrimaryBrush;
                _secTrack.Visibility = Visibility.Visible;
                _secondsPill.Visibility = Visibility.Visible;
                break;
        }

        _seconds.Foreground = theme.AccentBrush;
        _secondsPill.Background = theme.PillBrush;
        _secTrack.Background = theme.TrackBrush;
        _secFill.Background = theme.AccentBrush;

        _dateCard.Background = theme.PillBrush;
        _dateCard.BorderBrush = theme.GlassBorderBrush;
        _monthText.Foreground = theme.TextMutedBrush;
        _dayNumberText.Foreground = theme.TextPrimaryBrush;
        _weekdayPill.Background = theme.AccentBrush;
        _weekdayText.Foreground = theme.WhiteBrush;
    }
}
