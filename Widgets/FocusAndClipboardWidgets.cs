using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Widgets;

/// <summary>
/// Circular Pomodoro / Focus countdown timer widget with presets and completion chime.
/// </summary>
internal sealed class FocusTimerWidget : IThemedWidget
{
    private readonly GlassCard _card;
    private readonly RingGauge _ring;
    private readonly TextBlock _timeText;
    private readonly TextBlock _headerText;
    private readonly GlassPillButton _startPauseBtn;
    private readonly TextBlock _startPauseTxt;
    private readonly GlassPillButton _resetBtn;
    private readonly TextBlock _resetTxt;
    private readonly List<(int Minutes, GlassPillButton Btn, TextBlock Txt)> _presets = [];
    private readonly DispatcherQueueTimer _timer;

    private int _totalSeconds = 25 * 60;
    private int _remainingSeconds = 25 * 60;
    private bool _running;

    public FrameworkElement Element => _card;

    public FocusTimerWidget(DispatcherQueue dispatcher)
    {
        _timeText = new TextBlock
        {
            Text = "25:00",
            FontFamily = AppFonts.ZenDots,
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _ring = new RingGauge(size: 80, thickness: 7, centerContent: _timeText);
        _ring.SetPercent(100);

        _headerText = new TextBlock
        {
            Text = Loc.Shared.FocusTimerTitle,
            FontFamily = AppFonts.ZenDots,
            FontSize = 10,
            CharacterSpacing = 50
        };

        var presetRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        AddPreset(presetRow, 15);
        AddPreset(presetRow, 25);
        AddPreset(presetRow, 45);

        _startPauseTxt = CreateBtnText(Loc.Shared.FocusStart, 11);
        _startPauseBtn = new GlassPillButton(_startPauseTxt, Loc.Shared.FocusStart, 13, new Thickness(12, 0, 12, 0), height: 28, hoverScale: 1.05f, liftY: -1f);
        _startPauseBtn.Clicked += ToggleRun;

        _resetTxt = CreateBtnText(Loc.Shared.FocusReset, 11);
        _resetBtn = new GlassPillButton(_resetTxt, Loc.Shared.FocusReset, 13, new Thickness(10, 0, 10, 0), height: 28, hoverScale: 1.05f, liftY: -1f);
        _resetBtn.Clicked += ResetTimer;

        var actionRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        actionRow.Children.Add(_startPauseBtn);
        actionRow.Children.Add(_resetBtn);

        var rightCol = new StackPanel { Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        rightCol.Children.Add(_headerText);
        rightCol.Children.Add(presetRow);
        rightCol.Children.Add(actionRow);

        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_ring, 0);
        Grid.SetColumn(rightCol, 1);
        grid.Children.Add(_ring);
        grid.Children.Add(rightCol);

        var fit = new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = grid
        };

        _card = new GlassCard(fit, cornerRadius: 24, padding: new Thickness(16, 14, 16, 14));

        _timer = dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => OnTick();

        ApplyTheme(ThemeManager.Shared.Current);
    }

    private void AddPreset(StackPanel host, int mins)
    {
        var txt = CreateBtnText($"{mins}m", 10);
        var btn = new GlassPillButton(txt, $"{mins}m", 11, new Thickness(8, 0, 8, 0), height: 24, hoverScale: 1.06f, liftY: -1f);
        btn.Clicked += () =>
        {
            _running = false;
            _timer.Stop();
            _totalSeconds = mins * 60;
            _remainingSeconds = _totalSeconds;
            SyncDisplay();
            ApplyTheme(ThemeManager.Shared.Current);
        };
        _presets.Add((mins, btn, txt));
        host.Children.Add(btn);
    }

    private void ToggleRun()
    {
        if (_remainingSeconds <= 0)
            _remainingSeconds = _totalSeconds;

        _running = !_running;
        if (_running)
            _timer.Start();
        else
            _timer.Stop();

        _startPauseTxt.Text = _running ? Loc.Shared.FocusPause : Loc.Shared.FocusStart;
        ApplyTheme(ThemeManager.Shared.Current);
    }

    private void ResetTimer()
    {
        _running = false;
        _timer.Stop();
        _remainingSeconds = _totalSeconds;
        _startPauseTxt.Text = Loc.Shared.FocusStart;
        SyncDisplay();
        ApplyTheme(ThemeManager.Shared.Current);
    }

