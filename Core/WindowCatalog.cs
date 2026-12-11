using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace WinUI.Core;

internal sealed class WindowEntry
{
    public nint Handle { get; }
    public uint ProcessId { get; }
    public string Title { get; }
    public string ProcessName { get; }
    public string? ExecutablePath { get; }
    public bool IsCurrentForeground { get; }
    public BitmapImage? CachedIcon { get; private set; }

    public WindowEntry(nint handle, uint processId, string title, string processName, string? executablePath, bool isCurrentForeground)
    {
        Handle = handle;
        ProcessId = processId;
        Title = title;
        ProcessName = processName;
        ExecutablePath = executablePath;
        IsCurrentForeground = isCurrentForeground;
        CachedIcon = WindowCatalog.TryGetCachedIcon(handle, executablePath);
    }

    public void RequestIcon(DispatcherQueue dispatcher, Action<BitmapImage> onReady)
    {
        if (CachedIcon is not null)
        {
            onReady(CachedIcon);
            return;
        }

        _ = Task.Run(() =>
        {
            byte[]? pngBytes = WindowCatalog.ExtractIconPng(Handle, ExecutablePath);
            if (pngBytes is null)
                return;

            dispatcher.TryEnqueue(async () =>
            {
                try
                {
                    var image = new BitmapImage();
                    using var stream = new InMemoryRandomAccessStream();
                    using (var writer = new DataWriter(stream))
                    {
                        writer.WriteBytes(pngBytes);
                        await writer.StoreAsync();
                        writer.DetachStream();
                    }
                    stream.Seek(0);
                    await image.SetSourceAsync(stream);
                    CachedIcon = image;
                    WindowCatalog.CacheIcon(Handle, ExecutablePath, image);
                    onReady(image);
                }
                catch
                {
                    // Fallback glyph remains visible.
                }
            });
        });
    }
}

internal static class WindowCatalog
{
    private const uint IconMessage = 0x007F;
    private const uint AbortIfHung = 0x0002;
    private const int ClassSmallIcon = -34;
    private const int ClassIcon = -14;
    private const uint ProcessQueryLimitedInfo = 0x1000;

    private static readonly ConcurrentDictionary<string, BitmapImage> IconCache = new();
    private static readonly ConcurrentDictionary<uint, (string Name, string? ExePath)> ProcessCache = new();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint hObject);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(nint hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

    internal static BitmapImage? TryGetCachedIcon(nint hwnd, string? exePath)
    {
        string key = exePath ?? hwnd.ToString();
        return IconCache.TryGetValue(key, out BitmapImage? img) ? img : null;
    }

    internal static void CacheIcon(nint hwnd, string? exePath, BitmapImage image)
    {
        if (IconCache.Count > 64)
            IconCache.Clear();

        string key = exePath ?? hwnd.ToString();
        IconCache[key] = image;
    }

    internal static List<WindowEntry> GetOpenWindows()
    {
        nint shell = NativeMethods.GetShellWindow();
        nint foreground = NativeMethods.GetForegroundWindow();
        var entries = new List<WindowEntry>(16);
        var title = new StringBuilder(512);

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (hwnd == shell || !NativeMethods.IsWindowVisible(hwnd) || IsCloaked(hwnd))
                return true;

            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0 || pid == Environment.ProcessId)
                return true;

            long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.ExtendedStyle).ToInt64();
            if ((style & NativeMethods.ToolWindow) != 0)
                return true;

            if ((style & NativeMethods.AppWindow) == 0)
            {
                if ((style & NativeMethods.NoActivate) != 0)
                    return true;

                nint owner = NativeMethods.GetAncestor(hwnd, NativeMethods.RootOwner);
                nint lastPopup = NativeMethods.GetLastActivePopup(owner);
                if (owner != hwnd && NativeMethods.IsWindowVisible(owner) && !IsCloaked(owner))
                    return true;
                if (owner != hwnd && lastPopup != hwnd)
                    return true;
            }

            title.Clear();
            if (NativeMethods.GetWindowText(hwnd, title, title.Capacity) > 0)
            {
                string text = title.ToString().Trim();
                if (text.Length > 0 && text != "Program Manager")
                {
                    var (procName, exePath) = ResolveProcessInfoFast(pid);
                    entries.Add(new WindowEntry(hwnd, pid, text, procName, exePath, hwnd == foreground));
                }
            }
            return true;
        }, 0);

        return entries;
    }

    internal static bool Activate(WindowEntry entry)
    {
        if (!NativeMethods.IsWindow(entry.Handle))
            return false;

        NativeMethods.GetWindowThreadProcessId(entry.Handle, out uint pid);
        if (pid != entry.ProcessId)
            return false;

        nint target = NativeMethods.GetLastActivePopup(entry.Handle);
        if (target == 0 || !NativeMethods.IsWindowVisible(target) || IsCloaked(target))
            target = entry.Handle;

        if (NativeMethods.IsIconic(entry.Handle))
            NativeMethods.ShowWindowAsync(entry.Handle, NativeMethods.Restore);

        if (NativeMethods.SetForegroundWindow(target))
            return true;

        NativeMethods.FlashWindow(target, true);
        return false;
    }

    internal static byte[]? ExtractIconPng(nint hwnd, string? executablePath)
    {
        try
        {
            using Icon? icon = ReadIcon(hwnd, executablePath);
            if (icon is null)
                return null;

            using var png = new MemoryStream();
            using var bitmap = icon.ToBitmap();
            bitmap.Save(png, ImageFormat.Png);
            return png.ToArray();
        }
        catch
        {
            return null;
        }
    }

    private static Icon? ReadIcon(nint hwnd, string? executablePath)
    {
        if (!string.IsNullOrEmpty(executablePath))
        {
            try
            {
                Icon? associated = Icon.ExtractAssociatedIcon(executablePath);
                if (associated is not null)
                    return associated;
            }
            catch
            {
                // Fall through to window icon message.
            }
        }

        NativeMethods.SendMessageTimeout(hwnd, IconMessage, 1, 0, AbortIfHung, 12, out nint handle);
        if (handle == 0)
            NativeMethods.SendMessageTimeout(hwnd, IconMessage, 2, 0, AbortIfHung, 12, out handle);
        if (handle == 0)
            handle = NativeMethods.GetClassLongPtr(hwnd, ClassIcon);
        if (handle == 0)
            handle = NativeMethods.GetClassLongPtr(hwnd, ClassSmallIcon);
        if (handle != 0)
        {
            using Icon borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone();
        }

        return null;
    }

    private static (string Name, string? ExePath) ResolveProcessInfoFast(uint pid)
    {
        if (ProcessCache.TryGetValue(pid, out var cached))
            return cached;

        nint hProcess = OpenProcess(ProcessQueryLimitedInfo, false, pid);
        if (hProcess != 0)
        {
            try
            {
                var sb = new StringBuilder(520);
                int capacity = sb.Capacity;
                if (QueryFullProcessImageName(hProcess, 0, sb, ref capacity))
                {
                    string exePath = sb.ToString();
                    string name = Path.GetFileNameWithoutExtension(exePath);
                    var info = (name.Length > 0 ? name : "App", (string?)exePath);
                    if (ProcessCache.Count > 128)
                        ProcessCache.Clear();
                    ProcessCache[pid] = info;
                    return info;
                }
            }
            finally
            {
                CloseHandle(hProcess);
            }
        }

        return ("App", null);
    }

    private static bool IsCloaked(nint hwnd) =>
        NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.Cloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0;
}
