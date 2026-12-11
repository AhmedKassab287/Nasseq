using System;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;
using WinUI.Widgets;
using VirtualKey = Windows.System.VirtualKey;

namespace WinUI.Windows;

/// <summary>
/// Fullscreen Apple-StandBy inspired Liquid-Glass Lock / Idle Screen showing giant Clock,
/// Date, Live Weather, Now Playing controls, Telemetry, and instant Wake or Windows Lock (Win+L).
/// </summary>
internal sealed class StandByWindow : Window
{
    private readonly nint _handle;
    private readonly CustomAcrylicBackdrop _backdrop;
    private readonly DispatcherQueueTimer _timer;
    private readonly SystemTelemetry _telemetry = new();
    private readonly WeatherService _weatherService = new();
    private readonly MediaSessionService _mediaService = new();

    private readonly Grid _root;
    private readonly TextBlock _clockTxt;
    private readonly TextBlock _secTxt;
    private readonly TextBlock _dateTxt;
    private readonly TextBlock _weatherTxt;
    private readonly TextBlock _statsTxt;
    private readonly TextBlock _mediaTitleTxt;
    private readonly TextBlock _mediaArtistTxt;
    private readonly GlassPillButton _prevBtn;
    private readonly FrameworkElement _prevIcon;
    private readonly GlassPillButton _playBtn;
    private readonly FrameworkElement _playIcon;
    private readonly GlassPillButton _nextBtn;
    private readonly FrameworkElement _nextIcon;
    private readonly GlassPillButton _wakeBtn;
    private readonly TextBlock _wakeTxt;
    private readonly GlassPillButton _winLockBtn;
    private readonly TextBlock _winLockTxt;
    private readonly GlassCard _mediaCard;
    private readonly GlassCard _clockCard;

    public StandByWindow()
    {
        Title = "Nasseq StandBy";
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _backdrop = new CustomAcrylicBackdrop(ThemeManager.Shared.Current);
        SystemBackdrop = _backdrop;

        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = false;
        presenter.IsMinimizable = false;
        presenter.IsMaximizable = false;
        presenter.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        NativeMethods.InstallBorderlessSubclass(_handle);

        var brandMark = VectorIcons.NasseqMark(28);
        var brandTxt = new TextBlock
        {
            Text = Loc.Shared.BrandName,
            FontFamily = AppFonts.Brand,
            FontSize = 18,
            VerticalAlignment = VerticalAlignment.Center
        };
        var brandRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        brandRow.Children.Add(brandMark);
        brandRow.Children.Add(brandTxt);

        _clockTxt = new TextBlock { FontFamily = AppFonts.ZenDots, FontSize = 96, LineHeight = 100 };
        _secTxt = new TextBlock { FontFamily = AppFonts.ZenDots, FontSize = 24, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 0, 14) };
        var timeRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        timeRow.Children.Add(_clockTxt);
        timeRow.Children.Add(_secTxt);

        _dateTxt = new TextBlock { FontFamily = AppFonts.Ui, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center };
        _weatherTxt = new TextBlock { FontFamily = AppFonts.Ui, FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center };
        _statsTxt = new TextBlock { FontFamily = AppFonts.ZenDots, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center };

        var clockStack = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        clockStack.Children.Add(brandRow);
        clockStack.Children.Add(timeRow);
        clockStack.Children.Add(_dateTxt);
        clockStack.Children.Add(_weatherTxt);
        clockStack.Children.Add(_statsTxt);
        _clockCard = new GlassCard(clockStack, cornerRadius: 32, padding: new Thickness(44, 34, 44, 34), interactiveHover: false, elevated: true);

        _mediaTitleTxt = new TextBlock { FontFamily = AppFonts.Ui, FontSize = 16, FontWeight = FontWeights.Normal, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis };
        _mediaArtistTxt = new TextBlock { FontFamily = AppFonts.Ui, FontSize = 13, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis };
        var mediaInfo = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        mediaInfo.Children.Add(_mediaTitleTxt);
        mediaInfo.Children.Add(_mediaArtistTxt);

        _prevIcon = VectorIcons.PrevTrack(16);
        _prevBtn = new GlassPillButton(_prevIcon, "Previous", 18, width: 38, height: 38);
        _prevBtn.Clicked += async () => await _mediaService.PreviousAsync();

        _playIcon = VectorIcons.Play(18);
        _playBtn = new GlassPillButton(_playIcon, "Play / Pause", 21, width: 44, height: 44);
        _playBtn.Clicked += async () => await _mediaService.TogglePlayPauseAsync();

        _nextIcon = VectorIcons.NextTrack(16);
        _nextBtn = new GlassPillButton(_nextIcon, "Next", 18, width: 38, height: 38);
        _nextBtn.Clicked += async () => await _mediaService.NextAsync();

        var mediaRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        mediaRow.Children.Add(mediaInfo);
        mediaRow.Children.Add(_prevBtn);
        mediaRow.Children.Add(_playBtn);
        mediaRow.Children.Add(_nextBtn);
        _mediaCard = new GlassCard(mediaRow, cornerRadius: 24, padding: new Thickness(24, 16, 24, 16), interactiveHover: false);

