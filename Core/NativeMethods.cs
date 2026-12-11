using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;

namespace WinUI.Core;

internal static class NativeMethods
{
    internal const int StyleIndex = -16;
    internal const int ExtendedStyle = -20;
    internal const long WsBorder = 0x00800000;
    internal const long WsDlgFrame = 0x00400000;
    internal const long WsThickFrame = 0x00040000;
    internal const long WsSysMenu = 0x00080000;
    internal const long WsPopup = 0x80000000;
    internal const long WsExWindowEdge = 0x00000100;
    internal const long WsExDlgModalFrame = 0x00000001;
    internal const uint SwpNoSize = 0x0001;
    internal const uint SwpNoMove = 0x0002;
    internal const uint SwpNoZOrder = 0x0004;
    internal const uint SwpNoActivate = 0x0010;
    internal const uint SwpFrameChanged = 0x0020;
    internal const long ToolWindow = 0x80;
    internal const long AppWindow = 0x40000;
    internal const long NoActivate = 0x08000000;
    internal const int RootOwner = 3;
    internal const int Cloaked = 14;
    internal const int Restore = 9;

    internal const int VkControl = 0x11;
    internal const int VkShift = 0x10;
    internal const int VkMenu = 0x12; // Alt
    internal const int VkTab = 0x09;
    internal const int VkEscape = 0x1B;
    internal const uint VkLeft = 0x25;
    internal const uint VkRight = 0x27;
    internal const uint VkMediaNextTrack = 0xB0;
    internal const uint VkMediaPrevTrack = 0xB1;

    internal const uint ModAlt = 0x0001;
    internal const uint ModControl = 0x0002;
    internal const uint ModShift = 0x0004;
    internal const uint ModNoRepeat = 0x4000;

    internal const int WmHotkey = 0x0312;
    internal const int WmNcLButtonDown = 0x00A1;
    internal const nint HtCaption = 2;
    internal const uint WmClose = 0x0010;

    internal const int WhKeyboardLl = 13;
    internal const int WhMouseLl = 14;
    internal const int WmKeyDown = 0x0100;
    internal const int WmKeyUp = 0x0101;
    internal const int WmSysKeyDown = 0x0104;
    internal const int WmSysKeyUp = 0x0105;
    internal const int WmLButtonDown = 0x0201;
    internal const int WmLButtonUp = 0x0202;
    internal const int WmRButtonDown = 0x0204;
    internal const int WmRButtonUp = 0x0205;
    internal const int WmMButtonDown = 0x0207;
    internal const int WmMButtonUp = 0x0208;
    internal const int WmXButtonDown = 0x020B;
    internal const int WmXButtonUp = 0x020C;
    internal const int WmAppCommand = 0x0319;

    internal const int WmNcCalcSize = 0x0083;
    internal const int WmStyleChanging = 0x007C;
    internal const int DwmwaNcRenderingPolicy = 2;
    internal const int DwmncrpDisabled = 1;
    internal const int DwmwaUseImmersiveDarkMode = 20;
    internal const int DwmwaWindowCornerPreference = 33;
    internal const int DwmwaBorderColor = 34;
    internal const int DwmwaCloak = 13;
    internal const int WmWindowPosChanging = 0x0046;
    internal const int DwmwcpDoNotRound = 1;
    internal const int DwmwcpRound = 2;
    internal const uint DwmwaColorNone = 0xFFFFFFFE;

