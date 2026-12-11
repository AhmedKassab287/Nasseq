using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Graphics;
using Windows.UI;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;
using VirtualKey = Windows.System.VirtualKey;

namespace WinUI.Windows;

/// <summary>
/// Circular Liquid-Glass Media Player Switcher (YouTube, Spotify, Chrome, Brave, VLC, etc.)
/// triggered via custom global hotkey or tray, with spring orbit physics and Changa/Zen Dots typography.
/// </summary>
internal sealed class MediaSwitcherWindow : Window
{
    private const int LogicalSize = 440;
    private const int OrbitRadius = 148;
    private const int BubbleSize = 62;
    private const int HaloSize = 78;
    private const int CoreSize = 196;

    private readonly nint _handle;
    private readonly MediaSessionService _mediaService = new();
    private readonly CustomAcrylicBackdrop _backdrop;
    private readonly DispatcherQueueTimer _holdTimer;

    private readonly Grid _root;
    private readonly Canvas _canvas;
    private readonly Canvas _orbitCanvas = new() { Width = LogicalSize, Height = LogicalSize };
    private readonly Border _outerGlassRim;
    private readonly Border _orbitRingBorder;
    private readonly Border _selectionHalo;
    private readonly Border _centerCore;
    private readonly Border _centerArtWell;
    private readonly Image _centerArtImage;
    private readonly FrameworkElement _centerFallbackIcon;
    private readonly TextBlock _titleText;
    private readonly Border _appPill;
    private readonly TextBlock _appText;
    private readonly TextBlock _hintText;

    private readonly List<MediaBubble> _bubbles = [];
    private IReadOnlyList<MediaSessionItem> _sessions = [];
    private int _selected;
    private bool _holdModifier;
    private RectInt32 _lastBounds;

    public event Action<string>? SwitchedPlayer;

