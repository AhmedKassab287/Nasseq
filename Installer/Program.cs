using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NasseqSetup;

internal static class Program
{
    internal const string AppName = "Nasseq";
    internal const string AppDisplayName = "Nasseq — Liquid Workspace";
    internal const string AppVersion = "1.0.4";
    internal const string AuthorName = "Ahmed Kassab (AKASS)";
    internal const string AuthorNameAr = "أحمد قصاب (AKASS)";
    internal const string BlogUrl = "https://akass.dev";
    internal const string CopyrightText = "Copyright © 2026 Ahmed Kassab (akass.dev). All rights reserved.";

    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Nasseq";

    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        bool silent = HasArg(args, "/SILENT");
        bool isUpdate = HasArg(args, "/UPDATE");
        bool isUninstall = HasArg(args, "/UNINSTALL");
        int waitPid = ParseIntArg(args, "/PID=");
        string? dirArg = ParseStringArg(args, "/DIR=");

        if (isUninstall)
            return RunUninstall(dirArg);

        if (silent)
        {
            string targetDir = string.IsNullOrWhiteSpace(dirArg) ? GetDefaultInstallDir() : dirArg.Trim('"');
            return isUpdate
                ? RunSilentUpdate(targetDir, waitPid)
                : RunSilentInstall(targetDir, waitPid);
        }

