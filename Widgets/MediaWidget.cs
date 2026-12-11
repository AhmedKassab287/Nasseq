using System;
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
/// Live Windows Now Playing glass card (SMTC) with album art and playback controls.
/// </summary>
internal sealed class MediaWidget : IThemedWidget
{
    private readonly MediaSessionService _service = new();
    private readonly GlassCard _card;
    private readonly Border _artWell;
    private readonly Image _artImage;
    private readonly FrameworkElement _fallbackMusicIcon;
    private readonly TextBlock _headerLabel;
    private readonly TextBlock _titleText;
    private readonly TextBlock _artistText;
    private readonly GlassPillButton _prevBtn;
    private readonly FrameworkElement _prevIcon;
    private readonly GlassPillButton _playPauseBtn;
    private readonly FrameworkElement _playIcon;
    private readonly FrameworkElement _pauseIcon;
    private readonly GlassPillButton _nextBtn;
    private readonly FrameworkElement _nextIcon;

    private readonly DispatcherQueue? _dispatcher = DispatcherQueue.GetForCurrentThread();
    private bool _isPlaying;

    public FrameworkElement Element => _card;

    public MediaWidget()
    {
        _headerLabel = new TextBlock
        {
            Text = Loc.Shared.MediaTitle,
            FontFamily = AppFonts.ZenDots,
            FontSize = 9.5,
            CharacterSpacing = 50
        };

        _fallbackMusicIcon = VectorIcons.MusicNote(22);
        _artImage = new Image
        {
            Stretch = Stretch.UniformToFill,
            Visibility = Visibility.Collapsed
        };
        var artHost = new Grid();
        artHost.Children.Add(_fallbackMusicIcon);
        artHost.Children.Add(_artImage);

        _artWell = new Border
        {
            Width = 56,
            Height = 56,
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            Child = artHost
        };

        _titleText = new TextBlock
        {
            Text = Loc.Shared.MediaIdleTitle,
            FontSize = 13.5,
            FontWeight = FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1
        };
        _artistText = new TextBlock
        {
            Text = Loc.Shared.MediaIdleArtist,
            FontSize = 11.5,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1
        };

        var infoStack = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center
        };
        infoStack.Children.Add(_headerLabel);
        infoStack.Children.Add(_titleText);
        infoStack.Children.Add(_artistText);

        _prevIcon = VectorIcons.PrevTrack(13);
        _prevBtn = new GlassPillButton(_prevIcon, "Previous", 16, width: 32, height: 32, hoverScale: 1.08f, liftY: -1f);
        _prevBtn.Clicked += async () => { await _service.PreviousAsync(); ScheduleDelayedRefresh(); };

        _playIcon = VectorIcons.Play(14);
        _pauseIcon = VectorIcons.Pause(14);
        _pauseIcon.Visibility = Visibility.Collapsed;
        var playHost = new Grid();
        playHost.Children.Add(_playIcon);
        playHost.Children.Add(_pauseIcon);

        _playPauseBtn = new GlassPillButton(playHost, "Play / Pause", 18, width: 36, height: 36, hoverScale: 1.10f, liftY: -1f);
        _playPauseBtn.Clicked += async () => { await _service.TogglePlayPauseAsync(); ScheduleDelayedRefresh(); };

        _nextIcon = VectorIcons.NextTrack(13);
        _nextBtn = new GlassPillButton(_nextIcon, "Next", 16, width: 32, height: 32, hoverScale: 1.08f, liftY: -1f);
        _nextBtn.Clicked += async () => { await _service.NextAsync(); ScheduleDelayedRefresh(); };

        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center
        };
        controls.Children.Add(_prevBtn);
        controls.Children.Add(_playPauseBtn);
        controls.Children.Add(_nextBtn);

        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(_artWell, 0);
        Grid.SetColumn(infoStack, 1);
        Grid.SetColumn(controls, 2);
        grid.Children.Add(_artWell);
        grid.Children.Add(infoStack);
        grid.Children.Add(controls);

        _card = new GlassCard(grid, cornerRadius: 24, padding: new Thickness(16, 14, 16, 14));
        ApplyTheme(ThemeManager.Shared.Current);
    }

    private async void ScheduleDelayedRefresh()
    {
        if (_dispatcher is null) return;
        await System.Threading.Tasks.Task.Delay(450);
        RefreshAsync(_dispatcher);
    }

    public async void RefreshAsync(DispatcherQueue dispatcher)
    {
        MediaSnapshot snap = await _service.QueryAsync(dispatcher);
        dispatcher.TryEnqueue(() =>
        {
            _titleText.Text = snap.Title;
            _artistText.Text = snap.Artist;
            _isPlaying = snap.IsPlaying;

            _playIcon.Visibility = _isPlaying ? Visibility.Collapsed : Visibility.Visible;
            _pauseIcon.Visibility = _isPlaying ? Visibility.Visible : Visibility.Collapsed;

            if (snap.Thumbnail is not null)
            {
                _artImage.Source = snap.Thumbnail;
                _artImage.Visibility = Visibility.Visible;
                _fallbackMusicIcon.Visibility = Visibility.Collapsed;
            }
            else
            {
                _artImage.Visibility = Visibility.Collapsed;
                _fallbackMusicIcon.Visibility = Visibility.Visible;
            }
        });
    }

    public void ApplyLanguage()
    {
        _headerLabel.Text = Loc.Shared.MediaTitle;
        _headerLabel.FontFamily = AppFonts.Ui;
        _headerLabel.FontSize = AppFonts.Size(11, 2);
        _headerLabel.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 40;
        _titleText.FontFamily = AppFonts.Ui;
        _titleText.FontSize = AppFonts.Size(13.5, 1);
        _artistText.FontFamily = AppFonts.Ui;
        _artistText.FontSize = AppFonts.Size(12, 1);
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _headerLabel.Foreground = theme.AccentBrush;
        _titleText.Foreground = theme.TextPrimaryBrush;
        _artistText.Foreground = theme.TextSecondaryBrush;

        _artWell.Background = theme.PillBrush;
        _artWell.BorderBrush = theme.GlassBorderBrush;
        VectorIcons.SetStroke(_fallbackMusicIcon, theme.AccentBrush);

        _prevBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        VectorIcons.SetStroke(_prevIcon, theme.TextPrimaryBrush);

        _playPauseBtn.SetAppearance(theme.AccentBrush, theme.AccentBorderBrush);
        VectorIcons.SetStroke(_playIcon, theme.WhiteBrush);
        VectorIcons.SetStroke(_pauseIcon, theme.WhiteBrush);

        _nextBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        VectorIcons.SetStroke(_nextIcon, theme.TextPrimaryBrush);
    }
}
