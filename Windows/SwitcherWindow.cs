using System;
using System.Collections.Generic;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using WinUI.Core;
using WinUI.Theming;
using VirtualKey = Windows.System.VirtualKey;

namespace WinUI.Windows;

/// <summary>
/// Instant-response circular Liquid-Glass window switcher triggered by Ctrl+Tab.
/// </summary>
internal sealed class SwitcherWindow : Window
{
    private readonly nint _handle;
    private readonly SwitcherView _view = new();
    private readonly CustomAcrylicBackdrop _backdrop;
    private readonly DispatcherQueueTimer _holdTimer;

    private IReadOnlyList<WindowEntry>? _entries;
    private int _selected;
    private bool _holdModifier;
    private SwitcherShortcutMode _mode = SwitcherShortcutMode.CtrlTab;
    private bool _activated;
    private RectInt32 _lastBounds;
    private bool _themeDirty = true;

    public SwitcherWindow()
    {
        Title = "Nasseq Switcher";
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        string icoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Branding", "nasseq.ico");
        if (System.IO.File.Exists(icoPath))
            AppWindow.SetIcon(icoPath);
        Content = _view.Element;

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

        _holdTimer = DispatcherQueue.CreateTimer();
        _holdTimer.Interval = TimeSpan.FromMilliseconds(16);
        _holdTimer.Tick += (_, _) => CheckModifierReleased();

        _view.Element.PreviewKeyDown += OnKeyDown;
        _view.Chosen += Choose;
        _view.Hovered += index =>
        {
            _selected = index;
            _view.ShowSelection(_selected, DispatcherQueue);
        };
        Activated += OnActivated;
        ThemeManager.Shared.ThemeChanged += _ =>
        {
            _themeDirty = true;
            if (AppWindow.IsVisible)
                DispatcherQueue.TryEnqueue(() => ApplyPendingTheme());
        };
    }

    private void ApplyPendingTheme()
    {
        if (!_themeDirty)
            return;
        _themeDirty = false;
        OnThemeChanged(ThemeManager.Shared.Current);
    }

    public void Open(bool holdModifier, SwitcherShortcutMode mode = SwitcherShortcutMode.CtrlTab, bool backward = false)
    {
        _mode = mode;

        if (_entries is not null)
        {
            if (holdModifier)
            {
                _holdModifier = true;
                _view.SetHoldMode(true, mode);
                Move(backward ? -1 : 1);
                if (!_holdTimer.IsRunning)
                    _holdTimer.Start();
            }
            else
            {
                Activate();
            }
            return;
        }

        nint foreground = NativeMethods.GetForegroundWindow();
        List<WindowEntry> entries = WindowCatalog.GetOpenWindows();
        _entries = entries;
        _holdModifier = holdModifier;
        _activated = false;

        if (entries.Count == 0)
        {
            _selected = -1;
        }
        else if (holdModifier && entries.Count > 1)
        {
            _selected = backward
                ? entries.Count - 1
                : (entries[0].Handle == foreground ? 1 : 0);
        }
        else
        {
            _selected = 0;
        }

        _view.Start(entries, holdModifier, mode);
        ApplyPendingTheme();
        PositionCircular(foreground);

        AppWindow.Show(true);
        Activate();
        if (_entries is null)
            return;

        _view.ShowSelection(_selected, DispatcherQueue);

        if (holdModifier)
        {
            if (!IsHoldKeyDown())
            {
                Choose(_selected);
                return;
            }
            _holdTimer.Start();
        }
    }

    private void PositionCircular(nint foreground)
    {
        NativeMethods.GetMonitorWorkArea(foreground, useCursorIfZero: true, out int areaL, out int areaT, out int areaW, out int areaH);

        if (!AppWindow.IsVisible)
            AppWindow.Move(new PointInt32(areaL + areaW / 2, areaT + areaH / 2));

        double scale = Math.Max(96u, NativeMethods.GetDpiForWindow(_handle)) / 96.0;
        int size = Math.Min((int)Math.Round(SwitcherView.Size * scale), Math.Min(areaW, areaH) - 32);
        int x = areaL + (areaW - size) / 2;
        int y = areaT + (areaH - size) / 2;

        var bounds = new RectInt32(x, y, size, size);
        _lastBounds = bounds;
        AppWindow.MoveAndResize(bounds);
        NativeMethods.ApplyCircularGlassFrame(_handle, size);
    }

    private void CheckModifierReleased()
    {
        if (_entries is null || !_holdModifier)
            return;

        if (!IsHoldKeyDown())
            Choose(_selected);
    }

    private bool IsHoldKeyDown()
    {
        int vk = _mode == SwitcherShortcutMode.CtrlTab ? NativeMethods.VkControl : NativeMethods.VkMenu;
        return NativeMethods.GetAsyncKeyState(vk) < 0;
    }

    private void Move(int delta)
    {
        if (_entries is null || _entries.Count == 0)
            return;
        if (_entries.Count == 1)
        {
            _selected = 0;
            _view.ShowSelection(0, DispatcherQueue);
            return;
        }

        _selected = ((_selected + delta) % _entries.Count + _entries.Count) % _entries.Count;
        _view.ShowSelection(_selected, DispatcherQueue);
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        switch (args.Key)
        {
            case VirtualKey.Escape:
                Choose(-1);
                break;
            case VirtualKey.Enter:
                Choose(_selected);
                break;
            case VirtualKey.Left:
            case VirtualKey.Up:
                Move(-1);
                break;
            case VirtualKey.Right:
            case VirtualKey.Down:
                Move(1);
                break;
            case VirtualKey.Tab:
                Move(NativeMethods.GetAsyncKeyState(NativeMethods.VkShift) < 0 ? -1 : 1);
                break;
            default:
                return;
        }
        args.Handled = true;
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (_entries is null)
            return;

        if (args.WindowActivationState != WindowActivationState.Deactivated)
            _activated = true;
        else if (_activated)
            Choose(-1);
    }

    private void OnThemeChanged(GlassTheme theme)
    {
        _backdrop.UpdateTheme(theme);
        _view.ApplyTheme(theme);
    }

    private void Choose(int index)
    {
        if (_entries is not { } entries)
            return;

        _entries = null;
        _holdTimer.Stop();

        if (index >= 0 && index < entries.Count)
            WindowCatalog.Activate(entries[index]);

        AppWindow.Hide();
        _view.Clear();
    }
}