    private void OnTick()
    {
        if (_remainingSeconds > 0)
        {
            _remainingSeconds--;
            SyncDisplay();
        }
        if (_remainingSeconds <= 0)
        {
            _running = false;
            _timer.Stop();
            _startPauseTxt.Text = Loc.Shared.FocusStart;
            SoundService.PlayChime();
            ApplyTheme(ThemeManager.Shared.Current);
        }
    }

    private void SyncDisplay()
    {
        int m = _remainingSeconds / 60;
        int s = _remainingSeconds % 60;
        _timeText.Text = string.Create(CultureInfo.InvariantCulture, $"{m:00}:{s:00}");
        int pct = _totalSeconds > 0 ? (int)Math.Round(_remainingSeconds * 100.0 / _totalSeconds) : 0;
        _ring.SetPercent(pct);
    }

    public void ApplyLanguage()
    {
        _headerText.Text = Loc.Shared.FocusTimerTitle;
        _headerText.FontFamily = AppFonts.Ui;
        _headerText.FontSize = AppFonts.Size(11, 2);
        _headerText.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 40;
        _startPauseTxt.Text = _running ? Loc.Shared.FocusPause : Loc.Shared.FocusStart;
        _startPauseTxt.FontFamily = AppFonts.Ui;
        _startPauseTxt.FontSize = AppFonts.Size(11, 1.5);
        _resetTxt.Text = Loc.Shared.FocusReset;
        _resetTxt.FontFamily = AppFonts.Ui;
        _resetTxt.FontSize = AppFonts.Size(11, 1.5);
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _headerText.Foreground = theme.TextMutedBrush;
        _timeText.Foreground = theme.TextPrimaryBrush;
        _ring.SetBrushes(theme.TrackBrush, theme.AccentBrush);

        foreach (var (mins, btn, txt) in _presets)
        {
            bool active = _totalSeconds == mins * 60;
            btn.SetAppearance(active ? theme.AccentGlowBrush : theme.PillBrush, active ? theme.AccentBorderBrush : theme.GlassBorderBrush);
            txt.Foreground = active ? theme.AccentBrush : theme.TextSecondaryBrush;
        }

        _startPauseBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush);
        _startPauseTxt.Foreground = theme.WhiteBrush;

        _resetBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        _resetTxt.Foreground = theme.TextSecondaryBrush;
    }

    private static TextBlock CreateBtnText(string text, double size) => new()
    {
        Text = text,
        FontFamily = AppFonts.ZenDots,
        FontSize = size,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };
}

/// <summary>
/// Live Glass Clipboard History widget displaying recent copied text snippets.
/// </summary>
internal sealed class ClipboardWidget : IThemedWidget
{
    private readonly ClipboardService _service = new();
    private readonly GlassCard _card;
    private readonly TextBlock _headerText;
    private readonly TextBlock _statusText;
    private readonly StackPanel _itemsHost;
    private readonly DispatcherQueueTimer _pollTimer;

    public FrameworkElement Element => _card;

    public ClipboardWidget(DispatcherQueue dispatcher)
    {
        _headerText = new TextBlock
        {
            Text = Loc.Shared.ClipboardTitle,
            FontFamily = AppFonts.ZenDots,
            FontSize = 10,
            CharacterSpacing = 50
        };
        _statusText = new TextBlock
        {
            FontSize = 10.5,
            FontWeight = FontWeights.Normal,
            Opacity = 0
        };

        var headerRow = new Grid();
        headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_headerText, 0);
        Grid.SetColumn(_statusText, 1);
        headerRow.Children.Add(_headerText);
        headerRow.Children.Add(_statusText);

        _itemsHost = new StackPanel { Spacing = 6 };

        var root = new StackPanel { Spacing = 8 };
        root.Children.Add(headerRow);
        root.Children.Add(_itemsHost);

        _card = new GlassCard(root, cornerRadius: 24, padding: new Thickness(16, 14, 16, 14));

        _pollTimer = dispatcher.CreateTimer();
        _pollTimer.Interval = TimeSpan.FromMilliseconds(900);
        _pollTimer.Tick += async (_, _) =>
        {
            if (await _service.PollAsync(dispatcher))
                RenderItems();
        };
        _pollTimer.Start();

