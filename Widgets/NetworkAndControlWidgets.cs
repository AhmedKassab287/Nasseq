using System;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Widgets;

/// <summary>
/// Live Network throughput card (Download / Upload speeds + activity bar).
/// </summary>
internal sealed class NetworkWidget : IThemedWidget
{
    private readonly GlassCard _card;
    private readonly TextBlock _headerText;
    private readonly TextBlock _downLabel;
    private readonly TextBlock _downValue;
    private readonly TextBlock _upLabel;
    private readonly TextBlock _upValue;
    private readonly Border _activityTrack;
    private readonly Border _activityFill;
    private double _ratio;

    public FrameworkElement Element => _card;

    public NetworkWidget()
    {
        _headerText = new TextBlock
        {
            Text = Loc.Shared.NetworkTitle,
            FontFamily = AppFonts.ZenDots,
            FontSize = 10,
            CharacterSpacing = 50
        };

        _downLabel = new TextBlock { Text = Loc.Shared.DownloadLabel, FontFamily = AppFonts.ZenDots, FontSize = 9 };
        _downValue = new TextBlock { Text = "0 KB/s", FontFamily = AppFonts.ZenDots, FontSize = 15 };
        _upLabel = new TextBlock { Text = Loc.Shared.UploadLabel, FontFamily = AppFonts.ZenDots, FontSize = 9 };
        _upValue = new TextBlock { Text = "0 KB/s", FontFamily = AppFonts.ZenDots, FontSize = 15 };

        var downCol = new StackPanel { Spacing = 2 };
        downCol.Children.Add(_downLabel);
        downCol.Children.Add(_downValue);

        var upCol = new StackPanel { Spacing = 2 };
        upCol.Children.Add(_upLabel);
        upCol.Children.Add(_upValue);

        var cols = new Grid { ColumnSpacing = 12 };
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(downCol, 0);
        Grid.SetColumn(upCol, 1);
        cols.Children.Add(downCol);
        cols.Children.Add(upCol);

        _activityFill = new Border { Height = 6, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        _activityTrack = new Border { Height = 6, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Stretch, Child = _activityFill };
        _activityTrack.SizeChanged += (_, _) => SyncBar();

        var root = new StackPanel { Spacing = 10 };
        root.Children.Add(_headerText);
        root.Children.Add(cols);
        root.Children.Add(_activityTrack);

        _card = new GlassCard(root, cornerRadius: 24, padding: new Thickness(16, 14, 16, 14));
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void Update(NetworkSnapshot snap)
    {
        _downValue.Text = snap.DownloadText;
        _upValue.Text = snap.UploadText;
        _ratio = Math.Clamp(snap.ActivityPercent / 100.0, 0.06, 1.0);
        SyncBar();
    }

    private void SyncBar()
    {
        if (_activityTrack.ActualWidth <= 0)
            return;
        _activityFill.Width = Math.Max(10, _activityTrack.ActualWidth * _ratio);
    }

    public void ApplyLanguage()
    {
        var uiFont = AppFonts.Ui;
        _headerText.Text = Loc.Shared.NetworkTitle;
        _headerText.FontFamily = uiFont;
        _headerText.FontSize = AppFonts.Size(11, 2);
        _headerText.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 40;
        _downLabel.Text = Loc.Shared.DownloadLabel;
        _downLabel.FontFamily = uiFont;
        _downLabel.FontSize = AppFonts.Size(10.5, 1.5);
        _upLabel.Text = Loc.Shared.UploadLabel;
        _upLabel.FontFamily = uiFont;
        _upLabel.FontSize = AppFonts.Size(10.5, 1.5);
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _headerText.Foreground = theme.TextMutedBrush;
        _downLabel.Foreground = theme.AccentBrush;
        _downValue.Foreground = theme.TextPrimaryBrush;
        _upLabel.Foreground = theme.TextMutedBrush;
        _upValue.Foreground = theme.TextSecondaryBrush;
        _activityTrack.Background = theme.TrackBrush;
        _activityFill.Background = theme.AccentBrush;
    }
}

/// <summary>
/// Quick Control Center card with live Windows Master Volume slider, Mute, and quick toggles.
/// </summary>
internal sealed class QuickControlWidget : IThemedWidget
{
    private readonly GlassCard _card;
    private readonly TextBlock _headerText;
    private readonly GlassPillButton _muteBtn;
    private readonly FrameworkElement _volIcon;
    private readonly FrameworkElement _muteIcon;
    private readonly Slider _volumeSlider;
    private readonly TextBlock _volumePctText;

    private readonly GlassPillButton _wifiBtn;
    private readonly FrameworkElement? _wifiIcon;
    private readonly TextBlock _wifiText;

    private readonly GlassPillButton _btBtn;
    private readonly FrameworkElement? _btIcon;
    private readonly TextBlock _btText;

    private readonly GlassPillButton _displayBtn;
    private readonly TextBlock _displayText;

    private readonly GlassPillButton _focusBtn;
    private readonly TextBlock _focusText;

    private bool _isUpdatingSlider;
    private bool _muted;

    public FrameworkElement Element => _card;

    public QuickControlWidget()
    {
        _headerText = new TextBlock
        {
            Text = Loc.Shared.QuickControlTitle,
            FontFamily = AppFonts.ZenDots,
            FontSize = 10,
            CharacterSpacing = 50
        };

        _volIcon = VectorIcons.Volume(14);
        _muteIcon = VectorIcons.VolumeMute(14);
        _muteIcon.Visibility = Visibility.Collapsed;
        var iconHost = new Grid();
        iconHost.Children.Add(_volIcon);
        iconHost.Children.Add(_muteIcon);

        _muteBtn = new GlassPillButton(iconHost, "Mute / Unmute", 15, width: 30, height: 30, hoverScale: 1.08f, liftY: -1f);
        _muteBtn.Clicked += () =>
        {
            _muted = SystemControlsService.ToggleMute();
            UpdateMuteIcon();
        };

        _volumeSlider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = 50,
            VerticalAlignment = VerticalAlignment.Center
        };
        _volumeSlider.ValueChanged += (_, args) =>
        {
            if (_isUpdatingSlider)
                return;
            int val = (int)Math.Round(args.NewValue);
            _volumePctText.Text = $"{val}%";
            SystemControlsService.SetMasterVolume(val);
        };

        _volumePctText = new TextBlock
        {
            Text = "50%",
            FontFamily = AppFonts.ZenDots,
            FontSize = 10.5,
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 38,
            TextAlignment = TextAlignment.Right
        };

        var volRow = new Grid { ColumnSpacing = 8 };
        volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_muteBtn, 0);
        Grid.SetColumn(_volumeSlider, 1);
        Grid.SetColumn(_volumePctText, 2);
        volRow.Children.Add(_muteBtn);
        volRow.Children.Add(_volumeSlider);
        volRow.Children.Add(_volumePctText);

        (_wifiBtn, _wifiIcon, _wifiText) = CreateActionPill(VectorIcons.Wifi(13), Loc.Shared.WifiBtn, "ms-settings:network-wifi");
        (_btBtn, _btIcon, _btText) = CreateActionPill(VectorIcons.Bluetooth(13), Loc.Shared.BluetoothBtn, "ms-settings:bluetooth");
        (_displayBtn, _, _displayText) = CreateActionPill(null, Loc.Shared.DisplayBtn, "ms-settings:display");
        (_focusBtn, _, _focusText) = CreateActionPill(null, Loc.Shared.FocusBtn, "ms-settings:quiethours");

        var actionsGrid = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        actionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actionsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        actionsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        Grid.SetRow(_wifiBtn, 0); Grid.SetColumn(_wifiBtn, 0);
        Grid.SetRow(_btBtn, 0); Grid.SetColumn(_btBtn, 1);
        Grid.SetRow(_displayBtn, 1); Grid.SetColumn(_displayBtn, 0);
        Grid.SetRow(_focusBtn, 1); Grid.SetColumn(_focusBtn, 1);
        actionsGrid.Children.Add(_wifiBtn);
        actionsGrid.Children.Add(_btBtn);
        actionsGrid.Children.Add(_displayBtn);
        actionsGrid.Children.Add(_focusBtn);

        var root = new StackPanel { Spacing = 8 };
        root.Children.Add(_headerText);
        root.Children.Add(volRow);
        root.Children.Add(actionsGrid);

        _card = new GlassCard(root, cornerRadius: 24, padding: new Thickness(16, 14, 16, 14));
        RefreshVolume();
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void RefreshVolume()
    {
        var (pct, muted) = SystemControlsService.GetMasterVolume();
        _muted = muted;
        _isUpdatingSlider = true;
        _volumeSlider.Value = pct;
        _volumePctText.Text = $"{pct}%";
        _isUpdatingSlider = false;
        UpdateMuteIcon();
    }

    private void UpdateMuteIcon()
    {
        if (_volIcon is not null) _volIcon.Visibility = _muted ? Visibility.Collapsed : Visibility.Visible;
        if (_muteIcon is not null) _muteIcon.Visibility = _muted ? Visibility.Visible : Visibility.Collapsed;
    }

    public void ApplyLanguage()
    {
        var uiFont = AppFonts.Ui;
        double btnSize = AppFonts.Size(11.5, 1.5);
        _headerText.Text = Loc.Shared.QuickControlTitle;
        _headerText.FontFamily = uiFont;
        _headerText.FontSize = AppFonts.Size(11, 2);
        _headerText.CharacterSpacing = Loc.Shared.IsArabic ? 0 : 40;
        _wifiText.Text = Loc.Shared.WifiBtn;
        _wifiText.FontFamily = uiFont;
        _wifiText.FontSize = btnSize;
        _btText.Text = Loc.Shared.BluetoothBtn;
        _btText.FontFamily = uiFont;
        _btText.FontSize = btnSize;
        _displayText.Text = Loc.Shared.DisplayBtn;
        _displayText.FontFamily = uiFont;
        _displayText.FontSize = btnSize;
        _focusText.Text = Loc.Shared.FocusBtn;
        _focusText.FontFamily = uiFont;
        _focusText.FontSize = btnSize;
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _card.ApplyTheme(theme);
        _headerText.Foreground = theme.TextMutedBrush;
        _volumePctText.Foreground = theme.TextPrimaryBrush;
        _volumeSlider.Foreground = theme.AccentBrush;

        _muteBtn.SetAppearance(_muted ? theme.AccentGlowBrush : theme.PillBrush, _muted ? theme.AccentBorderBrush : theme.GlassBorderBrush);
        VectorIcons.SetStroke(_volIcon, theme.TextPrimaryBrush);
        VectorIcons.SetStroke(_muteIcon, theme.AccentBrush);

        StylePill(_wifiBtn, _wifiIcon, _wifiText, theme);
        StylePill(_btBtn, _btIcon, _btText, theme);
        StylePill(_displayBtn, null, _displayText, theme);
        StylePill(_focusBtn, null, _focusText, theme);
    }

    private static void StylePill(GlassPillButton btn, FrameworkElement? icon, TextBlock lbl, GlassTheme theme)
    {
        btn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        lbl.Foreground = theme.TextSecondaryBrush;
        if (icon is not null)
            VectorIcons.SetStroke(icon, theme.AccentBrush);
    }

    private static (GlassPillButton btn, FrameworkElement? icon, TextBlock lbl) CreateActionPill(FrameworkElement? icon, string text, string uri)
    {
        var lbl = new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        UIElement content;
        if (icon is not null)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
            row.Children.Add(icon);
            row.Children.Add(lbl);
            content = row;
        }
        else
        {
            content = lbl;
        }

        var btn = new GlassPillButton(content, text, cornerRadius: 13, padding: new Thickness(8, 0, 8, 0), height: 28, hoverScale: 1.04f, liftY: -1f);
        btn.Clicked += () =>
        {
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
        };
        return (btn, icon, lbl);
    }
}
