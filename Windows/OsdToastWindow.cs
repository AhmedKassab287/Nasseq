using System;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Windows;

/// <summary>
/// Non-intrusive, click-through glass capsule OSD toast for instant feedback when
/// pressing global hotkeys (Mic Mute, Volume Mute, Media Switch, Widget Toggles) inside games or apps.
/// </summary>
internal sealed class OsdToastWindow : Window
{
    private readonly nint _handle;
    private readonly CustomAcrylicBackdrop _backdrop;
    private readonly DispatcherQueueTimer _hideTimer;
    private readonly Border _iconWell;
    private readonly Grid _iconHost;
    private readonly TextBlock _label;
    private readonly Border _pill;
    private readonly Border _outerShell;

    private GlassTheme _theme;

    public OsdToastWindow()
    {
        Title = "Nasseq OSD";
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _theme = ThemeManager.Shared.Current;
        _backdrop = new CustomAcrylicBackdrop(_theme);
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

        long ex = NativeMethods.GetWindowLongPtr(_handle, NativeMethods.ExtendedStyle).ToInt64();
        NativeMethods.SetWindowLongPtr(_handle, NativeMethods.ExtendedStyle, (nint)(ex | 0x08000000L /* WS_EX_NOACTIVATE */ | 0x00000020L /* WS_EX_TRANSPARENT */ | 0x00000080L /* WS_EX_TOOLWINDOW */));

        _iconHost = new Grid { Width = 18, Height = 18 };
        _iconWell = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Child = _iconHost
        };

        _label = new TextBlock
        {
            FontFamily = AppFonts.Ui,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1
        };

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(_iconWell);
        row.Children.Add(_label);

        _pill = new Border
        {
            Margin = new Thickness(1.5),
            CornerRadius = new CornerRadius(22.5),
            BorderThickness = new Thickness(1.6),
            Padding = new Thickness(14, 4, 16, 4),
            Background = new SolidColorBrush(Colors.Transparent),
            Child = row
        };

        _outerShell = new Border
        {
            CornerRadius = new CornerRadius(24),
            BorderThickness = new Thickness(0),
            Child = _pill
        };

        Content = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            UseLayoutRounding = true,
            Children = { _outerShell }
        };

        _hideTimer = DispatcherQueue.CreateTimer();
        _hideTimer.Interval = TimeSpan.FromMilliseconds(1450);
        _hideTimer.IsRepeating = false;
        _hideTimer.Tick += (_, _) => AppWindow.Hide();

        ThemeManager.Shared.ThemeChanged += t => DispatcherQueue.TryEnqueue(() => ApplyTheme(t));
        ApplyTheme(_theme);
    }

    public void ShowToast(string message, FrameworkElement icon, bool highlightAccent)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _iconHost.Children.Clear();
            VectorIcons.SetStroke(icon, highlightAccent ? _theme.WhiteBrush : _theme.AccentBrush);
            _iconHost.Children.Add(icon);
            _iconWell.Background = highlightAccent ? _theme.AccentBrush : _theme.AccentGlowBrush;

            _label.Text = message;
            _label.FontFamily = AppFonts.Ui;
            _label.Foreground = _theme.TextPrimaryBrush;

            NativeMethods.GetCursorWorkArea(out int workLeft, out int workTop, out int workWidth, out int _);
            double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;
            int w = (int)Math.Round(276 * scale);
            int h = (int)Math.Round(48 * scale);
            int x = workLeft + (workWidth - w) / 2;
            int y = workTop + (int)Math.Round(28 * scale);

            AppWindow.MoveAndResize(new RectInt32(x, y, w, h));
            AppWindow.Show(false);
            NativeMethods.ApplyRoundedGlassFrame(_handle, w, h, (int)Math.Round(24 * scale));

            _hideTimer.Stop();
            _hideTimer.Start();
        });
    }

    private void ApplyTheme(GlassTheme theme)
    {
        _theme = theme;
        _backdrop.UpdateTheme(theme);
        _outerShell.Background = theme.CardFillBrush;
        _pill.Background = new SolidColorBrush(Colors.Transparent);
        _pill.BorderBrush = theme.AccentBorderBrush;
        _label.Foreground = theme.TextPrimaryBrush;
    }
}
