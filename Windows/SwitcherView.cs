using System;
using System.Collections.Generic;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Windows;

/// <summary>
/// Circular Liquid-Glass app switcher using sculpted glass Borders,
/// safe center-core hints (never clipped), water-spring physics, and Zen Dots typography.
/// </summary>
internal sealed class SwitcherView
{
    internal const int Size = 560;
    private const int ItemsPerPage = 12;
    private const int OrbitRadius = 194;
    private const int DropletSize = 62;
    private const int HaloSize = 80;
    private const int CoreSize = 246;

    private readonly Grid _root;
    private readonly Canvas _canvas;
    private readonly Canvas _orbitCanvas = new() { Width = Size, Height = Size };
    private readonly Border _outerGlassRim;
    private readonly Border _orbitRingBorder;
    private readonly Border _innerRingBorder;
    private readonly Ellipse _innerSheen;

    private readonly Border _selectionHalo;
    private readonly Ellipse _rippleRing;

    private readonly Border _centerCore;
    private readonly StackPanel _centerDetails;
    private readonly Border _centerIconWell;
    private readonly Image _centerIconImage;
    private readonly FontIcon _centerIconFallback;
    private readonly TextBlock _titleText;
    private readonly Border _metaPill;
    private readonly TextBlock _metaText;
    private readonly TextBlock _hintText;

    private readonly List<DropletItem> _droplets = [];
    private IReadOnlyList<WindowEntry> _entries = [];
    private int _visiblePage = -1;
    private int _selected = -1;
    private int _lastLocalSelected = -1;
    private bool _holdModifier;
    private SwitcherShortcutMode _shortcutMode = SwitcherShortcutMode.CtrlTab;

    private Brush? _normalBubbleBg;
    private Brush? _activeBubbleBg;
    private Brush? _glassBorderBrush;
    private Brush? _accentBorderBrush;

    public FrameworkElement Element => _root;
    public event Action<int>? Chosen;
    public event Action<int>? Hovered;

