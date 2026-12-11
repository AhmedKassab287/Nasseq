using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace WinUI.Core;

/// <summary>
/// Extracts crisp 48x48 Windows Explorer icons from .exe, .lnk shortcuts, and folders via SHGetImageList/SHGetFileInfo,
/// launches apps/folders/URLs, and provides native WinUI 3 file/folder pickers.
/// </summary>
internal static class AppIconService
{
    private const int MaxCachedIcons = 96;
    private static readonly ConcurrentDictionary<string, byte[]> IconPngCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentQueue<string> IconCacheOrder = new();
    private static readonly Guid IidIImageList = new("46EB5926-582E-4017-9FDF-E8998DAA0950");

    public static void LaunchTarget(string target)
    {
        if (string.IsNullOrWhiteSpace(target))
            return;
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch { }
    }

    public static async Task<string?> PickAppOrFileAsync(nint ownerHwnd)
    {
        try
        {
            var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.Desktop };
            picker.FileTypeFilter.Add(".exe");
            picker.FileTypeFilter.Add(".lnk");
            picker.FileTypeFilter.Add(".url");
            picker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(picker, ownerHwnd);
            var file = await picker.PickSingleFileAsync();
            return file?.Path;
        }
        catch
        {
            return null;
        }
    }

    public static async Task<string?> PickFolderAsync(nint ownerHwnd)
    {
        try
        {
            var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.Desktop };
            picker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(picker, ownerHwnd);
            var folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }
        catch
        {
            return null;
        }
    }

    public static async Task<string?> PickImageAsync(nint ownerHwnd)
    {
        try
        {
            var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.PicturesLibrary };
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".webp");
            picker.FileTypeFilter.Add(".bmp");
            InitializeWithWindow.Initialize(picker, ownerHwnd);
            var file = await picker.PickSingleFileAsync();
            return file?.Path;
        }
        catch
        {
            return null;
        }
    }

    public static BitmapImage? TryLoadExtractedIcon(string target)
    {
        if (string.IsNullOrWhiteSpace(target) || target.StartsWith("http", StringComparison.OrdinalIgnoreCase) || target.EndsWith(':'))
            return null;

        try
        {
            if (!IconPngCache.TryGetValue(target, out byte[]? pngBytes))
            {
                pngBytes = ExtractIconPng(target);
                if (pngBytes.Length > 0 && IconPngCache.TryAdd(target, pngBytes))
                {
                    IconCacheOrder.Enqueue(target);
                    while (IconPngCache.Count > MaxCachedIcons && IconCacheOrder.TryDequeue(out string? evicted))
                        IconPngCache.TryRemove(evicted, out _);
                }
            }

            if (pngBytes is null || pngBytes.Length == 0)
                return null;

            var img = new BitmapImage();
            using var stream = new MemoryStream(pngBytes);
            img.SetSource(stream.AsRandomAccessStream());
            return img;
        }
        catch
        {
            return null;
        }
    }

    private static byte[] ExtractIconPng(string path)
    {
        string resolved = ResolveTargetPath(path);
        if (!File.Exists(resolved) && !Directory.Exists(resolved))
            return [];

        // 1) Try crisp 48x48 SHIL_EXTRALARGE Explorer icon
        nint hIcon = TryGetShellLargeIcon(resolved);
        if (hIcon != 0)
        {
            try
            {
                using Icon ico = Icon.FromHandle(hIcon);
                using Bitmap bmp = ico.ToBitmap();
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
            finally
            {
                NativeMethods.DestroyIcon(hIcon);
            }
        }

        // 2) Fallback: ExtractAssociatedIcon for regular files
        if (File.Exists(resolved))
        {
            using Icon? ico = Icon.ExtractAssociatedIcon(resolved);
            if (ico is not null)
            {
                using Bitmap bmp = ico.ToBitmap();
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }
        return [];
    }

    private static nint TryGetShellLargeIcon(string path)
    {
        try
        {
            var shfi = new NativeMethods.ShFileInfo();
            uint flags = 0x000004000 /* SHGFI_SYSICONINDEX */;
            if (NativeMethods.SHGetFileInfo(path, 0, ref shfi, (uint)Marshal.SizeOf<NativeMethods.ShFileInfo>(), flags) != 0)
            {
                Guid iid = IidIImageList;
                if (NativeMethods.SHGetImageList(2 /* SHIL_EXTRALARGE 48x48 */, ref iid, out object imlObj) == 0 &&
                    imlObj is NativeMethods.IImageList iml)
                {
                    try
                    {
                        if (iml.GetIcon(shfi.iIcon, 0x00000001 /* ILD_TRANSPARENT */, out nint hIcon) == 0 && hIcon != 0)
                            return hIcon;
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(iml);
                    }
                }
            }

            var shfi2 = new NativeMethods.ShFileInfo();
            NativeMethods.SHGetFileInfo(path, 0, ref shfi2, (uint)Marshal.SizeOf<NativeMethods.ShFileInfo>(), 0x000000100 /* SHGFI_ICON */ | 0x000000000 /* SHGFI_LARGEICON */);
            return shfi2.hIcon;
        }
        catch
        {
            return 0;
        }
    }

    public static string InferDisplayName(string path)
    {
        if (Directory.Exists(path))
            return Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) is { Length: > 0 } dir ? dir : path;

        return Path.GetFileNameWithoutExtension(path);
    }

    private static string ResolveTargetPath(string target)
    {
        if (File.Exists(target) || Directory.Exists(target))
            return target;

        if (!target.Contains('\\') && !target.Contains('/'))
        {
            string sys = Path.Combine(Environment.SystemDirectory, target);
            if (File.Exists(sys)) return sys;
            string win = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), target);
            if (File.Exists(win)) return win;
            string localApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", target);
            if (File.Exists(localApps)) return localApps;
        }

        return target;
    }
}
