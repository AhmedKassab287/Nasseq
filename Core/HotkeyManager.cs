using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WinUI.Core;

internal enum SwitcherShortcutMode
{
    CtrlTab,
    AltQ
}

/// <summary>
/// Manages global hotkeys for Ctrl+Tab / Alt+Q switcher, Ctrl+Space Nasseq hub toggle,
/// and all user-customizable Discord-style global keybinds (Mic Mute, Media, Widgets, etc.).
/// </summary>
internal sealed class HotkeyManager : IDisposable
{
    private const int HotkeySwitcherForward = 1;
    private const int HotkeySwitcherBackward = 2;
    private const int HotkeyHubToggle = 3;
    private const uint KeyQ = 0x51;
    private const uint KeySpace = 0x20;

    private readonly Action<bool> _onSwitcherTriggered;
    private readonly Action _onHubToggle;
    private readonly NativeMethods.LowLevelKeyboardProc _hookProc;
    private readonly NativeMethods.LowLevelMouseProc _mouseHookProc;
    private readonly HashSet<uint> _heldKeys = [];
    private readonly Win32MessageWindow _msgWindow;

    public nint Handle => _msgWindow.Handle;

    private nint _keyboardHook;
    private nint _mouseHook;
    private bool _switcherForwardRegistered;
    private bool _switcherBackwardRegistered;
    private bool _hubRegistered;
    private bool _enabled = true;
    private SwitcherShortcutMode _mode = SwitcherShortcutMode.CtrlTab;

    public bool IsSwitcherActive => _switcherForwardRegistered || _keyboardHook != 0;
    public bool IsHubHotkeyRegistered => _hubRegistered;
    public bool IsEnabled => _enabled;
    public SwitcherShortcutMode Mode => _mode;

    /// <summary>
    /// Temporarily suppresses custom keybinds while the user is recording a new keybind in UI.
    /// </summary>
    public bool IsRecordingKeybind { get; set; }

    public event Action<KeybindAction>? CustomKeybindPressed;
    public event Action<uint, bool, bool, bool>? MouseKeybindRecorded;

    public HotkeyManager(Action<bool> onSwitcherTriggered, Action onHubToggle)
    {
        _onSwitcherTriggered = onSwitcherTriggered;
        _onHubToggle = onHubToggle;
        _hookProc = HookCallback;
        _mouseHookProc = MouseHookCallback;

        _msgWindow = new Win32MessageWindow("Hotkeys", HandleWindowMessage);
        _hubRegistered = NativeMethods.RegisterHotKey(
            Handle,
            HotkeyHubToggle,
            NativeMethods.ModControl | NativeMethods.ModNoRepeat,
            KeySpace);

        RegisterSwitcherShortcut();
        EnsureKeyboardHook();
    }

    public void SetEnabled(bool enabled)
    {
        if (_enabled == enabled)
            return;

        _enabled = enabled;
        if (_enabled)
            RegisterSwitcherShortcut();
        else
            UnregisterSwitcherShortcut();
    }

    public void SetMode(SwitcherShortcutMode mode)
    {
        if (_mode == mode)
            return;

        _mode = mode;
        if (_enabled)
        {
            UnregisterSwitcherShortcut();
            RegisterSwitcherShortcut();
        }
    }

    private void RegisterSwitcherShortcut()
    {
        if (!_enabled)
            return;

        if (_mode == SwitcherShortcutMode.CtrlTab)
        {
            _switcherForwardRegistered = NativeMethods.RegisterHotKey(
                Handle,
                HotkeySwitcherForward,
                NativeMethods.ModControl | NativeMethods.ModNoRepeat,
                NativeMethods.VkTab);

            _switcherBackwardRegistered = NativeMethods.RegisterHotKey(
                Handle,
                HotkeySwitcherBackward,
                NativeMethods.ModControl | NativeMethods.ModShift | NativeMethods.ModNoRepeat,
                NativeMethods.VkTab);
        }
        else
        {
            _switcherForwardRegistered = NativeMethods.RegisterHotKey(
                Handle,
                HotkeySwitcherForward,
                NativeMethods.ModAlt | NativeMethods.ModNoRepeat,
                KeyQ);

            _switcherBackwardRegistered = NativeMethods.RegisterHotKey(
                Handle,
                HotkeySwitcherBackward,
                NativeMethods.ModAlt | NativeMethods.ModShift | NativeMethods.ModNoRepeat,
                KeyQ);
        }

        EnsureKeyboardHook();
    }