    public SwitcherView()
    {
        _canvas = new Canvas { Width = Size, Height = Size };

        // Soft inner specular water-lens glow
        _innerSheen = new Ellipse
        {
            Width = Size - 8,
            Height = Size - 8,
            IsHitTestVisible = false
        };
        Place(_canvas, _innerSheen, 4, 4);

        // Luxury outer circular glass border (inset 2px inside circular window region so never clipped)
        _outerGlassRim = new Border
        {
            Width = Size - 4,
            Height = Size - 4,
            CornerRadius = new CornerRadius((Size - 4) / 2.0),
            BorderThickness = new Thickness(1.5),
            IsHitTestVisible = false
        };
        Place(_canvas, _outerGlassRim, 2, 2);

        // Concentric glass Border tracks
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
        Place(_canvas, _orbitRingBorder, (Size - orbitDia) / 2.0, (Size - orbitDia) / 2.0);

        int innerDia = CoreSize + 24;
        _innerRingBorder = new Border
        {
            Width = innerDia,
            Height = innerDia,
            CornerRadius = new CornerRadius(innerDia / 2.0),
            BorderThickness = new Thickness(1),
            Opacity = 0.28,
            IsHitTestVisible = false
        };
        Place(_canvas, _innerRingBorder, (Size - innerDia) / 2.0, (Size - innerDia) / 2.0);

        // Gliding liquid selection halo + concentric ripple wave
        _selectionHalo = new Border
        {
            Width = HaloSize,
            Height = HaloSize,
            CornerRadius = new CornerRadius(HaloSize / 2.0),
            BorderThickness = new Thickness(1.5),
            Opacity = 0,
            IsHitTestVisible = false
        };
        MotionHelper.EnableCenterScale(_selectionHalo);

        _rippleRing = new Ellipse
        {
            Width = HaloSize,
            Height = HaloSize,
            StrokeThickness = 2,
            Opacity = 0,
            IsHitTestVisible = false
        };
        MotionHelper.EnableCenterScale(_rippleRing);

        Place(_canvas, _selectionHalo, (Size - HaloSize) / 2.0, (Size - HaloSize) / 2.0);
        Place(_canvas, _rippleRing, (Size - HaloSize) / 2.0, (Size - HaloSize) / 2.0);
        Place(_canvas, _orbitCanvas, 0, 0);

        // Center Liquid Core (hints live cleanly inside Core so they NEVER get clipped!)
        _centerIconFallback = new FontIcon
        {
            FontFamily = new FontFamily("Segoe Fluent Icons"),
            FontSize = 24,
            Glyph = "\uE8A7",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _centerIconImage = new Image
        {
            Width = 36,
            Height = 36,
            Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed
        };
        var centerIconGrid = new Grid { Width = 36, Height = 36 };
        centerIconGrid.Children.Add(_centerIconFallback);
        centerIconGrid.Children.Add(_centerIconImage);

        _centerIconWell = new Border
        {
            Width = 64,
            Height = 64,
            CornerRadius = new CornerRadius(32),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = centerIconGrid
        };

        _titleText = new TextBlock
        {
            FontSize = 14,
            FontWeight = FontWeights.Normal,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 2
        };

        _metaText = new TextBlock
        {
            FontFamily = AppFonts.ZenDots,
            FontSize = 9.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
        _metaPill = new Border
        {
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(12, 4, 12, 4),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = _metaText
        };

        _hintText = new TextBlock
        {
            FontSize = 10.5,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 176,
            Opacity = 0.85
        };

        _centerDetails = new StackPanel
        {
            Width = 190,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _centerDetails.Children.Add(_centerIconWell);
        _centerDetails.Children.Add(_titleText);
        _centerDetails.Children.Add(_metaPill);
        _centerDetails.Children.Add(_hintText);

        _centerCore = new Border
        {
            Width = CoreSize,
            Height = CoreSize,
            CornerRadius = new CornerRadius(CoreSize / 2.0),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(18),
            IsHitTestVisible = false,
            Child = _centerDetails
        };
        Place(_canvas, _centerCore, (Size - CoreSize) / 2.0, (Size - CoreSize) / 2.0);

        _root = new Grid
        {
            IsTabStop = true,
            FlowDirection = FlowDirection.LeftToRight,
            RequestedTheme = ElementTheme.Dark,
            Children =
            {
                new Viewbox
                {
                    Stretch = Stretch.Uniform,
                    Child = _canvas
                }
            }
        };

        ApplyTheme(ThemeManager.Shared.Current);
        Loc.Shared.LanguageChanged += _ => UpdateHintText();
    }

    public void Start(IReadOnlyList<WindowEntry> entries, bool holdModifier, SwitcherShortcutMode mode)
    {
        _entries = entries;
        _visiblePage = -1;
        _selected = -1;
        _lastLocalSelected = -1;
        _holdModifier = holdModifier;
        _shortcutMode = mode;
        UpdateHintText();
        MotionHelper.AnimateEntrance(_canvas, fromOffsetY: 12f, durationMs: 160);
    }

    public void SetHoldMode(bool holdModifier, SwitcherShortcutMode mode)
    {
        _holdModifier = holdModifier;
        _shortcutMode = mode;
        UpdateHintText();
    }

    public void ShowSelection(int selected, DispatcherQueue dispatcher)
    {
        int prevSelected = _selected;
        _selected = selected;

        int page = Math.Max(0, selected) / ItemsPerPage;
        if (page != _visiblePage)
            BuildPage(page, dispatcher);

        if (selected < 0 || selected >= _entries.Count)
        {
            _selectionHalo.Opacity = 0;
            _centerIconImage.Visibility = Visibility.Collapsed;
            _centerIconFallback.Visibility = Visibility.Visible;
            _titleText.FontFamily = AppFonts.Ui;
            _hintText.FontFamily = AppFonts.Ui;
            _titleText.Text = Loc.Shared.SwitcherEmpty;
            _metaText.Text = "DESKTOP";
            return;
        }

        WindowEntry current = _entries[selected];
        _titleText.FontFamily = AppFonts.Ui;
        _hintText.FontFamily = AppFonts.Ui;
        _titleText.Text = current.Title;
        _metaText.Text = $"{current.ProcessName.ToUpperInvariant()} · {selected + 1}/{_entries.Count}";

        if (current.CachedIcon is { } cached)
        {
            _centerIconImage.Source = cached;
            _centerIconImage.Visibility = Visibility.Visible;
            _centerIconFallback.Visibility = Visibility.Collapsed;
        }
        else
        {
            _centerIconImage.Visibility = Visibility.Collapsed;
            _centerIconFallback.Visibility = Visibility.Visible;
            current.RequestIcon(dispatcher, bmp =>
            {
                if (_selected == selected)
                {
                    _centerIconImage.Source = bmp;
                    _centerIconImage.Visibility = Visibility.Visible;
                    _centerIconFallback.Visibility = Visibility.Collapsed;
                }
            });
        }

        if (prevSelected != selected)
            MotionHelper.AnimateLiquidReveal(_centerDetails, fromY: 7f, durationMs: 140);

        int localSelected = selected - page * ItemsPerPage;

        if (_lastLocalSelected >= 0 && _lastLocalSelected < _droplets.Count && _lastLocalSelected != localSelected)
        {
            DropletItem prev = _droplets[_lastLocalSelected];
            StyleDroplet(prev, active: false);
            MotionHelper.AnimateLiquidDroplet(prev.Bubble, 0.96f, damping: 0.72f, periodMs: 30);
        }

        if (localSelected >= 0 && localSelected < _droplets.Count)
        {
            DropletItem activeItem = _droplets[localSelected];
            StyleDroplet(activeItem, active: true);
            MotionHelper.AnimateLiquidDroplet(activeItem.Bubble, 1.20f, damping: 0.60f, periodMs: 34);

            double haloX = activeItem.CenterX - HaloSize / 2.0;
            double haloY = activeItem.CenterY - HaloSize / 2.0;

            if (_selectionHalo.Opacity == 0)
            {
                var haloVisual = ElementCompositionPreview.GetElementVisual(_selectionHalo);
                haloVisual.Offset = new System.Numerics.Vector3((float)haloX, (float)haloY, 0f);
                _selectionHalo.Opacity = 1;
            }
            else
            {
                MotionHelper.GlideOffsetSpring(_selectionHalo, haloX, haloY);
            }

            if (prevSelected != selected)
            {
                var rippleVisual = ElementCompositionPreview.GetElementVisual(_rippleRing);
                rippleVisual.Offset = new System.Numerics.Vector3((float)haloX, (float)haloY, 0f);
                MotionHelper.PlayWaterRipple(_rippleRing);
            }
        }

        _lastLocalSelected = localSelected;
    }

    public void Clear()
    {
        _entries = [];
        _droplets.Clear();
        _orbitCanvas.Children.Clear();
        _centerIconImage.Source = null;
        _titleText.Text = string.Empty;
        _selectionHalo.Opacity = 0;
        _visiblePage = -1;
        _selected = -1;
        _lastLocalSelected = -1;
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _normalBubbleBg = theme.LiquidBubbleBrush;
        _activeBubbleBg = theme.LiquidBubbleElevatedBrush;
        _glassBorderBrush = theme.GlassBorderBrush;
        _accentBorderBrush = theme.AccentBorderBrush;

        _innerSheen.Fill = new RadialGradientBrush
        {
            Center = new Point(0.35, 0.25),
            GradientOrigin = new Point(0.35, 0.25),
            RadiusX = 0.75,
            RadiusY = 0.75,
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(40, 255, 255, 255), Offset = 0.0 },
                new GradientStop { Color = Color.FromArgb(18, theme.OrbPrimary.R, theme.OrbPrimary.G, theme.OrbPrimary.B), Offset = 0.55 },
                new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 1.0 }
            }
        };

        _outerGlassRim.BorderBrush = theme.OuterRimBrush;
        _orbitRingBorder.BorderBrush = _glassBorderBrush;
        _innerRingBorder.BorderBrush = _glassBorderBrush;

        _selectionHalo.Background = theme.AccentGlowBrush;
        _selectionHalo.BorderBrush = _accentBorderBrush;
        _rippleRing.Stroke = theme.AccentBrush;

        _centerCore.Background = _normalBubbleBg;
        _centerCore.BorderBrush = theme.OuterRimBrush;
        _centerIconWell.Background = theme.PillBrush;
        _centerIconWell.BorderBrush = _glassBorderBrush;
        _centerIconFallback.Foreground = theme.TextMutedBrush;
        _titleText.Foreground = theme.TextPrimaryBrush;
        _metaPill.Background = theme.AccentGlowBrush;
        _metaText.Foreground = theme.AccentBrush;
        _hintText.Foreground = theme.TextSecondaryBrush;

        for (int i = 0; i < _droplets.Count; i++)
            StyleDroplet(_droplets[i], i == _lastLocalSelected);
    }

