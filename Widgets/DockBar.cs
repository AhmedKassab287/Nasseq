using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUI.Controls;
using WinUI.Core;
using WinUI.Theming;

namespace WinUI.Widgets;

/// <summary>
/// Clean capsule floating bottom dock with bespoke switcher icon and circular app launchers.
/// </summary>
internal sealed class DockBar : IThemedWidget
{
    private readonly GlassCard _container;
    private readonly List<GlassPillButton> _dockButtons = [];
    private readonly GlassPillButton _switcherButton;
    private readonly FrameworkElement _switcherVectorIcon;
    private readonly GlassPillButton _explorerButton;
    private readonly GlassPillButton _terminalButton;
    private readonly GlassPillButton _winSettingsButton;
    private readonly GlassPillButton _taskMgrButton;
    private readonly GlassPillButton _calcButton;
    private readonly TextBlock _hotkeyBadge;
    private readonly Border _hotkeyPill;

    public FrameworkElement Element => _container;

    public event Action? OpenSwitcherRequested;

    public DockBar()
    {
        var iconsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        _switcherVectorIcon = VectorIcons.Switcher(21);
        _switcherButton = new GlassPillButton(
            content: _switcherVectorIcon,
            tooltip: Loc.Shared.TipSwitcher,
            cornerRadius: 13,
            width: 44,
            height: 44,
            hoverScale: 1.09f,
            liftY: -2f,
            autoCapsule: false)
        {
            Margin = new Thickness(2, 4, 2, 2)
        };
        _switcherButton.Clicked += () => OpenSwitcherRequested?.Invoke();
        _dockButtons.Add(_switcherButton);

        _explorerButton = CreateDockButton("\uE8B7", Loc.Shared.TipExplorer, () => Launch("explorer.exe"));
        _terminalButton = CreateDockButton("\uE756", Loc.Shared.TipTerminal, () => Launch("wt.exe"));
        _winSettingsButton = CreateDockButton("\uE713", Loc.Shared.TipWinSettings, () => Launch("ms-settings:"));
        _taskMgrButton = CreateDockButton("\uE9D9", Loc.Shared.TipTaskMgr, () => Launch("taskmgr.exe"));
        _calcButton = CreateDockButton("\uE8EF", Loc.Shared.TipCalc, () => Launch("calc.exe"));

        iconsRow.Children.Add(_switcherButton);
        iconsRow.Children.Add(_explorerButton);
        iconsRow.Children.Add(_terminalButton);
        iconsRow.Children.Add(_winSettingsButton);
        iconsRow.Children.Add(_taskMgrButton);
        iconsRow.Children.Add(_calcButton);

        _hotkeyBadge = new TextBlock
        {
            Text = "Ctrl + Tab ON",
            FontFamily = AppFonts.ZenDots,
            FontSize = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
        _hotkeyPill = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 7, 14, 7),
            VerticalAlignment = VerticalAlignment.Center,
            Child = _hotkeyBadge
        };

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(iconsRow);
        row.Children.Add(_hotkeyPill);

        _container = new GlassCard(row, cornerRadius: 24, padding: new Thickness(18, 11, 18, 11), interactiveHover: false)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 4)
        };
        _container.SizeChanged += (_, args) =>
        {
            _hotkeyPill.Visibility = args.NewSize.Width < 460 ? Visibility.Collapsed : Visibility.Visible;
        };

        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void SetShortcutLabel(string label, bool active)
    {
        _hotkeyBadge.Text = active ? $"{label} ON" : $"{label} OFF";
        _hotkeyPill.Opacity = active ? 1.0 : 0.6;
    }

    public void ApplyLanguage()
    {
        ToolTipService.SetToolTip(_switcherButton, Loc.Shared.TipSwitcher);
        ToolTipService.SetToolTip(_explorerButton, Loc.Shared.TipExplorer);
        ToolTipService.SetToolTip(_terminalButton, Loc.Shared.TipTerminal);
        ToolTipService.SetToolTip(_winSettingsButton, Loc.Shared.TipWinSettings);
        ToolTipService.SetToolTip(_taskMgrButton, Loc.Shared.TipTaskMgr);
        ToolTipService.SetToolTip(_calcButton, Loc.Shared.TipCalc);
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _container.ApplyTheme(theme);

        var clearBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (GlassPillButton btn in _dockButtons)
        {
            bool isPrimary = ReferenceEquals(btn, _switcherButton);
            btn.SetAppearance(
                background: isPrimary ? theme.AccentGlowBrush : clearBrush,
                borderBrush: clearBrush,
                borderThickness: new Thickness(0));

            if (isPrimary)
            {
                VectorIcons.SetStroke(_switcherVectorIcon, theme.AccentBrush);
            }
            else if (btn.Children[0] is Border b && b.Child is FontIcon icon)
            {
                icon.Foreground = theme.TextPrimaryBrush;
            }
        }

        _hotkeyPill.Background = theme.AccentGlowBrush;
        _hotkeyBadge.Foreground = theme.AccentBrush;
    }

    private GlassPillButton CreateDockButton(string glyph, string tooltip, Action onClick)
    {
        var icon = new FontIcon
        {
            FontFamily = new FontFamily("Segoe Fluent Icons"),
            Glyph = glyph,
            FontSize = 20,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var button = new GlassPillButton(
            content: icon,
            tooltip: tooltip,
            cornerRadius: 13,
            width: 44,
            height: 44,
            hoverScale: 1.09f,
            liftY: -2f,
            autoCapsule: false)
        {
            Margin = new Thickness(2, 4, 2, 2)
        };
        button.Clicked += onClick;
        _dockButtons.Add(button);
        return button;
    }

    private static void Launch(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch
        {
            // Ignore missing optional tools like Windows Terminal.
        }
    }
}
