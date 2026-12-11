using System;
using System.IO;
using Microsoft.Win32;

namespace WinUI.Core;

/// <summary>
/// Registers per-user (HKCU, no Admin required) Windows Desktop Background shell verbs
/// so right-clicking the Desktop ("Show more options" / Shift+Right-Click on Win11)
/// exposes "Edit Desktop Grid (Nasseq)" and "New Smart Folder (Nasseq)".
/// </summary>
internal static class DesktopContextMenuService
{
    private const string ShellBase = @"Software\Classes\DesktopBackground\Shell";
    private const string EditGridKey = "NasseqEditDesktopGrid";
    private const string NewFolderKey = "NasseqNewSmartFolder";

    public static void SyncRegistration()
    {
        if (AppSettings.Current.DesktopContextMenuEnabled)
            Register();
        else
            Unregister();
    }

    public static void Register()
    {
        try
        {
            string? exe = PackageEnvironment.IsPackaged
                ? PackageEnvironment.GetExecutionAliasPath()
                : Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
                return;
            if (!PackageEnvironment.IsPackaged && !File.Exists(exe))
                return;

            string ico = Path.Combine(AppContext.BaseDirectory, "Assets", "Branding", "nasseq.ico");
            string iconPath = File.Exists(ico) ? $"\"{ico}\",0" : $"\"{exe}\",0";
            bool ar = Loc.Shared.IsArabic;

            WriteVerb(
                EditGridKey,
                ar ? "تعديل شبكة سطح المكتب (نسّق)" : "Edit Desktop Grid (Nasseq)",
                iconPath,
                $"\"{exe}\" --customize");

            WriteVerb(
                NewFolderKey,
                ar ? "مجلد ذكي جديد (نسّق)" : "New Smart Folder (Nasseq)",
                iconPath,
                $"\"{exe}\" --new-folder");
        }
        catch { }
    }

    public static void Unregister()
    {
        try
        {
            using RegistryKey? baseKey = Registry.CurrentUser.OpenSubKey(ShellBase, writable: true);
            baseKey?.DeleteSubKeyTree(EditGridKey, throwOnMissingSubKey: false);
            baseKey?.DeleteSubKeyTree(NewFolderKey, throwOnMissingSubKey: false);
        }
        catch { }
    }

    private static void WriteVerb(string subKeyName, string label, string icon, string command)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey($@"{ShellBase}\{subKeyName}", writable: true);
        key.SetValue(null, label, RegistryValueKind.String);
        key.SetValue("MUIVerb", label, RegistryValueKind.String);
        key.SetValue("Icon", icon, RegistryValueKind.String);
        key.SetValue("Position", "Bottom", RegistryValueKind.String);

        using RegistryKey cmdKey = key.CreateSubKey("command", writable: true);
        cmdKey.SetValue(null, command, RegistryValueKind.String);
    }
}