        using var form = new SetupForm(dirArg);
        Application.Run(form);
        return 0;
    }

    internal static string GetDefaultInstallDir() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);

    internal static void StopRunningNasseq(int waitPid = 0)
    {
        if (waitPid > 0)
        {
            try
            {
                using var p = Process.GetProcessById(waitPid);
                p.WaitForExit(3000);
            }
            catch { }
        }

        foreach (string name in new[] { "Nasseq", "WinUI" })
        {
            foreach (Process p in Process.GetProcessesByName(name))
            {
                try
                {
                    if (!p.HasExited)
                    {
                        p.Kill(entireProcessTree: true);
                        p.WaitForExit(2500);
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }
        }
    }

    internal static void ExtractPayloadAndRegister(string installDir, bool createDesktopShortcut, bool enableStartup, bool preserveExistingStartup = false)
    {
        Directory.CreateDirectory(installDir);

        using Stream payloadStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("NasseqPayload.zip")
            ?? throw new InvalidOperationException("Embedded NasseqPayload.zip not found.");
        using var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue;

            string destPath = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
            if (!destPath.StartsWith(Path.GetFullPath(installDir), StringComparison.OrdinalIgnoreCase))
                continue;

            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            entry.ExtractToFile(destPath, overwrite: true);
        }

        string exePath = Path.Combine(installDir, "Nasseq.exe");
        string uninstallExe = Path.Combine(installDir, "Uninstall.exe");
        string? selfPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(selfPath) && File.Exists(selfPath) &&
            !string.Equals(Path.GetFullPath(selfPath), Path.GetFullPath(uninstallExe), StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(selfPath, uninstallExe, overwrite: true);
        }

        // Start Menu shortcut (always created/refreshed)
        string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs));
        Directory.CreateDirectory(startMenuDir);
        CreateShortcut(Path.Combine(startMenuDir, $"{AppName}.lnk"), exePath, installDir, AppDisplayName);

        // Optional Desktop shortcut
        if (createDesktopShortcut)
        {
            string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"{AppName}.lnk");
            CreateShortcut(desktopLnk, exePath, installDir, AppDisplayName);
        }

        // Windows Startup registration (HKCU Run)
        using (RegistryKey? run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
        {
            if (run is not null)
            {
                if (preserveExistingStartup)
                {
                    if (run.GetValue(AppName) is string cur && !string.IsNullOrWhiteSpace(cur))
                        run.SetValue(AppName, $"\"{exePath}\" --tray");
                }
                else if (enableStartup)
                {
                    run.SetValue(AppName, $"\"{exePath}\" --tray");
                }
                else
                {
                    run.DeleteValue(AppName, throwOnMissingValue: false);
                }
            }
        }

        // Windows Installed Apps metadata & AKASS Publisher/Blog info
        using RegistryKey uninst = Registry.CurrentUser.CreateSubKey(UninstallKey);
        uninst.SetValue("DisplayName", AppDisplayName);
        uninst.SetValue("DisplayVersion", AppVersion);
        uninst.SetValue("Publisher", AuthorName);
        uninst.SetValue("URLInfoAbout", BlogUrl);
        uninst.SetValue("HelpLink", BlogUrl);
        uninst.SetValue("DisplayIcon", exePath);
        uninst.SetValue("InstallLocation", installDir);
        uninst.SetValue("UninstallString", $"\"{uninstallExe}\" /UNINSTALL /DIR=\"{installDir}\"");
        uninst.SetValue("NoModify", 1, RegistryValueKind.DWord);
        uninst.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static int RunSilentInstall(string installDir, int waitPid)
    {
        try
        {
            StopRunningNasseq(waitPid);
            ExtractPayloadAndRegister(
                installDir,
                createDesktopShortcut: false,
                enableStartup: false,
                preserveExistingStartup: true);
            return File.Exists(Path.Combine(installDir, "Nasseq.exe")) ? 0 : 1;
        }
        catch
        {
            return 1;
        }
    }

    private static int RunSilentUpdate(string installDir, int waitPid)
    {
        try
        {
            StopRunningNasseq(waitPid);
            ExtractPayloadAndRegister(installDir, createDesktopShortcut: false, enableStartup: false, preserveExistingStartup: true);
            string exePath = Path.Combine(installDir, "Nasseq.exe");
            if (!File.Exists(exePath))
                return 1;

            Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true, WorkingDirectory = installDir });
            return 0;
        }
        catch
        {
            return 1;
        }
    }

    private static int RunUninstall(string? dirArg)
    {
        bool ar = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar", StringComparison.OrdinalIgnoreCase);
        string title = ar ? "إزالة تثبيت نسّق" : "Uninstall Nasseq";
        string msg = ar
            ? "هل تريد إزالة برنامج نسّق من الجهاز؟\n\nسيتم الاحتفاظ بملف إعداداتك الشخصية في AppData\\Local\\Nasseq."
            : "Uninstall Nasseq from your computer?\n\nYour personal settings in AppData\\Local\\Nasseq will be kept safe.";
        if (MessageBox.Show(msg, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return 0;

        string installDir = !string.IsNullOrWhiteSpace(dirArg)
            ? dirArg.Trim('"')
            : (Path.GetDirectoryName(Environment.ProcessPath) ?? GetDefaultInstallDir());

        StopRunningNasseq();

        try { Registry.CurrentUser.OpenSubKey(RunKey, writable: true)?.DeleteValue(AppName, throwOnMissingValue: false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false); } catch { }
        try
        {
            using RegistryKey? shell = Registry.CurrentUser.OpenSubKey(@"Software\Classes\DesktopBackground\Shell", writable: true);
            shell?.DeleteSubKeyTree("NasseqEditDesktopGrid", throwOnMissingSubKey: false);
            shell?.DeleteSubKeyTree("NasseqNewSmartFolder", throwOnMissingSubKey: false);
        }
        catch { }
        try
        {
            string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"{AppName}.lnk");
            if (File.Exists(desktopLnk)) File.Delete(desktopLnk);
            string startLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), $"{AppName}.lnk");
            if (File.Exists(startLnk)) File.Delete(startLnk);
        }
        catch { }

        // Delete application binaries while keeping %LOCALAPPDATA%\Nasseq\settings.json intact
        if (Directory.Exists(installDir))
        {
            try
            {
                string cmd = $"ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{installDir}\"";
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c {cmd}") { CreateNoWindow = true, UseShellExecute = false });
            }
            catch { }
        }

        MessageBox.Show(
            ar ? "تمت إزالة نسّق بنجاح مع الحفاظ على إعداداتك." : "Nasseq has been uninstalled (your settings were preserved).",
            title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return 0;
    }

    private static void CreateShortcut(string shortcutPath, string targetExe, string workingDir, string description)
    {
        var link = (IShellLinkW)new ShellLink();
        link.SetPath(targetExe);
        link.SetWorkingDirectory(workingDir);
        link.SetDescription(description);
        link.SetIconLocation(targetExe, 0);
        ((IPersistFile)link).Save(shortcutPath, true);
    }

    private static bool HasArg(string[] args, string flag) =>
        Array.Exists(args, a => a.Equals(flag, StringComparison.OrdinalIgnoreCase));

    private static string? ParseStringArg(string[] args, string prefix)
    {
        foreach (string a in args)
        {
            if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return a[prefix.Length..];
        }
        return null;
    }

    private static int ParseIntArg(string[] args, string prefix) =>
        int.TryParse(ParseStringArg(args, prefix), out int n) ? n : 0;

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, IntPtr pfd, int fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }
}