        RenderItems();
        ApplyTheme(ThemeManager.Shared.Current);
    }

    private void RenderItems()
    {
        _itemsHost.Children.Clear();
        GlassTheme theme = ThemeManager.Shared.Current;

        if (_service.Items.Count == 0)
        {
            _itemsHost.Children.Add(new TextBlock
            {
                Text = Loc.Shared.ClipboardEmpty,
                FontSize = 11.5,
                Foreground = theme.TextMutedBrush,
                Margin = new Thickness(0, 8, 0, 8)
            });
            return;
        }

        int max = Math.Min(3, _service.Items.Count);
        for (int i = 0; i < max; i++)
        {
            string snippet = _service.Items[i].Replace('\r', ' ').Replace('\n', ' ');
            string raw = _service.Items[i];
            var lbl = new TextBlock
            {
                Text = snippet,
                FontSize = 11.5,
                Foreground = theme.TextPrimaryBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            var pill = new GlassPillButton(lbl, raw, 11, new Thickness(10, 0, 10, 0), height: 26, hoverScale: 1.02f, liftY: -1f)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            pill.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
            pill.Clicked += () =>
            {
                ClipboardService.CopyToClipboard(raw);
                _statusText.Text = Loc.Shared.ClipboardCopied;
                _statusText.Opacity = 1;
            };
            _itemsHost.Children.Add(pill);
        }
    }

    public void ApplyLanguage()
    {
        _headerText.Text = Loc.Shared.ClipboardTitle;
        _headerText.FontFamily = AppFonts.Ui;
        _headerText.FontSize = AppFonts.Size(11, 2);
        _headerText.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 40;
        _statusText.FontFamily = AppFonts.Ui;
        RenderItems();
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _headerText.Foreground = theme.TextMutedBrush;
        _statusText.Foreground = theme.AccentBrush;
        RenderItems();
    }
}

/// <summary>
/// Sleek compact floating pill showing live Clock + Now Playing or CPU/RAM stats.
/// </summary>
internal sealed class MiniPillWidget : IThemedWidget
{
    private readonly MediaSessionService _media = new();
    private readonly GlassCard _card;
    private readonly TextBlock _timeText;
    private readonly Border _dot;
    private readonly TextBlock _subText;

    public FrameworkElement Element => _card;

    public MiniPillWidget()
    {
        _timeText = new TextBlock
        {
            Text = "00:00",
            FontFamily = AppFonts.ZenDots,
            FontSize = 18,
            VerticalAlignment = VerticalAlignment.Center
        };
        _dot = new Border
        {
            Width = 6,
            Height = 6,
            CornerRadius = new CornerRadius(3),
            VerticalAlignment = VerticalAlignment.Center
        };
        _subText = new TextBlock
        {
            Text = Loc.Shared.BrandName,
            FontFamily = AppFonts.Brand,
            FontSize = 12,
            FontWeight = FontWeights.Normal,
            MaxWidth = 170,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(_timeText);
        row.Children.Add(_dot);
        row.Children.Add(_subText);

        _card = new GlassCard(row, cornerRadius: 24, padding: new Thickness(18, 12, 18, 12), interactiveHover: false);
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public async void RefreshAsync(DispatcherQueue dispatcher, TelemetrySnapshot? snap = null)
    {
        _timeText.Text = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
        MediaSnapshot m = await _media.QueryAsync(dispatcher);
        dispatcher.TryEnqueue(() =>
        {
            if (m.HasSession)
                _subText.Text = m.Title;
            else if (snap is { } s)
                _subText.Text = $"CPU {s.CpuPercent}% · RAM {s.RamPercent}%";
        });
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _timeText.Foreground = theme.TextPrimaryBrush;
        _dot.Background = theme.AccentBrush;
        _subText.Foreground = theme.TextSecondaryBrush;
    }

    public void ApplyLanguage()
    {
        _subText.FontFamily = AppFonts.Ui;
        if (_subText.Text is "NASSEQ" or "نسّق" or "Aura Glass")
        {
            _subText.Text = Loc.Shared.BrandName;
            _subText.FontFamily = AppFonts.Brand;
        }
    }
}