        _wakeTxt = new TextBlock { Text = Loc.Shared.StandByUnlockBtn, FontFamily = AppFonts.Ui, FontSize = 13 };
        _wakeBtn = new GlassPillButton(_wakeTxt, Loc.Shared.StandByUnlockBtn, 16, new Thickness(22, 0, 22, 0), height: 42);
        _wakeBtn.Clicked += Dismiss;

        _winLockTxt = new TextBlock { Text = Loc.Shared.StandByWinLockBtn, FontFamily = AppFonts.Ui, FontSize = 13 };
        _winLockBtn = new GlassPillButton(_winLockTxt, Loc.Shared.StandByWinLockBtn, 16, new Thickness(22, 0, 22, 0), height: 42);
        _winLockBtn.Clicked += () =>
        {
            Dismiss();
            NativeMethods.LockWorkStation();
        };

        var actionsRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center };
        actionsRow.Children.Add(_wakeBtn);
        actionsRow.Children.Add(_winLockBtn);

        var centerStack = new StackPanel
        {
            Spacing = 22,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        centerStack.Children.Add(_clockCard);
        centerStack.Children.Add(_mediaCard);
        centerStack.Children.Add(actionsRow);

        _root = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            IsTabStop = true,
            UseLayoutRounding = true,
            Children = { centerStack }
        };
        _root.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is VirtualKey.Escape or VirtualKey.Space or VirtualKey.Enter)
            {
                Dismiss();
                e.Handled = true;
            }
        };

        Content = _root;

        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => UpdateLiveInfo();

        ThemeManager.Shared.ThemeChanged += t => DispatcherQueue.TryEnqueue(() => ApplyTheme(t));
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public async void ShowStandBy()
    {
        NativeMethods.GetPrimaryScreenBounds(out int left, out int top, out int width, out int height);
        AppWindow.MoveAndResize(new RectInt32(left, top, width, height));
        AppWindow.Show(true);
        NativeMethods.ApplyBorderlessGlassFrame(_handle);
        Activate();
        _root.Focus(FocusState.Programmatic);

        _wakeTxt.Text = Loc.Shared.StandByUnlockBtn; _wakeTxt.FontFamily = AppFonts.Ui;
        _winLockTxt.Text = Loc.Shared.StandByWinLockBtn; _winLockTxt.FontFamily = AppFonts.Ui;
        UpdateLiveInfo();
        _timer.Start();
        MotionHelper.AnimateEntrance(_root, fromOffsetY: 16f, durationMs: 220);

        WeatherSnapshot w = await _weatherService.GetAsync();
        if (w.IsAvailable)
            DispatcherQueue.TryEnqueue(() => _weatherTxt.Text = $"{w.City} · {w.TempC}°C · {WeatherService.DescribeCode(w.WeatherCode)}");
    }

    public void Dismiss()
    {
        _timer.Stop();
        AppWindow.Hide();
    }

    private async void UpdateLiveInfo()
    {
        DateTime now = DateTime.Now;
        _clockTxt.Text = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        _secTxt.Text = now.ToString("ss", CultureInfo.InvariantCulture);
        _dateTxt.Text = now.ToString("dddd · dd MMM yyyy", Loc.Shared.IsArabic ? new CultureInfo("ar-SA") : CultureInfo.InvariantCulture);
        _dateTxt.FontFamily = AppFonts.Ui;

        TelemetrySnapshot snap = _telemetry.Sample();
        _statsTxt.Text = $"CPU {snap.CpuPercent}%  ·  RAM {snap.RamPercent}%  ·  BAT {snap.BatteryPercent}%";

        MediaSnapshot m = await _mediaService.QueryAsync(DispatcherQueue);
        _mediaTitleTxt.Text = m.HasSession ? m.Title : Loc.Shared.MediaIdleTitle;
        _mediaArtistTxt.Text = m.HasSession ? m.Artist : Loc.Shared.MediaIdleArtist;
        _mediaTitleTxt.FontFamily = AppFonts.Ui;
        _mediaArtistTxt.FontFamily = AppFonts.Ui;
    }

    private void ApplyTheme(GlassTheme theme)
    {
        _backdrop.UpdateTheme(theme);
        _clockCard.ApplyTheme(theme);
        _mediaCard.ApplyTheme(theme);
        _clockTxt.Foreground = theme.TextPrimaryBrush;
        _secTxt.Foreground = theme.AccentBrush;
        _dateTxt.Foreground = theme.TextSecondaryBrush;
        _weatherTxt.Foreground = theme.AccentBrush;
        _statsTxt.Foreground = theme.TextMutedBrush;
        _mediaTitleTxt.Foreground = theme.TextPrimaryBrush;
        _mediaArtistTxt.Foreground = theme.TextSecondaryBrush;

        _prevBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        VectorIcons.SetStroke(_prevIcon, theme.TextPrimaryBrush);
        _playBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush);
        VectorIcons.SetStroke(_playIcon, theme.WhiteBrush);
        _nextBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        VectorIcons.SetStroke(_nextIcon, theme.TextPrimaryBrush);

        _wakeBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush);
        _wakeTxt.Foreground = theme.WhiteBrush;
        _winLockBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        _winLockTxt.Foreground = theme.TextPrimaryBrush;
    }
}