    internal delegate bool EnumWindowsCallback(nint hwnd, nint parameter);
    internal delegate nint LowLevelKeyboardProc(int nCode, nint wParam, nint lParam);
    internal delegate nint LowLevelMouseProc(int nCode, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    internal struct MsLlHookStruct
    {
        public Win32Point pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KbdLlHookStruct
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FileTime
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;

        public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    internal delegate nint SubclassProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint idSubclass, nuint refData);

    [StructLayout(LayoutKind.Sequential)]
    internal struct StyleStruct
    {
        public uint styleOld;
        public uint styleNew;
    }

    [DllImport("comctl32.dll")]
    internal static extern bool SetWindowSubclass(nint hwnd, SubclassProc pfnSubclass, nuint idSubclass, nuint dwRefData);

    [DllImport("comctl32.dll")]
    internal static extern nint DefSubclassProc(nint hwnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    internal static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    internal static extern bool UnregisterHotKey(nint hwnd, int id);

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    internal static extern nint SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    internal static extern nint SetWindowsMouseHookEx(int idHook, LowLevelMouseProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    internal static extern nint WindowFromPoint(Win32Point point);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    internal static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
    internal static extern nint GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    internal static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);

    [DllImport("user32.dll")]
    internal static extern bool EnumChildWindows(nint parent, EnumWindowsCallback callback, nint parameter);

    [DllImport("user32.dll")]
    internal static extern bool ClientToScreen(nint hwnd, ref Win32Point lpPoint);

    [DllImport("user32.dll")]
    internal static extern int MapWindowPoints(nint hWndFrom, nint hWndTo, ref RectStruct lpPoints, uint cPoints);

    [DllImport("user32.dll")]
    internal static extern nint GetShellWindow();

    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    internal static extern bool SetForegroundWindow(nint hwnd);

    [DllImport("user32.dll")]
    internal static extern bool IsWindow(nint hwnd);

    [DllImport("user32.dll")]
    internal static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    internal static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll")]
    internal static extern nint GetAncestor(nint hwnd, uint flags);

    [DllImport("user32.dll")]
    internal static extern nint GetLastActivePopup(nint hwnd);

    [DllImport("user32.dll")]
    internal static extern nint GetWindow(nint hwnd, uint cmd);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    internal static extern nint GetWindowLongPtr(nint hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    internal static extern nint SetWindowLongPtr(nint hwnd, int index, nint newValue);

    [DllImport("user32.dll")]
    internal static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
    internal static extern nint GetClassLongPtr(nint hwnd, int index);

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode)]
    internal static extern int GetWindowText(nint hwnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)]
    internal static extern int GetClassName(nint hwnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    internal static extern int GetWindowTextLength(nint hwnd);

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    internal static extern nint SendMessageTimeout(nint hwnd, uint message, nuint wParam, nint lParam, uint flags, uint timeout, out nint result);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    internal static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    internal static extern bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
    internal static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll")]
    internal static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    internal static extern bool ShowWindow(nint hwnd, int command);

    [DllImport("user32.dll")]
    internal static extern bool ShowWindowAsync(nint hwnd, int command);

    [DllImport("user32.dll")]
    internal static extern bool FlashWindow(nint hwnd, bool invert);

    [DllImport("user32.dll")]
    internal static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    internal static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")]
    internal static extern uint GetDpiForWindow(nint hwnd);

    [StructLayout(LayoutKind.Sequential)]
    internal struct Win32Point
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    internal static extern bool GetCursorPos(out Win32Point point);

    [DllImport("gdi32.dll")]
    internal static extern nint CreateRoundRectRgn(int left, int top, int right, int bottom, int widthEllipse, int heightEllipse);

    [DllImport("gdi32.dll")]
    internal static extern nint CreateEllipticRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    internal static extern bool DeleteObject(nint obj);

    [DllImport("user32.dll")]
    internal static extern int SetWindowRgn(nint hwnd, nint region, bool redraw);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    [DllImport("user32.dll", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode)]
    internal static extern nint FindWindow(string? className, string? windowName);

    [DllImport("user32.dll", EntryPoint = "FindWindowExW", CharSet = CharSet.Unicode)]
    internal static extern nint FindWindowEx(nint parent, nint childAfter, string? className, string? windowName);

    [DllImport("user32.dll")]
    internal static extern int SetWindowCompositionAttribute(nint hwnd, ref WindowCompositionAttributeData data);

    [DllImport("shell32.dll")]
    internal static extern nuint SHAppBarMessage(uint dwMessage, ref AppBarData pData);

    [DllImport("shell32.dll")]
    internal static extern void SHChangeNotify(int wEventId, uint uFlags, nint dwItem1, nint dwItem2);

    [StructLayout(LayoutKind.Sequential)]
    internal struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    internal delegate nint WndProcDelegate(nint hwnd, uint msg, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct WndClassExW
    {
        public uint cbSize;
        public uint style;
        public nint lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public nint hInstance;
        public nint hIcon;
        public nint hCursor;
        public nint hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public nint hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct NotifyIconDataW
    {
        public uint cbSize;
        public nint hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public nint hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public nint hBalloonIcon;
    }

    internal const int WmLButtonDblClk = 0x0203;
    internal const int WmUser = 0x0400;
    internal const uint NimAdd = 0x00000000;
    internal const uint NimModify = 0x00000001;
    internal const uint NimDelete = 0x00000002;
    internal const uint NifMessage = 0x00000001;
    internal const uint NifIcon = 0x00000002;
    internal const uint NifTip = 0x00000004;
    internal const uint NifInfo = 0x00000010;
    internal const uint NiifInfo = 0x00000001;
    internal const uint ImageIcon = 1;
    internal const uint LrLoadFromFile = 0x00000010;
    internal const uint LrDefaultSize = 0x00000040;
    internal const uint MfString = 0x00000000;
    internal const uint MfSeparator = 0x00000800;
    internal const uint MfChecked = 0x00000008;
    internal const uint MfPopup = 0x00000010;
    internal const uint TpmRightButton = 0x0002;
    internal const uint TpmBottomAlign = 0x0020;
    internal const uint TpmReturnCmd = 0x0100;

    [DllImport("user32.dll", EntryPoint = "RegisterClassExW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern ushort RegisterClassEx(ref WndClassExW lpwcx);

    [DllImport("user32.dll", EntryPoint = "UnregisterClassW", CharSet = CharSet.Unicode)]
    internal static extern bool UnregisterClass(string lpClassName, nint hInstance);

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern nint CreateWindowEx(
        uint exStyle, string className, string windowName, uint style,
        int x, int y, int width, int height,
        nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll")]
    internal static extern bool DestroyWindow(nint hwnd);

    [DllImport("user32.dll", EntryPoint = "DefWindowProcW")]
    internal static extern nint DefWindowProc(nint hwnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode)]
    internal static extern nint LoadImage(nint hInst, string name, uint type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll", EntryPoint = "LoadIconW")]
    internal static extern nint LoadIcon(nint hInstance, nint lpIconName);

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    internal static extern bool ShellNotifyIcon(uint dwMessage, ref NotifyIconDataW lpData);

    [DllImport("user32.dll")]
    internal static extern nint CreatePopupMenu();

    [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
    internal static extern bool AppendMenu(nint hMenu, uint uFlags, nuint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    internal static extern int TrackPopupMenuEx(nint hMenu, uint uFlags, int x, int y, nint hwnd, nint lptpm);

    [DllImport("user32.dll")]
    internal static extern bool DestroyMenu(nint hMenu);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode)]
    internal static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode)]
    internal static extern bool SystemParametersInfoGet(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);

    [DllImport("user32.dll")]
    internal static extern bool GetLastInputInfo(ref LastInputInfo plii);

    [DllImport("user32.dll")]
    internal static extern bool LockWorkStation();

    [DllImport("user32.dll")]
    internal static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll")]
    internal static extern nint MonitorFromPoint(Win32Point pt, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
    internal static extern bool GetMonitorInfo(nint hMonitor, ref MonitorInfo lpmi);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern nint OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern nint VirtualAllocEx(nint hProcess, nint lpAddress, nuint dwSize, uint flAllocationType, uint flProtect);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool VirtualFreeEx(nint hProcess, nint lpAddress, nuint dwSize, uint dwFreeType);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool ReadProcessMemory(nint hProcess, nint lpBaseAddress, nint lpBuffer, nuint nSize, out nuint lpNumberOfBytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool CloseHandle(nint hObject);

    [StructLayout(LayoutKind.Sequential)]
    internal struct RectStruct
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct MonitorInfo
    {
        public int cbSize;
        public RectStruct rcMonitor;
        public RectStruct rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WindowPos
    {
        public nint hwnd;
        public nint hwndInsertAfter;
        public int x;
        public int y;
        public int cx;
        public int cy;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WindowCompositionAttributeData
    {
        public int Attribute;
        public nint Data;
        public int SizeOfData;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AccentPolicy
    {
        public int AccentState;
        public uint AccentFlags;
        public uint GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AppBarRect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AppBarData
    {
        public int cbSize;
        public nint hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public AppBarRect rc;
        public nint lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct LastInputInfo
    {
        public uint cbSize;
        public uint dwTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct ShFileInfo
    {
        public nint hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW", CharSet = CharSet.Unicode)]
    internal static extern nint SHGetFileInfo(string pszPath, uint dwFileAttributes, ref ShFileInfo psfi, uint cbFileInfo, uint uFlags);

    [DllImport("shell32.dll", EntryPoint = "#727")]
    internal static extern int SHGetImageList(int iImageList, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);

    [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IImageList
    {
        int Add(nint hbmImage, nint hbmMask, ref int pi);
        int ReplaceIcon(int i, nint hicon, ref int pi);
        int SetOverlayImage(int iImage, int iOverlay);
        int Replace(int i, nint hbmImage, nint hbmMask);
        int AddMasked(nint hbmImage, int crMask, ref int pi);
        int Draw(nint pimldp);
        int Remove(int i);
        int GetIcon(int i, int flags, out nint picon);
    }

    [DllImport("user32.dll")]
    internal static extern bool DestroyIcon(nint hIcon);

    [DllImport("shell32.dll")]
    internal static extern void DragAcceptFiles(nint hwnd, bool fAccept);

    [DllImport("shell32.dll", EntryPoint = "DragQueryFileW", CharSet = CharSet.Unicode)]
    internal static extern uint DragQueryFile(nint hDrop, uint iFile, StringBuilder? lpszFile, uint cch);

    [DllImport("shell32.dll")]
    internal static extern void DragFinish(nint hDrop);

    [DllImport("user32.dll")]
    internal static extern bool ChangeWindowMessageFilterEx(nint hwnd, uint message, uint action, nint changeFilterStruct);

    private static readonly SubclassProc BorderlessSubclass = BorderlessWndProc;
    private static readonly ConcurrentDictionary<nint, Action<string[]>> DropHandlers = new();
    private static readonly ConcurrentDictionary<nint, byte> DesktopLayerHwnds = new();
    private static readonly uint IpcMessageId = RegisterWindowMessage("NASSEQ_GLASS_IPC_ACTION_V1");
    private static Action<int>? _ipcHandler;

    internal static void RegisterIpcHandler(Action<int> handler) => _ipcHandler = handler;

    internal static bool SendIpcCommandToRunningInstance(int commandId)
    {
        bool sent = false;
        var sb = new StringBuilder(256);
        EnumWindows((hwnd, _) =>
        {
            sb.Clear();
            GetWindowText(hwnd, sb, sb.Capacity);
            string title = sb.ToString();
            if (title.Contains("نسّق —", StringComparison.Ordinal) ||
                title.StartsWith("Nasseq —", StringComparison.Ordinal))
            {
                PostMessage(hwnd, IpcMessageId, (nint)commandId, 0);
                sent = true;
                return false;
            }
            return true;
        }, 0);
        return sent;
    }

    internal static void InstallBorderlessSubclass(nint hwnd) =>
        SetWindowSubclass(hwnd, BorderlessSubclass, 1, 0);

    internal static void PinToDesktopLayer(nint hwnd)
    {
        DesktopLayerHwnds[hwnd] = 1;
        SendToDesktopBottom(hwnd);
    }

    internal static void UnpinFromDesktopLayer(nint hwnd) =>
        DesktopLayerHwnds.TryRemove(hwnd, out _);

    internal static void SendToDesktopBottom(nint hwnd)
    {
        if (hwnd == 0)
            return;
        SetWindowPos(hwnd, (nint)1 /* HWND_BOTTOM */, 0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    internal static void PromoteOwnedPopupsToTop(nint ownerHwnd)
    {
        // Push all other Desktop Layer 1 windows (other folders, widgets, dock) behind the active owner + its PopupHost
        // so right-click menus always appear cleanly above all desktop widgets & folders while staying behind normal apps.
        foreach (nint desktopHwnd in DesktopLayerHwnds.Keys)
        {
            if (desktopHwnd != ownerHwnd && IsWindow(desktopHwnd) && IsWindowVisible(desktopHwnd))
                SendToDesktopBottom(desktopHwnd);
        }

        uint selfPid = (uint)Environment.ProcessId;
        var cls = new StringBuilder(128);
        var txt = new StringBuilder(64);
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || hwnd == ownerHwnd)
                return true;

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid != selfPid || DesktopLayerHwnds.ContainsKey(hwnd))
                return true;

            nint owner = GetWindow(hwnd, 4 /* GW_OWNER */);
            cls.Clear();
            GetClassName(hwnd, cls, cls.Capacity);
            string className = cls.ToString();

            txt.Clear();
            GetWindowText(hwnd, txt, txt.Capacity);
            string title = txt.ToString();

            bool isPopupBridge = (owner != 0 && DesktopLayerHwnds.ContainsKey(owner)) ||
                                 className.Contains("Popup", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(title, "PopupHost", StringComparison.OrdinalIgnoreCase);

            if (isPopupBridge)
            {
                SetWindowPos(hwnd, (nint)(-1) /* HWND_TOPMOST */, 0, 0, 0, 0,
                    SwpNoMove | SwpNoSize | SwpNoActivate);
            }
            return true;
        }, 0);
    }

    internal static void AttachTopMostPopupBehavior(
        Microsoft.UI.Xaml.Controls.Primitives.FlyoutBase flyout,
        Microsoft.UI.Dispatching.DispatcherQueue dispatcher,
        nint ownerHwnd)
    {
        Microsoft.UI.Dispatching.DispatcherQueueTimer? timer = null;
        flyout.Opened += (_, _) =>
        {
            PromoteOwnedPopupsToTop(ownerHwnd);
            timer?.Stop();
            int ticks = 0;
            timer = dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(35);
            timer.Tick += (_, _) =>
            {
                PromoteOwnedPopupsToTop(ownerHwnd);
                if (++ticks >= 12)
                    timer?.Stop();
            };
            timer.Start();
        };
        flyout.Closed += (_, _) =>
        {
            timer?.Stop();
            timer = null;
        };
    }

    internal static void SetWindowCloaked(nint hwnd, bool cloaked)
    {
        if (hwnd == 0)
            return;
        int val = cloaked ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DwmwaCloak, ref val, sizeof(int));
    }

    internal static void GetMonitorWorkArea(nint hwnd, bool useCursorIfZero, out int left, out int top, out int width, out int height)
    {
        const uint MonitorDefaultToNearest = 2;
        const uint MonitorDefaultToPrimary = 1;
        nint hMon = 0;
        if (hwnd != 0)
            hMon = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (hMon == 0 && useCursorIfZero && GetCursorPos(out var pt))
            hMon = MonitorFromPoint(pt, MonitorDefaultToNearest);
        if (hMon == 0)
            hMon = MonitorFromPoint(new Win32Point { X = 0, Y = 0 }, MonitorDefaultToPrimary);

        var mi = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (hMon != 0 && GetMonitorInfo(hMon, ref mi))
        {
            left = mi.rcWork.Left;
            top = mi.rcWork.Top;
            width = Math.Max(320, mi.rcWork.Right - mi.rcWork.Left);
            height = Math.Max(240, mi.rcWork.Bottom - mi.rcWork.Top);
            return;
        }

        left = 0;
        top = 0;
        width = 1920;
        height = 1032;
    }

    internal static void GetPrimaryWorkArea(out int left, out int top, out int width, out int height)
    {
        nint hMon = MonitorFromPoint(new Win32Point { X = 0, Y = 0 }, 1 /* MONITOR_DEFAULTTOPRIMARY */);
        var mi = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (hMon != 0 && GetMonitorInfo(hMon, ref mi))
        {
            left = mi.rcWork.Left;
            top = mi.rcWork.Top;
            width = Math.Max(320, mi.rcWork.Right - mi.rcWork.Left);
            height = Math.Max(240, mi.rcWork.Bottom - mi.rcWork.Top);
            return;
        }
        left = 0;
        top = 0;
        width = 1920;
        height = 1032;
    }

    /// <summary>
    /// Returns the monitor work area while also reserving the Windows Taskbar strip
    /// when Windows Taskbar Auto-Hide is active, so bottom-docked Nasseq bars and grid zones
    /// never collide with the popping Windows Taskbar.
    /// </summary>
    internal static void GetDockSafeWorkArea(nint hwnd, bool useCursorIfZero, out int left, out int top, out int width, out int height)
    {
        const uint MonitorDefaultToNearest = 2;
        const uint MonitorDefaultToPrimary = 1;
        nint hMon = 0;
        if (hwnd != 0)
            hMon = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (hMon == 0 && useCursorIfZero && GetCursorPos(out var pt))
            hMon = MonitorFromPoint(pt, MonitorDefaultToNearest);
        if (hMon == 0)
            hMon = MonitorFromPoint(new Win32Point { X = 0, Y = 0 }, MonitorDefaultToPrimary);

        var mi = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (hMon == 0 || !GetMonitorInfo(hMon, ref mi))
        {
            GetPrimaryWorkArea(out left, out top, out width, out height);
            return;
        }

        int workL = mi.rcWork.Left;
        int workT = mi.rcWork.Top;
        int workR = mi.rcWork.Right;
        int workB = mi.rcWork.Bottom;

        try
        {
            var abdState = new AppBarData { cbSize = Marshal.SizeOf<AppBarData>() };
            bool osAutoHide = (SHAppBarMessage(4 /* ABM_GETSTATE */, ref abdState).ToUInt64() & 1UL) != 0;
            bool appAutoHide = string.Equals(AppSettings.Current.TaskbarStyle, nameof(TaskbarStyleMode.AutoHide), StringComparison.OrdinalIgnoreCase);

            if (osAutoHide || appAutoHide)
            {
                nint tray = FindWindow("Shell_TrayWnd", null);
                double tbScale = Math.Max(96u, tray != 0 ? GetDpiForWindow(tray) : 96u) / 96.0;
                int minThick = (int)Math.Round(48 * tbScale);
                int maxThick = (int)Math.Round(96 * tbScale);

                var abdPos = new AppBarData { cbSize = Marshal.SizeOf<AppBarData>(), hWnd = tray };
                if (SHAppBarMessage(5 /* ABM_GETTASKBARPOS */, ref abdPos) != 0)
                {
                    bool sameMonitor =
                        abdPos.rc.Right > mi.rcMonitor.Left && abdPos.rc.Left < mi.rcMonitor.Right &&
                        abdPos.rc.Bottom > mi.rcMonitor.Top && abdPos.rc.Top < mi.rcMonitor.Bottom;
                    if (sameMonitor)
                    {
                        int rawThick = (abdPos.uEdge is 1 or 3)
                            ? (abdPos.rc.Bottom - abdPos.rc.Top)
                            : (abdPos.rc.Right - abdPos.rc.Left);
                        int thick = Math.Clamp(rawThick > 0 ? rawThick : minThick, minThick, maxThick);
                        switch (abdPos.uEdge)
                        {
                            case 0: // Left
                                workL = Math.Max(workL, mi.rcMonitor.Left + thick);
                                break;
                            case 1: // Top
                                workT = Math.Max(workT, mi.rcMonitor.Top + thick);
                                break;
                            case 2: // Right
                                workR = Math.Min(workR, mi.rcMonitor.Right - thick);
                                break;
                            default: // 3 = Bottom
                                workB = Math.Min(workB, mi.rcMonitor.Bottom - thick);
                                break;
                        }
                    }
                }
                else
                {
                    workB = Math.Min(workB, mi.rcMonitor.Bottom - minThick);
                }
            }
        }
        catch { }

        left = workL;
        top = workT;
        width = Math.Max(320, workR - workL);
        height = Math.Max(240, workB - workT);
    }

    internal static void GetPrimaryDockSafeWorkArea(out int left, out int top, out int width, out int height)
        => GetDockSafeWorkArea(0, useCursorIfZero: false, out left, out top, out width, out height);

    internal static void GetCursorWorkArea(out int left, out int top, out int width, out int height)
    {
        if (GetCursorPos(out var pt))
        {
            nint monitor = MonitorFromPoint(pt, 2 /* MONITOR_DEFAULTTONEAREST */);
            var mi = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
            if (monitor != 0 && GetMonitorInfo(monitor, ref mi))
            {
                left = mi.rcWork.Left;
                top = mi.rcWork.Top;
                width = mi.rcWork.Right - mi.rcWork.Left;
                height = mi.rcWork.Bottom - mi.rcWork.Top;
                return;
            }
        }
        GetPrimaryWorkArea(out left, out top, out width, out height);
    }

    internal static void GetPrimaryScreenBounds(out int left, out int top, out int width, out int height)
    {
        nint monitor = MonitorFromPoint(new Win32Point { X = 0, Y = 0 }, 1 /* MONITOR_DEFAULTTOPRIMARY */);
        var mi = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (monitor != 0 && GetMonitorInfo(monitor, ref mi))
        {
            left = mi.rcMonitor.Left;
            top = mi.rcMonitor.Top;
            width = mi.rcMonitor.Right - mi.rcMonitor.Left;
            height = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
            return;
        }
        left = 0;
        top = 0;
        width = 1920;
        height = 1080;
    }

    internal static void EnableFileDrop(nint hwnd, Action<string[]> onDropped)
    {
        DropHandlers[hwnd] = onDropped;
        ChangeWindowMessageFilterEx(hwnd, 0x0233 /* WM_DROPFILES */, 1 /* MSGFLT_ALLOW */, 0);
        ChangeWindowMessageFilterEx(hwnd, 0x0049 /* WM_COPYGLOBALDATA */, 1, 0);
        DragAcceptFiles(hwnd, true);
    }

    internal static void RemoveFileDrop(nint hwnd) => DropHandlers.TryRemove(hwnd, out _);

    private static nint BorderlessWndProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint idSubclass, nuint refData)
    {
        if (IpcMessageId != 0 && msg == IpcMessageId && _ipcHandler is not null)
        {
            int cmd = (int)wParam.ToInt64();
            _ipcHandler(cmd);
            return 0;
        }

        if (msg == WmWindowPosChanging && lParam != 0 && DesktopLayerHwnds.ContainsKey(hwnd))
        {
            var wp = Marshal.PtrToStructure<WindowPos>(lParam);
            if ((wp.flags & SwpNoZOrder) == 0 && wp.hwndInsertAfter != (nint)1 /* HWND_BOTTOM */)
            {
                wp.hwndInsertAfter = (nint)1;
                Marshal.StructureToPtr(wp, lParam, false);
            }
        }

        if (msg == 0x0233 /* WM_DROPFILES */ && DropHandlers.TryGetValue(hwnd, out var onDropped))
        {
            try
            {
                uint count = DragQueryFile(wParam, 0xFFFFFFFF, null, 0);
                if (count > 0)
                {
                    var paths = new string[count];
                    var sb = new StringBuilder(512);
                    for (uint i = 0; i < count; i++)
                    {
                        sb.Clear();
                        DragQueryFile(wParam, i, sb, (uint)sb.Capacity);
                        paths[i] = sb.ToString();
                    }
                    onDropped(paths);
                }
            }
            catch { }
            finally
            {
                DragFinish(wParam);
            }
            return 0;
        }

        if (msg == WmNcCalcSize && wParam != 0)
        {
            // Returning 0 with unmodified NCCALCSIZE_PARAMS removes the entire Win32 non-client frame (no 1-2px white border).
            return 0;
        }

        if (msg == WmStyleChanging && wParam == StyleIndex && lParam != 0)
        {
            var ss = Marshal.PtrToStructure<StyleStruct>(lParam);
            ss.styleNew = (uint)((ss.styleNew & ~(WsDlgFrame | WsBorder | WsThickFrame | WsSysMenu)) | WsPopup);
            Marshal.StructureToPtr(ss, lParam, false);
        }

        return DefSubclassProc(hwnd, msg, wParam, lParam);
    }

    internal static void ApplyBorderlessGlassFrame(nint hwnd)
    {
        // Strip WS_DLGFRAME / WS_BORDER / WS_THICKFRAME / WS_SYSMENU & WS_EX_WINDOWEDGE
        long style = GetWindowLongPtr(hwnd, StyleIndex).ToInt64();
        long cleanStyle = (style & ~(WsDlgFrame | WsBorder | WsThickFrame | WsSysMenu)) | WsPopup;
        if (cleanStyle != style)
            SetWindowLongPtr(hwnd, StyleIndex, (nint)cleanStyle);

        long exStyle = GetWindowLongPtr(hwnd, ExtendedStyle).ToInt64();
        long cleanEx = exStyle & ~(WsExWindowEdge | WsExDlgModalFrame);
        if (cleanEx != exStyle)
            SetWindowLongPtr(hwnd, ExtendedStyle, (nint)cleanEx);

        SetWindowPos(hwnd, 0, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);

        int dark = 1;
        DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));
        int corner = DwmwcpRound;
        DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref corner, sizeof(int));
        int none = unchecked((int)DwmwaColorNone);
        DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref none, sizeof(int));
    }

    internal static void ApplyCircularGlassFrame(nint hwnd, int sizePx)
    {
        long style = GetWindowLongPtr(hwnd, StyleIndex).ToInt64();
        long cleanStyle = (style & ~(WsDlgFrame | WsBorder | WsThickFrame | WsSysMenu)) | WsPopup;
        if (cleanStyle != style)
            SetWindowLongPtr(hwnd, StyleIndex, (nint)cleanStyle);

        long exStyle = GetWindowLongPtr(hwnd, ExtendedStyle).ToInt64();
        long cleanEx = exStyle & ~(WsExWindowEdge | WsExDlgModalFrame);
        if (cleanEx != exStyle)
            SetWindowLongPtr(hwnd, ExtendedStyle, (nint)cleanEx);

        SetWindowPos(hwnd, 0, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);

        // Disable DWM non-client rendering & square shadow around the circular region.
        int ncrp = DwmncrpDisabled;
        DwmSetWindowAttribute(hwnd, DwmwaNcRenderingPolicy, ref ncrp, sizeof(int));
        int noRound = DwmwcpDoNotRound;
        DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref noRound, sizeof(int));
        int none = unchecked((int)DwmwaColorNone);
        DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref none, sizeof(int));

        nint region = CreateEllipticRgn(0, 0, sizePx, sizePx);
        if (region != 0 && SetWindowRgn(hwnd, region, true) == 0)
            DeleteObject(region);
    }

    internal static void ApplyRoundedGlassFrame(nint hwnd, int widthPx, int heightPx, int cornerRadiusPx)
    {
        long style = GetWindowLongPtr(hwnd, StyleIndex).ToInt64();
        long cleanStyle = (style & ~(WsDlgFrame | WsBorder | WsThickFrame | WsSysMenu)) | WsPopup;
        if (cleanStyle != style)
            SetWindowLongPtr(hwnd, StyleIndex, (nint)cleanStyle);

        long exStyle = GetWindowLongPtr(hwnd, ExtendedStyle).ToInt64();
        long cleanEx = exStyle & ~(WsExWindowEdge | WsExDlgModalFrame);
        if (cleanEx != exStyle)
            SetWindowLongPtr(hwnd, ExtendedStyle, (nint)cleanEx);

        SetWindowPos(hwnd, 0, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);

        // Strip DWM non-client frame and 8px DWM rounding/shadow so the window clips cleanly to the glass card curve.
        int ncrp = DwmncrpDisabled;
        DwmSetWindowAttribute(hwnd, DwmwaNcRenderingPolicy, ref ncrp, sizeof(int));
        int noRound = DwmwcpDoNotRound;
        DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref noRound, sizeof(int));
        int none = unchecked((int)DwmwaColorNone);
        DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref none, sizeof(int));

        int ellipse = Math.Max(2, cornerRadiusPx * 2);
        nint region = CreateRoundRectRgn(0, 0, widthPx + 1, heightPx + 1, ellipse, ellipse);
        if (region != 0 && SetWindowRgn(hwnd, region, true) == 0)
            DeleteObject(region);
    }

    internal static void MinimizeOtherAppWindows()
    {
        uint selfPid = (uint)Environment.ProcessId;
        var cls = new StringBuilder(128);
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd))
                return true;

            if (GetAncestor(hwnd, 2 /* GA_ROOT */) != hwnd)
                return true;

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == selfPid || pid == 0)
                return true;

            long ex = GetWindowLongPtr(hwnd, ExtendedStyle).ToInt64();
            if ((ex & 0x00000080 /* WS_EX_TOOLWINDOW */) != 0)
                return true;

            if (GetWindowTextLength(hwnd) <= 0)
                return true;

            cls.Clear();
            GetClassName(hwnd, cls, cls.Capacity);
            string className = cls.ToString();
            if (className is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW"
                or "Windows.UI.Core.CoreWindow" or "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow")
                return true;

            ShowWindowAsync(hwnd, 6 /* SW_MINIMIZE */);
            return true;
        }, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InputStruct
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KeybdInput ki;
        [FieldOffset(0)] public MouseInput mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeybdInput
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(nint hwnd);

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, InputStruct[] pInputs, int cbSize);

    private static InputStruct KeyInput(ushort vk, bool keyUp) => new()
    {
        type = 1, // INPUT_KEYBOARD
        U = new InputUnion
        {
            ki = new KeybdInput
            {
                wVk = vk,
                wScan = (ushort)MapVirtualKey(vk, 0),
                dwFlags = (keyUp ? 0x0002u : 0u) | (IsExtendedVk(vk) ? 0x0001u : 0u)
            }
        }
    };

    private static bool IsExtendedVk(ushort vk) =>
        vk is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2D or 0x2E or 0xA3 or 0xA5 or 0xB0 or 0xB1;

    internal static void PostMediaAppCommand(nint hwnd, int appCommand)
    {
        if (hwnd != 0 && IsWindow(hwnd))
            PostMessage(hwnd, WmAppCommand, hwnd, (nint)(appCommand << 16));
    }

    internal static bool IsForegroundBrowserYouTube() =>
        IsBrowserYouTubeWindow(GetForegroundWindow(), preferredProc: null, allowMinimized: false);

    internal static void SendMediaKey(uint vk)
    {
        var inputs = new[] { KeyInput((ushort)vk, false), KeyInput((ushort)vk, true) };
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<InputStruct>());
    }

    internal static void ReleaseHeldModifiers(bool includeShift)
    {
        var list = new System.Collections.Generic.List<InputStruct>(9);
        if (GetAsyncKeyState(0xA2) < 0) list.Add(KeyInput(0xA2, true));
        if (GetAsyncKeyState(0xA3) < 0) list.Add(KeyInput(0xA3, true));
        if (GetAsyncKeyState(VkControl) < 0) list.Add(KeyInput((ushort)VkControl, true));
        if (GetAsyncKeyState(0xA4) < 0) list.Add(KeyInput(0xA4, true));
        if (GetAsyncKeyState(0xA5) < 0) list.Add(KeyInput(0xA5, true));
        if (GetAsyncKeyState(VkMenu) < 0) list.Add(KeyInput((ushort)VkMenu, true));
        if (includeShift)
        {
            if (GetAsyncKeyState(0xA0) < 0) list.Add(KeyInput(0xA0, true));
            if (GetAsyncKeyState(0xA1) < 0) list.Add(KeyInput(0xA1, true));
            if (GetAsyncKeyState(VkShift) < 0) list.Add(KeyInput((ushort)VkShift, true));
        }
        if (list.Count > 0)
            SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf<InputStruct>());
    }

    internal static async System.Threading.Tasks.Task SendShortcutKeyAsync(ushort vkLetter, bool withShift)
    {
        if (withShift)
        {
            var shDown = new[] { KeyInput(0xA0 /* VK_LSHIFT */, false) };
            SendInput(1, shDown, Marshal.SizeOf<InputStruct>());
            await System.Threading.Tasks.Task.Delay(15);
        }

        SendInput(1, [KeyInput(vkLetter, false)], Marshal.SizeOf<InputStruct>());
        await System.Threading.Tasks.Task.Delay(15);
        SendInput(1, [KeyInput(vkLetter, true)], Marshal.SizeOf<InputStruct>());

        if (withShift)
        {
            await System.Threading.Tasks.Task.Delay(15);
            SendInput(1, [KeyInput(0xA0 /* VK_LSHIFT */, true)], Marshal.SizeOf<InputStruct>());
        }
    }

    internal static nint FindYouTubeWindow(string? preferredProc = null, bool includeMinimized = true)
    {
        nint fg = GetForegroundWindow();
        if (IsBrowserYouTubeWindow(fg, preferredProc, allowMinimized: false))
            return fg;

        nint visibleMatch = 0;
        nint minimizedMatch = 0;
        nint visibleAny = 0;
        nint minimizedAny = 0;
        uint selfPid = (uint)Environment.ProcessId;

        EnumWindows((hwnd, _) =>
        {
            if (GetAncestor(hwnd, 2 /* GA_ROOT */) != hwnd)
                return true;
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0 || pid == selfPid)
                return true;

            if (!TryGetYouTubeBrowserProcess(hwnd, pid, out string proc))
                return true;

            bool iconic = IsIconic(hwnd);
            bool prefMatch = !string.IsNullOrEmpty(preferredProc) &&
                             proc.Contains(preferredProc, StringComparison.OrdinalIgnoreCase);

            if (prefMatch)
            {
                if (!iconic && visibleMatch == 0) visibleMatch = hwnd;
                else if (iconic && includeMinimized && minimizedMatch == 0) minimizedMatch = hwnd;
            }
            else
            {
                if (!iconic && visibleAny == 0) visibleAny = hwnd;
                else if (iconic && includeMinimized && minimizedAny == 0) minimizedAny = hwnd;
            }

            return visibleMatch == 0;
        }, 0);

        if (visibleMatch != 0) return visibleMatch;
        if (visibleAny != 0) return visibleAny;
        if (minimizedMatch != 0) return minimizedMatch;
        return minimizedAny;
    }

    private static bool IsBrowserYouTubeWindow(nint hwnd, string? preferredProc, bool allowMinimized)
    {
        if (hwnd == 0 || !IsWindowVisible(hwnd) || (!allowMinimized && IsIconic(hwnd)))
            return false;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (!TryGetYouTubeBrowserProcess(hwnd, pid, out string proc))
            return false;
        return string.IsNullOrEmpty(preferredProc) || proc.Contains(preferredProc, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryGetYouTubeBrowserProcess(nint hwnd, uint pid, out string procName)
    {
        procName = string.Empty;
        if (!IsWindowVisible(hwnd))
            return false;

        var sb = new StringBuilder(256);
        GetWindowText(hwnd, sb, sb.Capacity);
        if (!sb.ToString().Contains("YouTube", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            using var p = System.Diagnostics.Process.GetProcessById((int)pid);
            procName = p.ProcessName.ToLowerInvariant();
            return procName is "chrome" or "chrome_proxy" or "msedge" or "brave" or "firefox" or "opera" or "vivaldi" or "arc" or "zen";
        }
        catch
        {
            return false;
        }
    }
}