internal sealed class SetupForm : Form
{
    private bool _isAr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar", StringComparison.OrdinalIgnoreCase);
    private readonly Label _titleLbl;
    private readonly Label _subLbl;
    private readonly Label _authorLbl;
    private readonly LinkLabel _blogLink;
    private readonly Label _copyrightLbl;
    private readonly Label _pathLbl;
    private readonly TextBox _pathBox;
    private readonly Button _browseBtn;
    private readonly CheckBox _chkDesktop;
    private readonly CheckBox _chkStartup;
    private readonly Label _noteLbl;
    private readonly ProgressBar _progress;
    private readonly Label _statusLbl;
    private readonly Button _langBtn;
    private readonly Button _installBtn;
    private readonly Button _cancelBtn;

    private bool _installed;
    private string _installedExe = string.Empty;

    public SetupForm(string? initialDir)
    {
        Text = $"{Program.AppDisplayName} Setup";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(640, 520);
        MinimumSize = new Size(640, 520);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(18, 19, 26);
        ForeColor = Color.FromArgb(242, 244, 248);
        Font = new Font("Segoe UI", 9.5f);
        Padding = new Padding(22, 18, 22, 20);

        using Stream? icoStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("nasseq.ico");
        if (icoStream is not null)
            Icon = new Icon(icoStream);

        _langBtn = new Button
        {
            AutoSize = true,
            MinimumSize = new Size(98, 34),
            Padding = new Padding(12, 4, 12, 4),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(30, 32, 44),
            ForeColor = Color.FromArgb(226, 232, 240),
            Cursor = Cursors.Hand,
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        _langBtn.FlatAppearance.BorderColor = Color.FromArgb(62, 66, 86);
        _langBtn.Click += (_, _) => { _isAr = !_isAr; ApplyTexts(); };

        _titleLbl = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            Font = new Font("Segoe UI Semibold", 15.5f),
            ForeColor = Color.White,
            Margin = new Padding(0, 0, 0, 4)
        };

        _subLbl = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            MaximumSize = new Size(470, 0),
            UseMnemonic = false,
            ForeColor = Color.FromArgb(164, 174, 190)
        };