    private void UpdateHintText()
    {
        if (_holdModifier)
        {
            _hintText.Text = _shortcutMode == SwitcherShortcutMode.CtrlTab
                ? Loc.Shared.SwitcherHoldHint
                : Loc.Shared.SwitcherAltHint;
        }
        else
        {
            _hintText.Text = Loc.Shared.SwitcherInteractiveHint;
        }
    }

    private void BuildPage(int page, DispatcherQueue dispatcher)
    {
        _visiblePage = page;
        _lastLocalSelected = -1;
        _droplets.Clear();
        _orbitCanvas.Children.Clear();

        if (_entries.Count == 0)
            return;

        int first = page * ItemsPerPage;
        int count = Math.Min(ItemsPerPage, _entries.Count - first);
        GlassTheme theme = ThemeManager.Shared.Current;

        for (int offset = 0; offset < count; offset++)
        {
            int index = first + offset;
            WindowEntry entry = _entries[index];
            double angle = -Math.PI / 2.0 + 2.0 * Math.PI * offset / count;

            double cx = Size / 2.0 + OrbitRadius * Math.Cos(angle);
            double cy = Size / 2.0 + OrbitRadius * Math.Sin(angle);

            var fallback = new FontIcon
            {
                FontFamily = new FontFamily("Segoe Fluent Icons"),
                Foreground = theme.TextMutedBrush,
                FontSize = 20,
                Glyph = "\uE8A7",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var img = new Image
            {
                Width = 30,
                Height = 30,
                Stretch = Stretch.Uniform,
                Visibility = Visibility.Collapsed
            };
            var iconGrid = new Grid { Width = 30, Height = 30 };
            iconGrid.Children.Add(fallback);
            iconGrid.Children.Add(img);

            if (entry.CachedIcon is { } readyBmp)
            {
                img.Source = readyBmp;
                img.Visibility = Visibility.Visible;
                fallback.Visibility = Visibility.Collapsed;
            }
            else
            {
                entry.RequestIcon(dispatcher, bmp =>
                {
                    img.Source = bmp;
                    img.Visibility = Visibility.Visible;
                    fallback.Visibility = Visibility.Collapsed;
                });
            }

            var bubble = new Border
            {
                Width = DropletSize,
                Height = DropletSize,
                CornerRadius = new CornerRadius(DropletSize / 2.0),
                BorderThickness = new Thickness(1.25),
                Background = _normalBubbleBg,
                BorderBrush = _glassBorderBrush,
                Child = iconGrid
            };
            MotionHelper.EnableCenterScale(bubble);

            AutomationProperties.SetName(bubble, entry.Title);
            ToolTipService.SetToolTip(bubble, $"{entry.Title} ({entry.ProcessName})");

            bubble.PointerEntered += (_, _) =>
            {
                if (_selected != index)
                    Hovered?.Invoke(index);
            };
            bubble.PointerPressed += (_, _) => Chosen?.Invoke(index);

            Place(_orbitCanvas, bubble, cx - DropletSize / 2.0, cy - DropletSize / 2.0);
            _droplets.Add(new DropletItem(bubble, cx, cy));
        }
    }

    private void StyleDroplet(DropletItem item, bool active)
    {
        item.Bubble.Background = active ? _activeBubbleBg : _normalBubbleBg;
        item.Bubble.BorderBrush = active ? _accentBorderBrush : _glassBorderBrush;
        item.Bubble.BorderThickness = new Thickness(active ? 2 : 1.25);
    }

    private static void Place(Canvas canvas, UIElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        canvas.Children.Add(element);
    }

    private sealed record DropletItem(Border Bubble, double CenterX, double CenterY);
}
