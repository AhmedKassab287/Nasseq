using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WinUI.Core;

internal sealed record UpdateCheckResult(
    bool Success,
    bool HasUpdate,
    string CurrentVersion,
    string LatestVersion,
    string ReleaseNotes,
    string ActionUrl,
    string? DirectDownloadUrl,
    string? ErrorMessage = null);

/// <summary>
/// Checks GitHub Releases API or Microsoft Store product endpoint for newer versions of Nasseq,
/// stages updates cleanly in-place without erasing user settings, and swaps files on restart.
/// </summary>
internal static class UpdateService
{
    public const string OfficialGitHubRepo = "AhmedKassab287/Nasseq";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromMinutes(3)
    };

    private static string? _stagedCommandFile;
    private static string? _stagedSetupExe;
    private static string? _stagedVersion;

    public static bool HasStagedUpdate =>
        (!string.IsNullOrEmpty(_stagedCommandFile) && File.Exists(_stagedCommandFile)) ||
        (!string.IsNullOrEmpty(_stagedSetupExe) && File.Exists(_stagedSetupExe));

    static UpdateService()
    {
        Http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Nasseq-Desktop-Updater/1.0");
        Http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");
    }

    public static string GetCurrentVersionString() => PackageEnvironment.GetCurrentVersionString();

    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        string current = GetCurrentVersionString();
        if (PackageEnvironment.IsPackaged)
            return await CheckPackagedStoreAsync(current);

        string source = AppSettings.Current.UpdateSource;

        if (string.Equals(source, "MicrosoftStore", StringComparison.OrdinalIgnoreCase))
            return await CheckMicrosoftStoreAsync(current);

        return await CheckGitHubAsync(current, cancellationToken);
    }

    private static async Task<UpdateCheckResult> CheckPackagedStoreAsync(string current)
    {
        const string storeUpdatesUrl = "ms-windows-store://downloadsandupdates";
        try
        {
            var ctx = global::Windows.Services.Store.StoreContext.GetDefault();
            var updates = await ctx.GetAppAndOptionalStorePackageUpdatesAsync();
            if (updates is { Count: > 0 })
            {
                return new UpdateCheckResult(
                    true, true, current, "Store Update",
                    Loc.Shared.UpdateChannelManagedStore,
                    storeUpdatesUrl, null);
            }
            return new UpdateCheckResult(
                true, false, current, current, string.Empty,
                storeUpdatesUrl, null, Loc.Shared.UpdateManagedByStoreStatus);
        }
        catch
        {
            return new UpdateCheckResult(
                true, false, current, current, string.Empty,
                storeUpdatesUrl, null, Loc.Shared.UpdateManagedByStoreStatus);
        }
    }

    private static async Task<UpdateCheckResult> CheckGitHubAsync(string current, CancellationToken cancellationToken)
    {
        string repo = OfficialGitHubRepo;

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            string url = $"https://api.github.com/repos/{repo}/releases/latest";
            using HttpResponseMessage resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (resp.IsSuccessStatusCode)
            {
                await using var jsonStream = await resp.Content.ReadAsStreamAsync(cts.Token);
                using JsonDocument doc = await JsonDocument.ParseAsync(jsonStream, cancellationToken: cts.Token);
                JsonElement root = doc.RootElement;

                string tag = root.TryGetProperty("tag_name", out var tEl) ? (tEl.GetString() ?? current) : current;
                string cleanLatest = tag.TrimStart('v', 'V').Trim();
                string notes = root.TryGetProperty("body", out var bEl) ? (bEl.GetString() ?? string.Empty) : string.Empty;
                string htmlUrl = root.TryGetProperty("html_url", out var uEl)
                    ? (uEl.GetString() ?? $"https://github.com/{repo}/releases")
                    : $"https://github.com/{repo}/releases";

                string? zipUrl = null;
                string? exeUrl = null;
                if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement asset in assets.EnumerateArray())
                    {
                        string? name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
                        string? dl = asset.TryGetProperty("browser_download_url", out var dEl) ? dEl.GetString() : null;
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(dl))
                            continue;

                        if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && zipUrl is null)
                            zipUrl = dl;
                        else if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && exeUrl is null)
                            exeUrl = dl;
                    }
                }

                // Prefer .zip portable archive for faster in-place swap; fall back to .exe setup/binary.
                string? assetUrl = zipUrl ?? exeUrl;
                bool newer = IsRemoteNewer(current, cleanLatest);
                return new UpdateCheckResult(true, newer, current, cleanLatest, notes, htmlUrl, assetUrl);
            }
        }
        catch { }

        // Rate-limit-free fallback via public GitHub redirect (/releases/latest -> /releases/tag/vX.Y.Z)
        try
        {
            string latestWebUrl = $"https://github.com/{repo}/releases/latest";
            using HttpResponseMessage webResp = await Http.GetAsync(latestWebUrl, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            string finalUrl = webResp.RequestMessage?.RequestUri?.ToString() ?? string.Empty;
            int tagIdx = finalUrl.LastIndexOf("/tag/", StringComparison.OrdinalIgnoreCase);
            if (tagIdx > 0)
            {
                string rawTag = finalUrl[(tagIdx + 5)..].Trim('/');
                string cleanLatest = rawTag.TrimStart('v', 'V').Trim();
                bool newer = IsRemoteNewer(current, cleanLatest);
                string dlUrl = $"https://github.com/{repo}/releases/download/{rawTag}/Nasseq-Portable-win-x64.zip";
                return new UpdateCheckResult(true, newer, current, cleanLatest, string.Empty, finalUrl, dlUrl);
            }
        }
        catch { }

        return new UpdateCheckResult(
            false, false, current, current, string.Empty,
            $"https://github.com/{repo}/releases", null, Loc.Shared.UpdateError);
    }

    private static async Task<UpdateCheckResult> CheckMicrosoftStoreAsync(string current)
    {
        string storeId = AppSettings.Current.MicrosoftStoreId.Trim();
        string storeUrl = string.IsNullOrWhiteSpace(storeId)
            ? "ms-windows-store://home"
            : $"ms-windows-store://pdp/?productid={storeId}";

        if (string.IsNullOrWhiteSpace(storeId))
        {
            return new UpdateCheckResult(
                false, false, current, current, string.Empty,
                storeUrl, null, Loc.Shared.UpdateError);
        }

        try
        {
            string lookupUrl = $"https://displaycatalog.mp.microsoft.com/v7.0/products?bigIds={Uri.EscapeDataString(storeId)}&market=US&languages=en-us";
            using HttpResponseMessage resp = await Http.GetAsync(lookupUrl);
            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(false, false, current, current, string.Empty, storeUrl, null, Loc.Shared.UpdateError);
            }

            return new UpdateCheckResult(true, false, current, current, string.Empty, storeUrl, null);
        }
        catch
        {
            return new UpdateCheckResult(false, false, current, current, string.Empty, storeUrl, null, Loc.Shared.UpdateError);
        }
    }

    /// <summary>
    /// Downloads and stages the update cleanly inside %LOCALAPPDATA%\Nasseq\updates without
    /// touching user settings, returning true when staged and ready for restart.
    /// </summary>
    public static async Task<(bool ReadyToRestart, bool OpenedExternalUrl)> DownloadAndStageAsync(
        UpdateCheckResult result,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _stagedCommandFile = null;
            _stagedSetupExe = null;
            _stagedVersion = result.LatestVersion;

            if (PackageEnvironment.IsPackaged)
            {
                string storeUri = string.IsNullOrWhiteSpace(result.ActionUrl)
                    ? "ms-windows-store://downloadsandupdates"
                    : result.ActionUrl;
                Process.Start(new ProcessStartInfo(storeUri) { UseShellExecute = true });
                return (false, true);
            }

            if (string.IsNullOrWhiteSpace(result.DirectDownloadUrl))
            {
                Process.Start(new ProcessStartInfo(result.ActionUrl) { UseShellExecute = true });
                return (false, true);
            }

            string updatesRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Nasseq", "updates", SanitizePathSegment(result.LatestVersion));
            if (Directory.Exists(updatesRoot))
                Directory.Delete(updatesRoot, recursive: true);
            Directory.CreateDirectory(updatesRoot);

            string installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string currentExe = Environment.ProcessPath ?? Path.Combine(installDir, "Nasseq.exe");

            if (result.DirectDownloadUrl.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                string zipPath = Path.Combine(updatesRoot, "update.zip");
                using (HttpResponseMessage resp = await Http.GetAsync(result.DirectDownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
                {
                    if (!resp.IsSuccessStatusCode)
                        return (false, false);
                    await using FileStream fs = File.Create(zipPath);
                    await resp.Content.CopyToAsync(fs, cancellationToken);
                }

                string stagedDir = Path.Combine(updatesRoot, "staged");
                ZipFile.ExtractToDirectory(zipPath, stagedDir, overwriteFiles: true);
                File.Delete(zipPath);

                // Handle single top-level nested folder inside zip if packaged cleanly.
                string copySource = stagedDir;
                if (!File.Exists(Path.Combine(copySource, "Nasseq.exe")))
                {
                    string[] subDirs = Directory.GetDirectories(stagedDir);
                    if (subDirs.Length == 1 && File.Exists(Path.Combine(subDirs[0], "Nasseq.exe")))
                        copySource = subDirs[0];
                }

                string scriptPath = Path.Combine(updatesRoot, "apply_update.ps1");
                string ps = $$"""
$ErrorActionPreference = 'SilentlyContinue'
$pidToWait = {{Environment.ProcessId}}
for ($i = 0; $i -lt 50; $i++) {
    if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
    Start-Sleep -Milliseconds 120
}
Stop-Process -Id $pidToWait -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 200
$src = "{{copySource.Replace("\"", "\"\"")}}"
$dst = "{{installDir.Replace("\"", "\"\"")}}"
Get-ChildItem -Path $src -Force | ForEach-Object {
    Copy-Item -Path $_.FullName -Destination $dst -Recurse -Force
}
Start-Process -FilePath "{{currentExe.Replace("\"", "\"\"")}}"
Remove-Item -Path "{{updatesRoot.Replace("\"", "\"\"")}}" -Recurse -Force -ErrorAction SilentlyContinue
""";
                File.WriteAllText(scriptPath, ps);
                _stagedCommandFile = scriptPath;
                return (true, false);
            }

            if (result.DirectDownloadUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                string fileName = Path.GetFileName(new Uri(result.DirectDownloadUrl).LocalPath);
                if (string.IsNullOrWhiteSpace(fileName)) fileName = "NasseqUpdate.exe";
                string exeTarget = Path.Combine(updatesRoot, fileName);

                using (HttpResponseMessage resp = await Http.GetAsync(result.DirectDownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
                {
                    if (!resp.IsSuccessStatusCode)
                        return (false, false);
                    await using FileStream fs = File.Create(exeTarget);
                    await resp.Content.CopyToAsync(fs, cancellationToken);
                }

                if (fileName.Contains("Setup", StringComparison.OrdinalIgnoreCase))
                {
                    _stagedSetupExe = exeTarget;
                    return (true, false);
                }

                // Single-file Nasseq.exe replacement on restart
                string scriptPath = Path.Combine(updatesRoot, "apply_update.ps1");
                string ps = $$"""
$ErrorActionPreference = 'SilentlyContinue'
$pidToWait = {{Environment.ProcessId}}
for ($i = 0; $i -lt 50; $i++) {
    if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
    Start-Sleep -Milliseconds 120
}
Stop-Process -Id $pidToWait -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 200
Copy-Item -Path "{{exeTarget.Replace("\"", "\"\"")}}" -Destination "{{currentExe.Replace("\"", "\"\"")}}" -Force
Start-Process -FilePath "{{currentExe.Replace("\"", "\"\"")}}"
Remove-Item -Path "{{updatesRoot.Replace("\"", "\"\"")}}" -Recurse -Force -ErrorAction SilentlyContinue
""";
                File.WriteAllText(scriptPath, ps);
                _stagedCommandFile = scriptPath;
                return (true, false);
            }

            Process.Start(new ProcessStartInfo(result.ActionUrl) { UseShellExecute = true });
            return (false, true);
        }
        catch
        {
            return (false, false);
        }
    }

    public static bool ApplyStagedAndRestart()
    {
        if (PackageEnvironment.IsPackaged)
            return false;

        try
        {
            if (!string.IsNullOrEmpty(_stagedCommandFile) && File.Exists(_stagedCommandFile))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{_stagedCommandFile}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                return true;
            }

            if (!string.IsNullOrEmpty(_stagedSetupExe) && File.Exists(_stagedSetupExe))
            {
                string installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                Process.Start(new ProcessStartInfo
                {
                    FileName = _stagedSetupExe,
                    Arguments = $"/UPDATE /SILENT /PID={Environment.ProcessId} /DIR=\"{installDir}\"",
                    UseShellExecute = true
                });
                return true;
            }
        }
        catch { }
        return false;
    }

    private static string SanitizePathSegment(string input)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            input = input.Replace(c, '_');
        return string.IsNullOrWhiteSpace(input) ? "latest" : input.Trim();
    }

    private static bool IsRemoteNewer(string current, string remote)
    {
        if (Version.TryParse(NormalizeVer(current), out var curV) &&
            Version.TryParse(NormalizeVer(remote), out var remV))
        {
            return remV > curV;
        }
        return !string.Equals(current, remote, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeVer(string v)
    {
        int dash = v.IndexOf('-');
        if (dash > 0)
            v = v[..dash];
        return v.Trim();
    }
}
