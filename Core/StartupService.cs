using System;
using Microsoft.Win32;

namespace WinUI.Core;

/// <summary>
/// Manages Windows user startup registration (HKCU Run) without requiring admin privileges.
/// </summary>
internal static class StartupService
{
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValueName = "Nasseq";
    private const string LegacyValueName = "AuraGlass";

    public static bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return (key?.GetValue(AppValueName) is string s && !string.IsNullOrWhiteSpace(s))
                || (key?.GetValue(LegacyValueName) is string leg && !string.IsNullOrWhiteSpace(leg));
        }
        catch
        {
            return false;
        }
    }

    public static bool SetEnabled(bool enable)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key is null)
                return false;

            if (enable)
            {
                string? exe = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exe))
                    return false;
                key.SetValue(AppValueName, $"\"{exe}\" --tray");
                key.DeleteValue(LegacyValueName, throwOnMissingValue: false);
            }
            else
            {
                key.DeleteValue(AppValueName, throwOnMissingValue: false);
                key.DeleteValue(LegacyValueName, throwOnMissingValue: false);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }
}
