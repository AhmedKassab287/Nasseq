using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace WinUI.Core;

internal sealed record MediaSnapshot(
    bool HasSession,
    string Title,
    string Artist,
    bool IsPlaying,
    BitmapImage? Thumbnail,
    string AppName = "");

internal sealed record MediaSessionItem(
    string SessionId,
    string AppName,
    string Title,
    string Artist,
    bool IsPlaying,
    bool IsSelected,
    BitmapImage? Thumbnail);

/// <summary>
/// Live Windows System Media Transport Controls (SMTC) service supporting single-session control
/// and multi-player switching (e.g., switching between YouTube/Chrome/Brave and Spotify).
/// </summary>
internal sealed class MediaSessionService
{
    private static string? _preferredSessionId;

    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private string _lastArtKey = string.Empty;
    private BitmapImage? _cachedArt;
    private bool _initAttempted;

    public static string? PreferredSessionId => _preferredSessionId;

    private async Task<GlobalSystemMediaTransportControlsSessionManager?> EnsureManagerAsync()
    {
        if (_manager is null && !_initAttempted)
        {
            _initAttempted = true;
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        }
        return _manager;
    }

    private GlobalSystemMediaTransportControlsSession? ResolveActiveSession()
    {
        if (_manager is null)
            return null;

        var sessions = _manager.GetSessions();
        if (!string.IsNullOrEmpty(_preferredSessionId))
        {
            for (int i = 0; i < sessions.Count; i++)
            {
                if (string.Equals(sessions[i].SourceAppUserModelId, _preferredSessionId, StringComparison.OrdinalIgnoreCase))
                    return sessions[i];
            }
        }

        var current = _manager.GetCurrentSession();
        if (current is not null &&
            current.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            return current;

        for (int i = 0; i < sessions.Count; i++)
        {
            if (sessions[i].GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                return sessions[i];
        }

        return current ?? (sessions.Count > 0 ? sessions[0] : null);
    }

    public async Task<MediaSnapshot> QueryAsync(DispatcherQueue dispatcher)
    {
        try
        {
            var mgr = await EnsureManagerAsync();
            var session = ResolveActiveSession();
            if (mgr is null || session is null)
                return new MediaSnapshot(false, Loc.Shared.MediaIdleTitle, Loc.Shared.MediaIdleArtist, false, null);

            var props = await session.TryGetMediaPropertiesAsync();
            var info = session.GetPlaybackInfo();

            string appName = FormatSourceAppName(session.SourceAppUserModelId);
            string title = string.IsNullOrWhiteSpace(props?.Title) ? Loc.Shared.MediaIdleTitle : props.Title.Trim();
            string artist = string.IsNullOrWhiteSpace(props?.Artist) ? appName : props.Artist.Trim();
            bool isPlaying = info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            string artKey = $"{session.SourceAppUserModelId}|{title}|{artist}";
            if (artKey != _lastArtKey)
            {
                _lastArtKey = artKey;
                _cachedArt = null;
                if (props?.Thumbnail is { } thumbRef)
                    _cachedArt = await DecodeThumbnailAsync(thumbRef, dispatcher);
            }

            return new MediaSnapshot(true, title, artist, isPlaying, _cachedArt, appName);
        }
        catch
        {
            return new MediaSnapshot(false, Loc.Shared.MediaIdleTitle, Loc.Shared.MediaIdleArtist, false, null);
        }
    }

    public async Task<IReadOnlyList<MediaSessionItem>> GetAllSessionsAsync(DispatcherQueue dispatcher)
    {
        var list = new List<MediaSessionItem>();
        try
        {
            var mgr = await EnsureManagerAsync();
            if (mgr is null)
                return list;

            var sessions = mgr.GetSessions();
            string? activeId = ResolveActiveSession()?.SourceAppUserModelId;
            for (int i = 0; i < sessions.Count; i++)
            {
                var s = sessions[i];
                string aumid = s.SourceAppUserModelId ?? $"session-{i}";
                string appName = FormatSourceAppName(aumid);
                string title = appName;
                string artist = appName;
                bool isPlaying = false;
                BitmapImage? thumb = null;

                try
                {
                    var props = await s.TryGetMediaPropertiesAsync();
                    var info = s.GetPlaybackInfo();
                    if (!string.IsNullOrWhiteSpace(props?.Title))
                        title = props.Title.Trim();
                    if (!string.IsNullOrWhiteSpace(props?.Artist))
                        artist = props.Artist.Trim();
                    isPlaying = info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    if (props?.Thumbnail is { } thumbRef)
                        thumb = await DecodeThumbnailAsync(thumbRef, dispatcher);
                }
                catch { }

                bool selected = string.Equals(aumid, activeId, StringComparison.OrdinalIgnoreCase);
                list.Add(new MediaSessionItem(aumid, appName, title, artist, isPlaying, selected, thumb));
            }
        }
        catch { }
        return list;
    }

    public async Task<string?> SwitchToSessionAsync(string sessionId, bool togglePlayPause = true)
    {
        try
        {
            var mgr = await EnsureManagerAsync();
            if (mgr is null)
                return null;

            _preferredSessionId = sessionId;
            var sessions = mgr.GetSessions();
            GlobalSystemMediaTransportControlsSession? target = null;

            for (int i = 0; i < sessions.Count; i++)
            {
                var s = sessions[i];
                if (string.Equals(s.SourceAppUserModelId, sessionId, StringComparison.OrdinalIgnoreCase))
                {
                    target = s;
                }
                else
                {
                    var pb = s.GetPlaybackInfo();
                    if (pb?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                        await s.TryPauseAsync();
                }
            }

            if (target is not null && togglePlayPause)
            {
                var pb = target.GetPlaybackInfo();
                if (pb?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    await target.TryPlayAsync();
            }

            return target is not null ? FormatSourceAppName(target.SourceAppUserModelId) : null;
        }
        catch
        {
            return null;
        }
    }

    public async Task TogglePlayPauseAsync()
    {
        try
        {
            await EnsureManagerAsync();
            var session = ResolveActiveSession();
            if (session is not null && await session.TryTogglePlayPauseAsync())
                return;

            nint ytHwnd = NativeMethods.FindYouTubeWindow(ExtractBrowserProcHint(session?.SourceAppUserModelId), includeMinimized: true);
            if (ytHwnd != 0)
                NativeMethods.PostMediaAppCommand(ytHwnd, 14 /* APPCOMMAND_MEDIA_PLAY_PAUSE */);

            // Only send DOM keystroke if YouTube is already the active foreground window (never pop up minimized browser).
            if (NativeMethods.IsForegroundBrowserYouTube())
                await SendYouTubeKeyInPlaceAsync(0x4B /* K */, withShift: false);
        }
        catch { }
    }

    public Task NextAsync() => ExecuteSkipAsync(isNext: true);

    public Task PreviousAsync() => ExecuteSkipAsync(isNext: false);

    public async Task SeekAsync(int deltaSeconds)
    {
        try
        {
            await EnsureManagerAsync();
            var session = ResolveActiveSession();
            if (session is not null)
            {
                var tl = session.GetTimelineProperties();
                if (tl is not null && tl.EndTime > TimeSpan.Zero)
                {
                    TimeSpan target = tl.Position + TimeSpan.FromSeconds(deltaSeconds);
                    if (target < TimeSpan.Zero) target = TimeSpan.Zero;
                    if (target > tl.EndTime) target = tl.EndTime;
                    if (await session.TryChangePlaybackPositionAsync(target.Ticks))
                        return;
                }
            }

            if (NativeMethods.IsForegroundBrowserYouTube())
                await SendYouTubeKeyInPlaceAsync(deltaSeconds >= 0 ? (ushort)0x4C /* L */ : (ushort)0x4A /* J */, withShift: false);
        }
        catch { }
    }

    public async Task ToggleVideoFullscreenAsync()
    {
        try
        {
            if (NativeMethods.IsForegroundBrowserYouTube())
                await SendYouTubeKeyInPlaceAsync(0x46 /* F */, withShift: false);
        }
        catch { }
    }

    private async Task ExecuteSkipAsync(bool isNext)
    {
        try
        {
            await EnsureManagerAsync();
            var session = ResolveActiveSession();
            bool isBrowser = session is not null && IsBrowserAumid(session.SourceAppUserModelId);

            if (session is not null)
            {
                string titleBefore = string.Empty;
                if (isBrowser)
                {
                    try { titleBefore = (await session.TryGetMediaPropertiesAsync())?.Title ?? string.Empty; } catch { }
                }

                bool skipped = isNext
                    ? await session.TrySkipNextAsync()
                    : await session.TrySkipPreviousAsync();

                if (skipped)
                {
                    if (!isBrowser)
                        return;

                    await Task.Delay(180);
                    string titleAfter = string.Empty;
                    try { titleAfter = (await session.TryGetMediaPropertiesAsync())?.Title ?? string.Empty; } catch { }
                    if (!string.IsNullOrEmpty(titleAfter) && !string.Equals(titleAfter, titleBefore, StringComparison.Ordinal))
                        return;
                }
            }

            // Never restore or steal focus from Desktop/Games; only send YouTube keyboard shortcuts if YouTube is already focused.
            if (NativeMethods.IsForegroundBrowserYouTube())
            {
                await SendYouTubeKeyInPlaceAsync(isNext ? (ushort)0x4E /* N */ : (ushort)0x50 /* P */, withShift: true);
                return;
            }

            nint ytHwnd = NativeMethods.FindYouTubeWindow(ExtractBrowserProcHint(session?.SourceAppUserModelId), includeMinimized: true);
            if (ytHwnd != 0)
                NativeMethods.PostMediaAppCommand(ytHwnd, isNext ? 11 /* NEXTTRACK */ : 12 /* PREVIOUSTRACK */);
            NativeMethods.SendMediaKey(isNext ? NativeMethods.VkMediaNextTrack : NativeMethods.VkMediaPrevTrack);
        }
        catch { }
    }

    private static string? ExtractBrowserProcHint(string? aumid)
    {
        if (string.IsNullOrWhiteSpace(aumid)) return null;
        string lower = aumid.ToLowerInvariant();
        if (lower.Contains("brave")) return "brave";
        if (lower.Contains("msedge") || lower.Contains("edge")) return "msedge";
        if (lower.Contains("chrome")) return "chrome";
        if (lower.Contains("firefox")) return "firefox";
        if (lower.Contains("opera")) return "opera";
        if (lower.Contains("vivaldi")) return "vivaldi";
        return null;
    }

    private static bool IsBrowserAumid(string? aumid)
    {
        if (string.IsNullOrWhiteSpace(aumid))
            return false;
        string lower = aumid.ToLowerInvariant();
        return lower.Contains("chrome") || lower.Contains("brave") || lower.Contains("msedge") ||
               lower.Contains("edge") || lower.Contains("firefox") || lower.Contains("opera") ||
               lower.Contains("vivaldi");
    }

    private static async Task SendYouTubeKeyInPlaceAsync(ushort vkLetter, bool withShift)
    {
        // Flush held Ctrl/Alt (and Shift if sending an unshifted key like J/K/L/F) before sending YouTube shortcut in-place.
        NativeMethods.ReleaseHeldModifiers(includeShift: !withShift);
        await Task.Delay(25);
        await NativeMethods.SendShortcutKeyAsync(vkLetter, withShift);
    }

    public static string FormatSourceAppName(string? aumid)
    {
        if (string.IsNullOrWhiteSpace(aumid))
            return "Media";

        string lower = aumid.ToLowerInvariant();
        if (lower.Contains("spotify")) return "Spotify";
        if (lower.Contains("chrome")) return "Chrome / YouTube";
        if (lower.Contains("brave")) return "Brave / YouTube";
        if (lower.Contains("msedge") || lower.Contains("edge")) return "Edge / YouTube";
        if (lower.Contains("firefox")) return "Firefox / YouTube";
        if (lower.Contains("vlc")) return "VLC";
        if (lower.Contains("applemusic")) return "Apple Music";
        if (lower.Contains("zune") || lower.Contains("mediaplayer")) return "Media Player";

        string clean = aumid.Split('!')[0];
        int dot = clean.LastIndexOf('.');
        if (dot >= 0 && dot < clean.Length - 1)
            clean = clean[(dot + 1)..];
        clean = clean.Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
        return string.IsNullOrWhiteSpace(clean) ? "Media" : clean;
    }

    private static async Task<BitmapImage?> DecodeThumbnailAsync(IRandomAccessStreamReference thumbRef, DispatcherQueue dispatcher)
    {
        try
        {
            using IRandomAccessStreamWithContentType stream = await thumbRef.OpenReadAsync();
            var tcs = new TaskCompletionSource<BitmapImage?>();
            dispatcher.TryEnqueue(async () =>
            {
                try
                {
                    var bmp = new BitmapImage();
                    await bmp.SetSourceAsync(stream);
                    tcs.TrySetResult(bmp);
                }
                catch
                {
                    tcs.TrySetResult(null);
                }
            });
            return await tcs.Task;
        }
        catch
        {
            return null;
        }
    }
}
