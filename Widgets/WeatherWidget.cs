using System.Collections.Generic;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Widgets;

/// <summary>
/// Live Open-Meteo weather glass card with current temp, condition, city, and 4-day mini forecast.
/// </summary>
internal sealed class WeatherWidget : IThemedWidget
{
    private readonly WeatherService _service = new();
    private readonly GlassCard _card;
    private readonly FrameworkElement _weatherIcon;
    private readonly TextBlock _tempText;
    private readonly TextBlock _conditionText;
    private readonly TextBlock _cityText;
    private readonly Grid _forecastGrid;
    private WeatherSnapshot? _lastSnap;

    public FrameworkElement Element => _card;

    public WeatherWidget()
    {
        _weatherIcon = VectorIcons.CloudSun(24);
        _tempText = new TextBlock
        {
            Text = "--°",
            FontFamily = AppFonts.ZenDots,
            FontSize = 24,
            VerticalAlignment = VerticalAlignment.Center
        };
        _conditionText = new TextBlock
        {
            Text = Loc.Shared.WeatherLoading,
            FontSize = 12,
            FontWeight = FontWeights.Normal
        };
        _cityText = new TextBlock
        {
            Text = Loc.Shared.WeatherTitle,
            FontSize = 11
        };

        var labels = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(_conditionText);
        labels.Children.Add(_cityText);

        var topRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        topRow.Children.Add(_weatherIcon);
        topRow.Children.Add(_tempText);
        topRow.Children.Add(labels);

        _forecastGrid = new Grid { ColumnSpacing = 6 };
        for (int i = 0; i < 4; i++)
            _forecastGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var root = new StackPanel { Spacing = 10 };
        root.Children.Add(topRow);
        root.Children.Add(_forecastGrid);

        _card = new GlassCard(root, cornerRadius: 24, padding: new Thickness(16, 14, 16, 14));
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public async void RefreshAsync(DispatcherQueue dispatcher, bool force = false)
    {
        WeatherSnapshot snap = await _service.GetAsync(force);
        _lastSnap = snap;
        dispatcher.TryEnqueue(() => Render(snap));
    }

    private void Render(WeatherSnapshot snap)
    {
        GlassTheme theme = ThemeManager.Shared.Current;
        if (!snap.IsAvailable)
        {
            _tempText.Text = "--°";
            _conditionText.Text = Loc.Shared.WeatherOffline;
            _cityText.Text = Loc.Shared.WeatherTitle;
            _forecastGrid.Children.Clear();
            return;
        }

        _tempText.Text = $"{snap.TempC}°";
        _conditionText.Text = WeatherService.DescribeCode(snap.WeatherCode);
        _cityText.Text = snap.City;

        _forecastGrid.Children.Clear();
        IReadOnlyList<DailyForecast> days = snap.Forecast;
        for (int i = 0; i < days.Count && i < 4; i++)
        {
            DailyForecast day = days[i];
            var stack = new StackPanel { Spacing = 1, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = day.DayName.ToUpperInvariant(),
                FontFamily = AppFonts.ZenDots,
                FontSize = 8.5,
                Foreground = theme.TextMutedBrush,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            stack.Children.Add(new TextBlock
            {
                Text = $"{day.HighC}°",
                FontFamily = AppFonts.ZenDots,
                FontSize = 11,
                Foreground = theme.TextPrimaryBrush,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            var pill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = theme.PillBrush,
                Padding = new Thickness(4, 5, 4, 5),
                Child = stack
            };
            Grid.SetColumn(pill, i);
            _forecastGrid.Children.Add(pill);
        }
    }

    public void ApplyLanguage()
    {
        _conditionText.FontFamily = AppFonts.Ui;
        _conditionText.FontSize = AppFonts.Size(12.5, 1.5);
        _cityText.FontFamily = AppFonts.Ui;
        _cityText.FontSize = AppFonts.Size(11.5, 1.5);
        if (_lastSnap is not null)
            Render(_lastSnap);
        else
            _cityText.Text = Loc.Shared.WeatherTitle;
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        VectorIcons.SetStroke(_weatherIcon, theme.AccentBrush);
        _tempText.Foreground = theme.TextPrimaryBrush;
        _conditionText.Foreground = theme.TextSecondaryBrush;
        _cityText.Foreground = theme.TextMutedBrush;
        if (_lastSnap is not null)
            Render(_lastSnap);
    }
}
