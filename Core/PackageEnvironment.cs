using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace WinUI.Core;

/// <summary>
/// Detects whether Nasseq is running inside an MSIX package container vs unpackaged EXE/Portable mode
/// so Store updates, Windows uninstall, startup task, and shell paths adapt cleanly.
/// </summary>
internal static class PackageEnvironment
{
    private const int AppModelErrorNoPackage = 15700;
    private const int ErrorInsufficientBuffer = 122;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder? packageFullName);

    public static bool IsPackaged { get; } = DetectIsPackaged();

    private static bool DetectIsPackaged()
    {
        try
        {
            int len = 0;
            int res = GetCurrentPackageFullName(ref len, null);
            return res != AppModelErrorNoPackage && (res == ErrorInsufficientBuffer || len > 0);
        }
        catch
        {
            return false;
        }
    }

    public static string GetCurrentVersionString()
    {
        if (IsPackaged)
        {
            try
            {
                var v = global::Windows.ApplicationModel.Package.Current.Id.Version;
                return $"{v.Major}.{v.Minor}.{v.Build}";
            }
            catch { }
        }

        Version? asm = Assembly.GetExecutingAssembly().GetName().Version;
        return asm is null ? "1.0.3" : $"{asm.Major}.{asm.Minor}.{Math.Max(0, asm.Build)}";
    }

    public static string GetExecutionAliasPath() =>
        System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", "nasseq.exe");
}
