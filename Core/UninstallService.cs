using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace WinUI.Core;

/// <summary>
/// Cleanly uninstalls Nasseq from inside the running application (both Installed and Portable modes),
/// removing registry keys, shortcuts, optional AppData user settings, and binary files safely after exit.
/// </summary>
internal static class UninstallService
{
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Nasseq";

    public static void PrepareAndSpawnCleanup(bool removeUserData)
    {
        if (PackageEnvironment.IsPackaged)
        {
            try { DesktopContextMenuService.Unregister(); } catch { }
            return;
        }

        try { StartupService.SetEnabled(false); } catch { }
        try { DesktopContextMenuService.Unregister(); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false); } catch { }

        try
        {
            string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Nasseq.lnk");
            if (File.Exists(desktopLnk)) File.Delete(desktopLnk);
            string startLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Nasseq.lnk");
            if (File.Exists(startLnk)) File.Delete(startLnk);
        }
        catch { }

        string installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string programsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs");
        string folderName = Path.GetFileName(installDir);

        bool safeToDeleteEntireDir =
            File.Exists(Path.Combine(installDir, "Uninstall.exe")) ||
            installDir.StartsWith(programsDir, StringComparison.OrdinalIgnoreCase) ||
            folderName.Equals("Nasseq", StringComparison.OrdinalIgnoreCase) ||
            folderName.Equals("WinUI", StringComparison.OrdinalIgnoreCase) ||
            folderName.Equals("portable", StringComparison.OrdinalIgnoreCase);

        string localNasseq = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Nasseq");
        string localAuraGlass = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AuraGlass");

        string scriptPath = Path.Combine(Path.GetTempPath(), $"nasseq_uninstall_{Guid.NewGuid():N}.ps1");
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
        sb.AppendLine($"for ($i = 0; $i -lt 50; $i++) {{");
        sb.AppendLine($"    if (-not (Get-Process -Id {Environment.ProcessId} -ErrorAction SilentlyContinue)) {{ break }}");
        sb.AppendLine("    Start-Sleep -Milliseconds 120");
        sb.AppendLine("}");
        sb.AppendLine("Start-Sleep -Milliseconds 350");

        if (safeToDeleteEntireDir)
        {
            sb.AppendLine($"$dir = \"{EscapePs(installDir)}\"");
            sb.AppendLine("if (Test-Path -LiteralPath $dir) {");
            sb.AppendLine("    Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue");
            sb.AppendLine("}");
        }
        else
        {
            sb.AppendLine($"$exe = \"{EscapePs(Path.Combine(installDir, "Nasseq.exe"))}\"");
            sb.AppendLine("if (Test-Path -LiteralPath $exe) {");
            sb.AppendLine("    Remove-Item -LiteralPath $exe -Force -ErrorAction SilentlyContinue");
            sb.AppendLine("}");
        }

        if (removeUserData)
        {
            sb.AppendLine($"foreach ($d in @(\"{EscapePs(localNasseq)}\", \"{EscapePs(localAuraGlass)}\")) {{");
            sb.AppendLine("    if (Test-Path -LiteralPath $d) {");
            sb.AppendLine("        Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue");
            sb.AppendLine("    }");
            sb.AppendLine("}");
        }

        sb.AppendLine("Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue");

        try
        {
            File.WriteAllText(scriptPath, sb.ToString());
            Process.Start(new ProcessStartInfo("powershell.exe")
            {
                Arguments = $"-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetTempPath()
            });
        }
        catch { }
    }

    private static string EscapePs(string path) => path.Replace("\"", "`\"");
}
