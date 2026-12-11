using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace WinUI.Core;

internal sealed record TrayMenuEntry(
    string Text,
    Action? OnClick,
    bool IsSeparator = false,
    bool IsChecked = false,
    IReadOnlyList<TrayMenuEntry>? SubItems = null)
{
    public static TrayMenuEntry Separator => new(string.Empty, null, IsSeparator: true);
    public static TrayMenuEntry SubMenu(string text, IReadOnlyList<TrayMenuEntry> items) =>
        new(text, null, IsSeparator: false, IsChecked: false, SubItems: items);
}

/// <summary>
/// Pure Win32 system-tray host using Shell_NotifyIconW and CreatePopupMenu/TrackPopupMenuEx,
/// replacing System.Windows.Forms.NotifyIcon and ContextMenuStrip (~22 MB smaller publish size).
/// </summary>
internal sealed class Win32TrayHost : IDisposable
{
    private const uint TrayCallbackMsg = NativeMethods.WmUser + 42;
    private const uint TrayIconId = 1;

    private readonly Win32MessageWindow _window;
    private readonly uint _taskbarCreatedMsg;
    private readonly Func<IReadOnlyList<TrayMenuEntry>> _menuBuilder;
    private readonly Action _onLeftClick;
    private nint _hIcon;
    private bool _ownsIcon;
    private string _tip;
    private bool _added;
    private bool _disposed;

    public Win32TrayHost(
        string? iconPath,
        string initialTip,
        Action onLeftClick,
        Func<IReadOnlyList<TrayMenuEntry>> menuBuilder)
    {
        _tip = TruncateTip(initialTip);
        _onLeftClick = onLeftClick;
        _menuBuilder = menuBuilder;
        _taskbarCreatedMsg = NativeMethods.RegisterWindowMessage("TaskbarCreated");

        if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
        {
            _hIcon = NativeMethods.LoadImage(
                0,
                iconPath,
                NativeMethods.ImageIcon,
                0, 0,
                NativeMethods.LrLoadFromFile | NativeMethods.LrDefaultSize);
            _ownsIcon = _hIcon != 0;
        }
        if (_hIcon == 0)
        {
            _hIcon = NativeMethods.LoadIcon(0, 32512 /* IDI_APPLICATION */);
            _ownsIcon = false;
        }

        _window = new Win32MessageWindow("TrayHost", HandleMessage);
        AddIcon();
    }

    public void UpdateTip(string tip)
    {
        if (_disposed || _window.Handle == 0)
            return;

        _tip = TruncateTip(tip);
        var nid = CreateData(NativeMethods.NifTip);
        nid.szTip = _tip;
        NativeMethods.ShellNotifyIcon(NativeMethods.NimModify, ref nid);
    }

    public void ShowBalloonTip(int timeoutMs, string title, string text)
    {
        if (_disposed || _window.Handle == 0)
            return;

        var nid = CreateData(NativeMethods.NifInfo);
        nid.szInfoTitle = title.Length > 63 ? title[..63] : title;
        nid.szInfo = text.Length > 255 ? text[..255] : text;
        nid.uTimeoutOrVersion = (uint)Math.Max(1000, timeoutMs);
        nid.dwInfoFlags = NativeMethods.NiifInfo;
        NativeMethods.ShellNotifyIcon(NativeMethods.NimModify, ref nid);
    }

    private void AddIcon()
    {
        if (_window.Handle == 0)
            return;

        var nid = CreateData(NativeMethods.NifMessage | NativeMethods.NifIcon | NativeMethods.NifTip);
        nid.uCallbackMessage = TrayCallbackMsg;
        nid.hIcon = _hIcon;
        nid.szTip = _tip;
        _added = NativeMethods.ShellNotifyIcon(NativeMethods.NimAdd, ref nid);
    }

    private nint? HandleMessage(uint msg, nint wParam, nint lParam)
    {
        if (_taskbarCreatedMsg != 0 && msg == _taskbarCreatedMsg)
        {
            AddIcon();
            return 0;
        }

        if (msg == TrayCallbackMsg)
        {
            int mouseMsg = unchecked((int)(lParam.ToInt64() & 0xFFFF));
            if (mouseMsg is NativeMethods.WmLButtonUp or NativeMethods.WmLButtonDblClk)
            {
                _onLeftClick();
                return 0;
            }
            if (mouseMsg == NativeMethods.WmRButtonUp)
            {
                ShowContextMenu();
                return 0;
            }
        }

        return null;
    }

    private void ShowContextMenu()
    {
        if (_disposed || _window.Handle == 0)
            return;

        IReadOnlyList<TrayMenuEntry> entries = _menuBuilder();
        nint hMenu = NativeMethods.CreatePopupMenu();
        if (hMenu == 0)
            return;

        var actions = new Dictionary<int, Action>();
        int nextId = 100;
        try
        {
            PopulateMenu(hMenu, entries, actions, ref nextId);

            NativeMethods.GetCursorPos(out var pt);
            NativeMethods.SetForegroundWindow(_window.Handle);
            int chosen = NativeMethods.TrackPopupMenuEx(
                hMenu,
                NativeMethods.TpmRightButton | NativeMethods.TpmBottomAlign | NativeMethods.TpmReturnCmd,
                pt.X,
                pt.Y,
                _window.Handle,
                0);
            NativeMethods.PostMessage(_window.Handle, 0, 0, 0);

            if (chosen > 0 && actions.TryGetValue(chosen, out var callback))
                callback();
        }
        finally
        {
            NativeMethods.DestroyMenu(hMenu);
        }
    }

    private static void PopulateMenu(
        nint hMenu,
        IReadOnlyList<TrayMenuEntry> entries,
        Dictionary<int, Action> actions,
        ref int nextId)
    {
        foreach (var entry in entries)
        {
            if (entry.IsSeparator)
            {
                NativeMethods.AppendMenu(hMenu, NativeMethods.MfSeparator, 0, null);
                continue;
            }

            if (entry.SubItems is { Count: > 0 } subItems)
            {
                nint hSub = NativeMethods.CreatePopupMenu();
                if (hSub != 0)
                {
                    PopulateMenu(hSub, subItems, actions, ref nextId);
                    NativeMethods.AppendMenu(hMenu, NativeMethods.MfPopup | NativeMethods.MfString, (nuint)hSub, entry.Text);
                }
                continue;
            }

            int id = nextId++;
            uint flags = NativeMethods.MfString | (entry.IsChecked ? NativeMethods.MfChecked : 0u);
            NativeMethods.AppendMenu(hMenu, flags, (nuint)id, entry.Text);
            if (entry.OnClick is not null)
                actions[id] = entry.OnClick;
        }
    }

    private NativeMethods.NotifyIconDataW CreateData(uint flags) => new()
    {
        cbSize = (uint)Marshal.SizeOf<NativeMethods.NotifyIconDataW>(),
        hWnd = _window.Handle,
        uID = TrayIconId,
        uFlags = flags,
        szTip = string.Empty,
        szInfo = string.Empty,
        szInfoTitle = string.Empty
    };

    private static string TruncateTip(string tip) =>
        string.IsNullOrEmpty(tip) ? "Nasseq" : (tip.Length > 127 ? tip[..127] : tip);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_added && _window.Handle != 0)
        {
            var nid = CreateData(0);
            NativeMethods.ShellNotifyIcon(NativeMethods.NimDelete, ref nid);
            _added = false;
        }

        _window.Dispose();

        if (_ownsIcon && _hIcon != 0)
        {
            NativeMethods.DestroyIcon(_hIcon);
            _hIcon = 0;
            _ownsIcon = false;
        }
    }
}