        var titleStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            AutoSize = true,
            Margin = new Padding(0)
        };
        titleStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        titleStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleStack.Controls.Add(_titleLbl, 0, 0);
        titleStack.Controls.Add(_subLbl, 0, 1);

        var headerRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 14)
        };
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerRow.Controls.Add(titleStack, 0, 0);
        headerRow.Controls.Add(_langBtn, 1, 0);

        _authorLbl = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            ForeColor = Color.FromArgb(242, 244, 248),
            Font = new Font("Segoe UI Semibold", 10f),
            Margin = new Padding(0, 0, 0, 5)
        };
        _blogLink = new LinkLabel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            LinkColor = Color.FromArgb(255, 76, 98),
            ActiveLinkColor = Color.FromArgb(255, 130, 145),
            Margin = new Padding(0, 0, 0, 5)
        };
        _blogLink.LinkClicked += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(Program.BlogUrl) { UseShellExecute = true }); } catch { }
        };
        _copyrightLbl = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            RightToLeft = RightToLeft.No,
            ForeColor = Color.FromArgb(156, 168, 184),
            Font = new Font("Segoe UI", 8.75f)
        };

        var infoInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            AutoSize = true
        };
        infoInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        infoInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        infoInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        infoInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        infoInner.Controls.Add(_authorLbl, 0, 0);
        infoInner.Controls.Add(_blogLink, 0, 1);
        infoInner.Controls.Add(_copyrightLbl, 0, 2);

        var infoPanel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(14, 12, 14, 12),
            BackColor = Color.FromArgb(26, 28, 38),
            Margin = new Padding(0, 0, 0, 14)
        };
        infoPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(255, 59, 78, 95), 1.2f);
            e.Graphics.DrawRectangle(pen, 0, 0, infoPanel.Width - 1, infoPanel.Height - 1);
        };
        infoPanel.Controls.Add(infoInner);

        _pathLbl = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            ForeColor = Color.FromArgb(200, 208, 222),
            Margin = new Padding(0, 0, 0, 6)
        };
        _pathBox = new TextBox
        {
            Dock = DockStyle.Fill,
            RightToLeft = RightToLeft.No,
            BackColor = Color.FromArgb(28, 30, 40),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 9.75f),
            Text = string.IsNullOrWhiteSpace(initialDir) ? Program.GetDefaultInstallDir() : initialDir.Trim('"'),
            Margin = new Padding(0, 3, 8, 3)
        };
        _browseBtn = new Button
        {
            AutoSize = true,
            MinimumSize = new Size(106, 32),
            Padding = new Padding(12, 4, 12, 4),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(34, 36, 48),
            ForeColor = Color.White,
            Cursor = Cursors.Hand,
            Margin = new Padding(0)
        };
        _browseBtn.FlatAppearance.BorderColor = Color.FromArgb(62, 66, 86);
        _browseBtn.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { SelectedPath = _pathBox.Text };
            if (dlg.ShowDialog() == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                _pathBox.Text = dlg.SelectedPath;
        };

        var pathRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 12)
        };
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pathRow.Controls.Add(_pathBox, 0, 0);
        pathRow.Controls.Add(_browseBtn, 1, 0);

        _chkDesktop = new CheckBox
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            Checked = true,
            ForeColor = Color.FromArgb(236, 240, 246),
            Margin = new Padding(0, 4, 0, 6)
        };
        _chkStartup = new CheckBox
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            Checked = true,
            ForeColor = Color.FromArgb(236, 240, 246),
            Margin = new Padding(0, 2, 0, 10)
        };

        _noteLbl = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            MaximumSize = new Size(580, 0),
            UseMnemonic = false,
            ForeColor = Color.FromArgb(148, 163, 184),
            Font = new Font("Segoe UI", 8.75f),
            Margin = new Padding(0, 0, 0, 12)
        };

        _progress = new ProgressBar
        {
            Dock = DockStyle.Top,
            Height = 10,
            Style = ProgressBarStyle.Marquee,
            Visible = false,
            Margin = new Padding(0, 0, 0, 6)
        };
        _statusLbl = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            MaximumSize = new Size(580, 0),
            ForeColor = Color.FromArgb(255, 96, 114),
            Margin = new Padding(0, 0, 0, 8)
        };

        _installBtn = new Button
        {
            Size = new Size(184, 40),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(225, 45, 68),
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 10f),
            Cursor = Cursors.Hand,
            Margin = new Padding(0)
        };
        _installBtn.FlatAppearance.BorderSize = 0;
        _installBtn.Click += OnInstallClicked;

        _cancelBtn = new Button
        {
            Size = new Size(106, 40),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(32, 34, 46),
            ForeColor = Color.FromArgb(203, 213, 225),
            Cursor = Cursors.Hand,
            Margin = new Padding(10, 0, 10, 0)
        };
        _cancelBtn.FlatAppearance.BorderColor = Color.FromArgb(62, 66, 86);
        _cancelBtn.Click += (_, _) => Close();

        var btnBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        btnBar.Controls.Add(_installBtn);
        btnBar.Controls.Add(_cancelBtn);

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 9
        };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        for (int i = 0; i < 8; i++)
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        mainLayout.Controls.Add(headerRow, 0, 0);
        mainLayout.Controls.Add(infoPanel, 0, 1);
        mainLayout.Controls.Add(_pathLbl, 0, 2);
        mainLayout.Controls.Add(pathRow, 0, 3);
        mainLayout.Controls.Add(_chkDesktop, 0, 4);
        mainLayout.Controls.Add(_chkStartup, 0, 5);
        mainLayout.Controls.Add(_noteLbl, 0, 6);
        mainLayout.Controls.Add(_progress, 0, 7);
        mainLayout.Controls.Add(_statusLbl, 0, 8);

        Controls.Add(mainLayout);
        Controls.Add(btnBar);

        ApplyTexts();
    }

    private void ApplyTexts()
    {
        SuspendLayout();
        RightToLeft = _isAr ? RightToLeft.Yes : RightToLeft.No;
        RightToLeftLayout = _isAr;
        _langBtn.Text = _isAr ? "English" : "العربية";

        _titleLbl.Text = _isAr ? $"تثبيت نسّق (Nasseq v{Program.AppVersion})" : $"Install Nasseq (v{Program.AppVersion})";
        _subLbl.Text = _isAr
            ? "واجهة سطح مكتب زجاجية عصرية ومبدّل برامج ووسائط"
            : "Liquid-Glass Windows Workspace, Switcher & Smart Folders";

        _authorLbl.Text = _isAr
            ? $"المطوّر والناشر: {Program.AuthorNameAr}"
            : $"Developer & Publisher: {Program.AuthorName}";
        _blogLink.Text = _isAr
            ? $"المدونة والموقع الرسمي: {Program.BlogUrl}"
            : $"Official Blog & Website: {Program.BlogUrl}";
        _copyrightLbl.RightToLeft = RightToLeft.No;
        _copyrightLbl.TextAlign = _isAr ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
        _copyrightLbl.Text = Program.CopyrightText;

        _pathLbl.Text = _isAr ? "مجلد التثبيت:" : "Destination Folder:";
        _pathBox.RightToLeft = RightToLeft.No;
        _pathBox.Margin = _isAr ? new Padding(8, 3, 0, 3) : new Padding(0, 3, 8, 3);
        _browseBtn.Text = _isAr ? "تغيير..." : "Browse...";
        _chkDesktop.Text = _isAr ? "إنشاء اختصار على سطح المكتب" : "Create a Desktop shortcut";
        _chkStartup.Text = _isAr ? "تشغيل البرنامج تلقائياً مع تشغيل الحاسوب" : "Launch Nasseq automatically at Windows startup";
        _noteLbl.Text = _isAr
            ? "ملاحظة: يتم حفظ جميع إعداداتك وتصاميمك بشكل مستقل ولن تُمسح عند التحديث."
            : "Note: Your saved settings, widgets & keybinds are preserved across all updates.";

        _installBtn.Text = _installed
            ? (_isAr ? "تشغيل نسّق الآن" : "Launch Nasseq")
            : (_isAr ? "تثبيت الآن" : "Install Now");
        _cancelBtn.Text = _installed ? (_isAr ? "إغلاق" : "Close") : (_isAr ? "إلغاء" : "Cancel");
        ResumeLayout(performLayout: true);
    }

    private async void OnInstallClicked(object? sender, EventArgs e)
    {
        if (_installed)
        {
            if (File.Exists(_installedExe))
                Process.Start(new ProcessStartInfo(_installedExe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(_installedExe)! });
            Close();
            return;
        }

        string dir = _pathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(dir))
            dir = Program.GetDefaultInstallDir();

        bool desktop = _chkDesktop.Checked;
        bool startup = _chkStartup.Checked;

        _installBtn.Enabled = false;
        _browseBtn.Enabled = false;
        _pathBox.Enabled = false;
        _chkDesktop.Enabled = false;
        _chkStartup.Enabled = false;
        _progress.Visible = true;
        _statusLbl.Text = _isAr ? "جاري فك الحزمة وتثبيت نسّق..." : "Installing Nasseq...";

        try
        {
            await Task.Run(() =>
            {
                Program.StopRunningNasseq();
                Program.ExtractPayloadAndRegister(dir, desktop, startup);
            });

            _installed = true;
            _installedExe = Path.Combine(dir, "Nasseq.exe");
            _progress.Visible = false;
            _statusLbl.ForeColor = Color.FromArgb(74, 222, 128);
            _statusLbl.Text = _isAr ? "اكتمل التثبيت بنجاح! جميع إعداداتك محفوظة بأمان." : "Installation complete!";
            _installBtn.Enabled = true;
            ApplyTexts();
        }
        catch (Exception ex)
        {
            _progress.Visible = false;
            _installBtn.Enabled = true;
            _browseBtn.Enabled = true;
            _pathBox.Enabled = true;
            _chkDesktop.Enabled = true;
            _chkStartup.Enabled = true;
            _statusLbl.ForeColor = Color.FromArgb(248, 113, 113);
            _statusLbl.Text = ex.Message;
        }
    }
}
