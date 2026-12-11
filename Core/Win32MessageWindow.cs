using System;
using System.Runtime.InteropServices;

namespace WinUI.Core;

/// <summary>
/// Lightweight Win32 hidden message-only window replacing System.Windows.Forms.NativeWindow.
/// Receives global WM_HOTKEY and custom tray/taskbar messages without loading WinForms assemblies.
/// </summary>
internal sealed class Win32MessageWindow : IDisposable
{
    private readonly string _className;
    private readonly nint _hInstance;
    private readonly NativeMethods.WndProcDelegate _wndProcDelegate;
    private readonly Func<uint, nint, nint, nint?> _messageHandler;
    private bool _disposed;

    public nint Handle { get; private set; }

    public Win32MessageWindow(string prefix, Func<uint, nint, nint, nint?> messageHandler)
    {
        _messageHandler = messageHandler;
        _className = $"Nasseq_{prefix}_{Guid.NewGuid():N}";
        _hInstance = NativeMethods.GetModuleHandle(null);
        _wndProcDelegate = WndProc;

        var wc = new NativeMethods.WndClassExW
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WndClassExW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
            hInstance = _hInstance,
            lpszClassName = _className
        };

        NativeMethods.RegisterClassEx(ref wc);

        // Top-level invisible helper window (not HWND_MESSAGE) so it can receive both WM_HOTKEY and TaskbarCreated broadcasts.
        Handle = NativeMethods.CreateWindowEx(
            0,
            _className,
            _className,
            0,
            0, 0, 0, 0,
            0, 0, _hInstance, 0);
    }

    private nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        nint? handled = _messageHandler(msg, wParam, lParam);
        return handled ?? NativeMethods.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (Handle != 0)
        {
            NativeMethods.DestroyWindow(Handle);
            Handle = 0;
        }
        NativeMethods.UnregisterClass(_className, _hInstance);
    }
}