    private void EnsureKeyboardHook()
    {
        nint module = NativeMethods.GetModuleHandle(null);
        if (_keyboardHook == 0)
            _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WhKeyboardLl, _hookProc, module, 0);
        if (_mouseHook == 0)
            _mouseHook = NativeMethods.SetWindowsMouseHookEx(NativeMethods.WhMouseLl, _mouseHookProc, module, 0);
    }

    private void UnregisterSwitcherShortcut()
    {
        if (_switcherForwardRegistered)
        {
            NativeMethods.UnregisterHotKey(Handle, HotkeySwitcherForward);
            _switcherForwardRegistered = false;
        }
        if (_switcherBackwardRegistered)
        {
            NativeMethods.UnregisterHotKey(Handle, HotkeySwitcherBackward);
            _switcherBackwardRegistered = false;
        }
    }

    private nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0)
        {
            int msg = (int)wParam;
            var info = Marshal.PtrToStructure<NativeMethods.KbdLlHookStruct>(lParam);

            // Ignore synthetic keystrokes injected via SendInput (e.g., Shift+N YouTube fallback)
            if ((info.flags & 0x10) != 0)
                return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);

            if (msg is NativeMethods.WmKeyUp or NativeMethods.WmSysKeyUp)
            {
                _heldKeys.Remove(info.vkCode);
            }
            else if (msg is NativeMethods.WmKeyDown or NativeMethods.WmSysKeyDown)
            {
                bool ctrl = NativeMethods.GetAsyncKeyState(NativeMethods.VkControl) < 0;
                bool shift = NativeMethods.GetAsyncKeyState(NativeMethods.VkShift) < 0;
                bool alt = NativeMethods.GetAsyncKeyState(NativeMethods.VkMenu) < 0;

                // Fallback Ctrl+Tab switcher hook if RegisterHotKey was claimed by Windows/another app
                if (!_switcherForwardRegistered && _enabled && _mode == SwitcherShortcutMode.CtrlTab &&
                    info.vkCode == NativeMethods.VkTab && ctrl && !alt)
                {
                    _onSwitcherTriggered(shift);
                    return 1;
                }

                // Custom Discord-style global keybinds (single-fire per press, non-repeating)
                if (!IsRecordingKeybind && !IsModifierKey(info.vkCode) && _heldKeys.Add(info.vkCode))
                {
                    if (TryDispatchCustomKeybind(info.vkCode, ctrl, shift, alt))
                        return 1;
                }
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private nint MouseHookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0)
        {
            int msg = (int)wParam;
            uint vk = 0;
            bool isDown = false;
            switch (msg)
            {
                case NativeMethods.WmLButtonDown: vk = 0x01; isDown = true; break;
                case NativeMethods.WmLButtonUp:   vk = 0x01; isDown = false; break;
                case NativeMethods.WmRButtonDown: vk = 0x02; isDown = true; break;
                case NativeMethods.WmRButtonUp:   vk = 0x02; isDown = false; break;
                case NativeMethods.WmMButtonDown: vk = 0x04; isDown = true; break;
                case NativeMethods.WmMButtonUp:   vk = 0x04; isDown = false; break;
                case NativeMethods.WmXButtonDown: isDown = true; break;
                case NativeMethods.WmXButtonUp:   isDown = false; break;
                default:
                    return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
            }

            var info = Marshal.PtrToStructure<NativeMethods.MsLlHookStruct>(lParam);
            if ((info.flags & 0x01 /* LLMHF_INJECTED */) != 0)
                return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);

            if (msg is NativeMethods.WmXButtonDown or NativeMethods.WmXButtonUp)
                vk = (info.mouseData >> 16) == 2 ? 0x06u : 0x05u;

            if (!isDown)
            {
                _heldKeys.Remove(vk);
            }
            else
            {
                bool ctrl = NativeMethods.GetAsyncKeyState(NativeMethods.VkControl) < 0;
                bool shift = NativeMethods.GetAsyncKeyState(NativeMethods.VkShift) < 0;
                bool alt = NativeMethods.GetAsyncKeyState(NativeMethods.VkMenu) < 0;

                if (IsRecordingKeybind)
                {
                    nint fg = NativeMethods.GetForegroundWindow();
                    uint fgPid = 0;
                    if (fg != 0) NativeMethods.GetWindowThreadProcessId(fg, out fgPid);
                    if (fgPid == (uint)Environment.ProcessId)
                    {
                        MouseKeybindRecorded?.Invoke(vk, ctrl, shift, alt);
                        return 1;
                    }
                }
                else if (_heldKeys.Add(vk))
                {
                    bool bareLeftOrRight = vk is 0x01 or 0x02 && !ctrl && !shift && !alt;
                    if (bareLeftOrRight)
                    {
                        nint hitHwnd = NativeMethods.WindowFromPoint(info.pt);
                        if (hitHwnd != 0)
                        {
                            NativeMethods.GetWindowThreadProcessId(hitHwnd, out uint hitPid);
                            if (hitPid == (uint)Environment.ProcessId)
                                return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
                        }
                    }

                    if (TryDispatchCustomKeybind(vk, ctrl, shift, alt))
                        return (vk == 0x01 && !ctrl && !shift && !alt)
                            ? NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam)
                            : 1;
                }
            }
        }

        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private bool TryDispatchCustomKeybind(uint vk, bool ctrl, bool shift, bool alt)
    {
        foreach (var (name, cfg) in AppSettings.Current.Keybinds)
        {
            if (cfg is null || cfg.IsEmpty)
                continue;

            if (cfg.VirtualKey == vk &&
                cfg.Ctrl == ctrl &&
                cfg.Shift == shift &&
                cfg.Alt == alt &&
                Enum.TryParse<KeybindAction>(name, out var action))
            {
                CustomKeybindPressed?.Invoke(action);
                return true;
            }
        }
        return false;
    }

    private static bool IsModifierKey(uint vk) => vk is
        0x10 or 0xA0 or 0xA1 or // Shift
        0x11 or 0xA2 or 0xA3 or // Ctrl
        0x12 or 0xA4 or 0xA5 or // Alt
        0x5B or 0x5C;           // LWin / RWin

    private nint? HandleWindowMessage(uint msg, nint wParam, nint lParam)
    {
        if (msg == NativeMethods.WmHotkey)
        {
            int id = wParam.ToInt32();
            if (id == HotkeySwitcherForward && _enabled)
            {
                _onSwitcherTriggered(false);
                return 0;
            }
            if (id == HotkeySwitcherBackward && _enabled)
            {
                _onSwitcherTriggered(true);
                return 0;
            }
            if (id == HotkeyHubToggle)
            {
                _onHubToggle();
                return 0;
            }
        }

        return null;
    }

    public void Dispose()
    {
        if (Handle == 0)
            return;

        UnregisterSwitcherShortcut();
        if (_keyboardHook != 0)
        {
            NativeMethods.UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = 0;
        }
        if (_mouseHook != 0)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = 0;
        }
        if (_hubRegistered)
        {
            NativeMethods.UnregisterHotKey(Handle, HotkeyHubToggle);
            _hubRegistered = false;
        }

        _msgWindow.Dispose();
    }
}
