using System;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace WinUI.Core;

/// <summary>
/// Manages Windows startup registration cleanly across both MSIX (StartupTask)
/// and unpackaged EXE/Portable (HKCU Run) without requiring admin privileges.
/// </summary>
internal static class StartupService
{
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValueName = "Nasseq";
    private const string LegacyValueName = "AuraGlass";
    private const string PackagedTaskId = "NasseqStartupTask";

    private static bool _cachedPackagedEnabled;

    public static async Task RefreshPackagedStateAsync()
    {
        if (!PackageEnvironment.IsPackaged)
            return;

        try
        {
            var task = await global::Windows.ApplicationModel.StartupTask.GetAsync(PackagedTaskId);
            _cachedPackagedEnabled = task.State is
                global::Windows.ApplicationModel.StartupTaskState.Enabled or
                global::Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
        }
        catch
        {
            _cachedPackagedEnabled = false;
        }
    }

    public static bool IsEnabled()
    {
        if (PackageEnvironment.IsPackaged)
            return _cachedPackagedEnabled;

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

    public static async Task<bool> SetEnabledAsync(bool enable)
    {
        if (!PackageEnvironment.IsPackaged)
            return SetEnabledUnpackaged(enable);

        try
        {
            var task = await global::Windows.ApplicationModel.StartupTask.GetAsync(PackagedTaskId);
            if (enable)
            {
                var state = await task.RequestEnableAsync();
                _cachedPackagedEnabled = state is
                    global::Windows.ApplicationModel.StartupTaskState.Enabled or
                    global::Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
            }
            else
            {
                task.Disable();
                _cachedPackagedEnabled = false;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool SetEnabled(bool enable)
    {
        if (PackageEnvironment.IsPackaged)
            return Task.Run(() => SetEnabledAsync(enable)).GetAwaiter().GetResult();
        return SetEnabledUnpackaged(enable);
    }

    private static bool SetEnabledUnpackaged(bool enable)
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
