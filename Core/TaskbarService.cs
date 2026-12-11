using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using WinUI.Theming;

namespace WinUI.Core;

/// <summary>
/// Customizes the Windows Taskbar appearance dynamically (Default, Transparent, Glass Blur, Auto-Hide)
/// using DWM/Shell interop while cleanly restoring defaults when deactivated or exiting.
/// </summary>
internal sealed class TaskbarService : IDisposable
{
    private readonly DispatcherQueueTimer _keepAlive;
    private TaskbarStyleMode _mode = TaskbarStyleMode.Default;
    private bool _weEnabledAutoHide;

    public TaskbarStyleMode Mode => _mode;

    public TaskbarService(DispatcherQueue dispatcher)
    {
        _keepAlive = dispatcher.CreateTimer();
        _keepAlive.Interval = TimeSpan.FromMilliseconds(750);
        _keepAlive.Tick += (_, _) => ApplyCompositionOnly();

        ThemeManager.Shared.ThemeChanged += _ =>
        {
            if (ShouldTintTaskbar())
                ApplyCompositionOnly();
        };
    }

    private bool ShouldTintTaskbar() =>
        _mode is TaskbarStyleMode.Transparent or TaskbarStyleMode.GlassBlur ||
        AppSettings.Current.SyncTaskbarWithTheme;

    public void ApplyMode(TaskbarStyleMode mode)
    {
        _mode = mode;
        AppSettings.Current.TaskbarStyle = mode.ToString();

        if (mode == TaskbarStyleMode.AutoHide)
        {
            SetWindowsAutoHide(true);
            _weEnabledAutoHide = true;
        }
        else if (_weEnabledAutoHide)
        {
            SetWindowsAutoHide(false);
            _weEnabledAutoHide = false;
        }

        if (ShouldTintTaskbar())
        {
            ApplyCompositionOnly();
            _keepAlive.Start();
        }
        else
        {
            _keepAlive.Stop();
            ApplyComposition(accentState: 0 /* ACCENT_DISABLED */, abgrTint: 0);
        }
    }

    private void ApplyCompositionOnly()
    {
        if (!ShouldTintTaskbar())
            return;

        GlassTheme theme = ThemeManager.Shared.Current;
        float opacity = Math.Clamp(ThemeManager.Shared.GlassOpacity, 0.08f, 0.72f);

        // Blend theme acrylic tint with active accent (Obsidian crimson, Arctic cyan, Alabaster frost, or custom accent).
        double mix = theme.ElementTheme == Microsoft.UI.Xaml.ElementTheme.Light ? 0.22 : 0.32;
        byte r = (byte)Math.Clamp((int)Math.Round(theme.AcrylicTint.R * (1.0 - mix) + theme.Accent.R * mix), 0, 255);
        byte g = (byte)Math.Clamp((int)Math.Round(theme.AcrylicTint.G * (1.0 - mix) + theme.Accent.G * mix), 0, 255);
        byte b = (byte)Math.Clamp((int)Math.Round(theme.AcrylicTint.B * (1.0 - mix) + theme.Accent.B * mix), 0, 255);

        if (_mode == TaskbarStyleMode.Transparent)
        {
            byte alpha = (byte)Math.Clamp((int)Math.Round(18 + opacity * 210), 18, 160);
            uint abgr = ((uint)alpha << 24) | ((uint)b << 16) | ((uint)g << 8) | r;
            ApplyComposition(accentState: 2 /* ACCENT_ENABLE_TRANSPARENTGRADIENT */, abgrTint: abgr);
        }
        else
        {
            byte alpha = (byte)Math.Clamp((int)Math.Round(36 + opacity * 290), 36, 224);
            uint abgr = ((uint)alpha << 24) | ((uint)b << 16) | ((uint)g << 8) | r;
            ApplyComposition(accentState: 4 /* ACCENT_ENABLE_ACRYLICBLURBEHIND */, abgrTint: abgr);
        }
    }

    private static void ApplyComposition(int accentState, uint abgrTint)
    {
        foreach (nint hwnd in FindTaskbarHandles())
        {
            try
            {
                var policy = new NativeMethods.AccentPolicy
                {
                    AccentState = accentState,
                    AccentFlags = 2,
                    GradientColor = abgrTint,
                    AnimationId = 0
                };

                int size = Marshal.SizeOf<NativeMethods.AccentPolicy>();
                nint ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(policy, ptr, false);
                    var data = new NativeMethods.WindowCompositionAttributeData
                    {
                        Attribute = 19 /* WCA_ACCENT_POLICY */,
                        Data = ptr,
                        SizeOfData = size
                    };
                    NativeMethods.SetWindowCompositionAttribute(hwnd, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch { }
        }
    }

    private static List<nint> FindTaskbarHandles()
    {
        var list = new List<nint>();
        nint primary = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (primary != 0)
            list.Add(primary);

        nint sec = NativeMethods.FindWindowEx(0, 0, "Shell_SecondaryTrayWnd", null);
        while (sec != 0)
        {
            list.Add(sec);
            sec = NativeMethods.FindWindowEx(0, sec, "Shell_SecondaryTrayWnd", null);
        }
        return list;
    }

    private static void SetWindowsAutoHide(bool enable)
    {
        try
        {
            nint hwnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (hwnd == 0)
                return;

            var abd = new NativeMethods.AppBarData
            {
                cbSize = Marshal.SizeOf<NativeMethods.AppBarData>(),
                hWnd = hwnd,
                lParam = enable ? 1 : 0 /* ABS_AUTOHIDE / ABS_ALWAYSONTOP=0 */
            };
            NativeMethods.SHAppBarMessage(10 /* ABM_SETSTATE */, ref abd);
        }
        catch { }
    }

    public void Dispose()
    {
        _keepAlive.Stop();
        if (_mode is TaskbarStyleMode.Transparent or TaskbarStyleMode.GlassBlur)
            ApplyComposition(0, 0);
        if (_weEnabledAutoHide)
            SetWindowsAutoHide(false);
    }
}