    public MediaSwitcherWindow()
    {
        Title = "Nasseq Media Switcher";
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

        _canvas = new Canvas { Width = LogicalSize, Height = LogicalSize };

        _outerGlassRim = new Border
        {
            Width = LogicalSize - 4,
            Height = LogicalSize - 4,
            CornerRadius = new CornerRadius((LogicalSize - 4) / 2.0),
            BorderThickness = new Thickness(1.5),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(_outerGlassRim, 2);
        Canvas.SetTop(_outerGlassRim, 2);

        int orbitDia = OrbitRadius * 2;
        _orbitRingBorder = new Border
        {
            Width = orbitDia,
            Height = orbitDia,
            CornerRadius = new CornerRadius(OrbitRadius),
            BorderThickness = new Thickness(1),
            Opacity = 0.36,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(_orbitRingBorder, (LogicalSize - orbitDia) / 2.0);
        Canvas.SetTop(_orbitRingBorder, (LogicalSize - orbitDia) / 2.0);

        _selectionHalo = new Border
        {
            Width = HaloSize,
            Height = HaloSize,
            CornerRadius = new CornerRadius(HaloSize / 2.0),
            BorderThickness = new Thickness(2),
            Opacity = 0,
            IsHitTestVisible = false
        };

        _centerFallbackIcon = VectorIcons.MusicNote(22);
        _centerArtImage = new Image { Stretch = Stretch.UniformToFill, Visibility = Visibility.Collapsed };
        var artHost = new Grid();
        artHost.Children.Add(_centerFallbackIcon);
        artHost.Children.Add(_centerArtImage);

        _centerArtWell = new Border
        {
            Width = 52,
            Height = 52,
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = artHost
        };

        _titleText = new TextBlock
        {
            FontFamily = AppFonts.Ui,
            FontSize = 13,
            FontWeight = FontWeights.Normal,
            MaxWidth = CoreSize - 32,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        _appText = new TextBlock
        {
            FontFamily = AppFonts.Ui,
            FontSize = 10,
            TextAlignment = TextAlignment.Center
        };

        _appPill = new Border
        {
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(9, 2, 9, 2),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = _appText
        };

        _hintText = new TextBlock
        {
            Text = Loc.Shared.MediaSwitcherHint,
            FontFamily = AppFonts.Ui,
            FontSize = 9.5,
            MaxWidth = CoreSize - 24,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Opacity = 0.78
        };

        var coreStack = new StackPanel
        {
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        coreStack.Children.Add(_centerArtWell);
        coreStack.Children.Add(_titleText);
        coreStack.Children.Add(_appPill);
        coreStack.Children.Add(_hintText);

        _centerCore = new Border
        {
            Width = CoreSize,
            Height = CoreSize,
            CornerRadius = new CornerRadius(CoreSize / 2.0),
            BorderThickness = new Thickness(1.25),
            Padding = new Thickness(14),
            Child = coreStack
        };
        Canvas.SetLeft(_centerCore, (LogicalSize - CoreSize) / 2.0);
        Canvas.SetTop(_centerCore, (LogicalSize - CoreSize) / 2.0);

        _canvas.Children.Add(_outerGlassRim);
        _canvas.Children.Add(_orbitRingBorder);
        _canvas.Children.Add(_selectionHalo);
        _canvas.Children.Add(_orbitCanvas);
        _canvas.Children.Add(_centerCore);

        _root = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            IsTabStop = true,
            Children = { _canvas }
        };
        _root.PreviewKeyDown += OnKeyDown;
        _root.PointerWheelChanged += (_, e) =>
        {
            if (_sessions.Count == 0) return;
            int delta = e.GetCurrentPoint(_root).Properties.MouseWheelDelta;
            Move(delta > 0 ? -1 : 1);
            e.Handled = true;
        };

        Content = _root;
        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated)
            {
                Dismiss();
            }
            else if (_lastBounds.Width > 0)
            {
                NativeMethods.ApplyCircularGlassFrame(_handle, _lastBounds.Width);
            }
        };
        ThemeManager.Shared.ThemeChanged += t => DispatcherQueue.TryEnqueue(() => ApplyTheme(t));
        _holdTimer = DispatcherQueue.CreateTimer();
        _holdTimer.Interval = TimeSpan.FromMilliseconds(16);
        _holdTimer.Tick += (_, _) => CheckModifierReleased();
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public async void OpenOrStep(bool holdModifier = false)
    {
        if (AppWindow.IsVisible && _sessions.Count > 0)
        {
            _holdModifier = _holdModifier || holdModifier;
            Move(1);
            Activate();
            if (_holdModifier)
                _holdTimer.Start();
            return;
        }

        _holdModifier = holdModifier;
        _sessions = await _mediaService.GetAllSessionsAsync(DispatcherQueue);
        _selected = 0;
        for (int i = 0; i < _sessions.Count; i++)
        {
            if (_sessions[i].IsSelected)
            {
                _selected = (_sessions.Count > 1) ? (i + 1) % _sessions.Count : i;
                break;
            }
        }

        if (_holdModifier && _sessions.Count > 0 && !IsHoldKeyDown())
        {
            _holdModifier = false;
            await CommitSelectionAsync(_selected);
            return;
        }

        RenderBubbles();
        ApplyTheme(ThemeManager.Shared.Current);
        ShowCentered();

        if (_holdModifier && _sessions.Count > 0)
            _holdTimer.Start();
    }

    private void RenderBubbles()
    {
        _orbitCanvas.Children.Clear();
        _bubbles.Clear();

        if (_sessions.Count == 0)
        {
            _selectionHalo.Opacity = 0;
            _centerArtImage.Visibility = Visibility.Collapsed;
            _centerFallbackIcon.Visibility = Visibility.Visible;
            _titleText.Text = Loc.Shared.MediaSwitcherEmpty;
            _appText.Text = Loc.Shared.BrandName;
            return;
        }

        double step = Math.PI * 2.0 / _sessions.Count;
        double start = -Math.PI / 2.0;

        for (int i = 0; i < _sessions.Count; i++)
        {
            var s = _sessions[i];
            double angle = start + step * i;
            double cx = LogicalSize / 2.0 + OrbitRadius * Math.Cos(angle);
            double cy = LogicalSize / 2.0 + OrbitRadius * Math.Sin(angle);

            FrameworkElement? content = null;
            if (s.Thumbnail is not null)
            {
                content = new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(12),
                    Child = new Image { Source = s.Thumbnail, Stretch = Stretch.UniformToFill }
                };
            }
            else
            {
                content = VectorIcons.MusicNote(20);
            }

            var bubble = new Border
            {
                Width = BubbleSize,
                Height = BubbleSize,
                CornerRadius = new CornerRadius(BubbleSize / 2.0),
                BorderThickness = new Thickness(1.25),
                Child = content
            };

            int idx = i;
            bubble.PointerEntered += (_, _) =>
            {
                _selected = idx;
                UpdateSelection();
            };
            bubble.PointerPressed += async (_, e) =>
            {
                if (e.GetCurrentPoint(bubble).Properties.IsLeftButtonPressed)
                    await CommitSelectionAsync(idx);
            };

            Canvas.SetLeft(bubble, cx - BubbleSize / 2.0);
            Canvas.SetTop(bubble, cy - BubbleSize / 2.0);
            _orbitCanvas.Children.Add(bubble);
            _bubbles.Add(new MediaBubble(bubble, content, cx, cy));
        }

        UpdateSelection();
    }

    private void UpdateSelection()
    {
        GlassTheme theme = ThemeManager.Shared.Current;
        if (_sessions.Count == 0 || _selected < 0 || _selected >= _sessions.Count)
            return;

        MediaSessionItem sel = _sessions[_selected];
        _titleText.Text = sel.Title;
        string state = sel.IsPlaying ? Loc.Shared.MediaPlayingBadge : Loc.Shared.MediaPausedBadge;
        _appText.Text = $"{sel.AppName} · {state}";

        if (sel.Thumbnail is not null)
        {
            _centerArtImage.Source = sel.Thumbnail;
            _centerArtImage.Visibility = Visibility.Visible;
            _centerFallbackIcon.Visibility = Visibility.Collapsed;
        }
        else
        {
            _centerArtImage.Visibility = Visibility.Collapsed;
            _centerFallbackIcon.Visibility = Visibility.Visible;
        }

        for (int i = 0; i < _bubbles.Count; i++)
        {
            bool active = i == _selected;
            _bubbles[i].Outer.Background = active ? theme.AccentGlowBrush : theme.PillBrush;
            _bubbles[i].Outer.BorderBrush = active ? theme.AccentBorderBrush : theme.GlassBorderBrush;
            if (_bubbles[i].Content is FrameworkElement fe && fe is Viewbox)
                VectorIcons.SetStroke(fe, active ? theme.WhiteBrush : theme.TextSecondaryBrush);
        }

        var b = _bubbles[_selected];
        double targetX = b.CenterX - HaloSize / 2.0;
        double targetY = b.CenterY - HaloSize / 2.0;
        _selectionHalo.Opacity = 1;
        MotionHelper.GlideOffsetSpring(_selectionHalo, targetX, targetY);
    }

    private void Move(int delta)
    {
        if (_sessions.Count == 0)
            return;
        _selected = ((_selected + delta) % _sessions.Count + _sessions.Count) % _sessions.Count;
        UpdateSelection();
    }

    private async Task CommitSelectionAsync(int index)
    {
        if (index < 0 || index >= _sessions.Count)
        {
            Dismiss();
            return;
        }

        MediaSessionItem chosen = _sessions[index];
        Dismiss();
        string? switched = await _mediaService.SwitchToSessionAsync(chosen.SessionId, togglePlayPause: true);
        SwitchedPlayer?.Invoke(switched ?? chosen.AppName);
    }

    private async void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            Dismiss();
            e.Handled = true;
        }
        else if (e.Key is VirtualKey.Right or VirtualKey.Down or VirtualKey.Tab)
        {
            Move(1);
            e.Handled = true;
        }
        else if (e.Key is VirtualKey.Left or VirtualKey.Up)
        {
            Move(-1);
            e.Handled = true;
        }
        else if (e.Key is VirtualKey.Enter or VirtualKey.Space)
        {
            await CommitSelectionAsync(_selected);
            e.Handled = true;
        }
    }

    private void ShowCentered()
    {
        NativeMethods.GetCursorWorkArea(out int workLeft, out int workTop, out int workWidth, out int workHeight);
        double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;
        int px = (int)Math.Round(LogicalSize * scale);
        int x = workLeft + (workWidth - px) / 2;
        int y = workTop + (workHeight - px) / 2;
        _lastBounds = new RectInt32(x, y, px, px);

        AppWindow.MoveAndResize(_lastBounds);
        AppWindow.Show(true);
        NativeMethods.ApplyCircularGlassFrame(_handle, px);
        Activate();
        _root.Focus(FocusState.Programmatic);
        MotionHelper.AnimateEntrance(_canvas, fromOffsetY: 10f, durationMs: 160);
    }

    private async void CheckModifierReleased()
    {
        if (!_holdModifier || _sessions.Count == 0)
            return;

        if (!IsHoldKeyDown())
        {
            _holdModifier = false;
            _holdTimer.Stop();
            await CommitSelectionAsync(_selected);
        }
    }

    private static bool IsHoldKeyDown()
    {
        if (AppSettings.Current.Keybinds.TryGetValue(nameof(KeybindAction.MediaSwitcher), out var cfg) && cfg is not null)
        {
            if (cfg.Ctrl) return NativeMethods.GetAsyncKeyState(NativeMethods.VkControl) < 0;
            if (cfg.Alt) return NativeMethods.GetAsyncKeyState(NativeMethods.VkMenu) < 0;
            if (cfg.Shift) return NativeMethods.GetAsyncKeyState(NativeMethods.VkShift) < 0;
        }
        return NativeMethods.GetAsyncKeyState(NativeMethods.VkControl) < 0;
    }

    private void Dismiss()
    {
        _holdModifier = false;
        _holdTimer.Stop();
        AppWindow.Hide();
    }

    private void ApplyTheme(GlassTheme theme)
    {
        _backdrop.UpdateTheme(theme);
        _outerGlassRim.BorderBrush = theme.AccentBorderBrush;
        _orbitRingBorder.BorderBrush = theme.GlassBorderBrush;
        _selectionHalo.Background = theme.AccentGlowBrush;
        _selectionHalo.BorderBrush = theme.AccentBrush;
        _centerCore.Background = theme.CardElevatedBrush;
        _centerCore.BorderBrush = theme.GlassBorderBrush;
        _centerArtWell.Background = theme.PillBrush;
        _centerArtWell.BorderBrush = theme.GlassBorderBrush;
        VectorIcons.SetStroke(_centerFallbackIcon, theme.AccentBrush);
        _titleText.FontFamily = AppFonts.Ui;
        _titleText.Foreground = theme.TextPrimaryBrush;
        _appPill.Background = theme.AccentGlowBrush;
        _appPill.BorderBrush = theme.AccentBorderBrush;
        _appText.FontFamily = AppFonts.Ui;
        _appText.Foreground = theme.AccentBrush;
        _hintText.FontFamily = AppFonts.Ui;
        _hintText.Text = Loc.Shared.MediaSwitcherHint;
        _hintText.Foreground = theme.TextSecondaryBrush;

        if (_sessions.Count > 0)
            UpdateSelection();
    }

    private sealed record MediaBubble(Border Outer, FrameworkElement Content, double CenterX, double CenterY);
}
