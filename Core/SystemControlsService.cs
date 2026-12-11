using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WinUI.Core;

/// <summary>
/// CoreAudio COM interop for master speaker volume/mute and global microphone mute/unmute
/// across Discord, games, browsers (Google Meet), and Windows endpoints.
/// </summary>
internal static class SystemControlsService
{
    private static readonly Guid ClsidMmDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidIAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");

    public static (int Percent, bool Muted) GetMasterVolume()
    {
        IAudioEndpointVolume? vol = TryGetDefaultEndpointVolume(0 /* eRender */, 1 /* eMultimedia */);
        if (vol is null)
            return (50, false);

        try
        {
            vol.GetMasterVolumeLevelScalar(out float level);
            vol.GetMute(out bool muted);
            return (Math.Clamp((int)Math.Round(level * 100f), 0, 100), muted);
        }
        catch
        {
            return (50, false);
        }
        finally
        {
            Marshal.ReleaseComObject(vol);
        }
    }

    public static void SetMasterVolume(int percent)
    {
        IAudioEndpointVolume? vol = TryGetDefaultEndpointVolume(0 /* eRender */, 1 /* eMultimedia */);
        if (vol is null)
            return;

        try
        {
            float scalar = Math.Clamp(percent / 100f, 0f, 1f);
            Guid ctx = Guid.Empty;
            vol.SetMasterVolumeLevelScalar(scalar, ref ctx);
        }
        catch { }
        finally
        {
            Marshal.ReleaseComObject(vol);
        }
    }

    public static int StepMasterVolume(int deltaPercent)
    {
        var (cur, _) = GetMasterVolume();
        int next = Math.Clamp(cur + deltaPercent, 0, 100);
        SetMasterVolume(next);
        return next;
    }

    public static bool ToggleMute()
    {
        IAudioEndpointVolume? vol = TryGetDefaultEndpointVolume(0 /* eRender */, 1 /* eMultimedia */);
        if (vol is null)
            return false;

        try
        {
            vol.GetMute(out bool muted);
            Guid ctx = Guid.Empty;
            vol.SetMute(!muted, ref ctx);
            return !muted;
        }
        catch
        {
            return false;
        }
        finally
        {
            Marshal.ReleaseComObject(vol);
        }
    }

    public static bool IsMicMuted()
    {
        IAudioEndpointVolume? mic = TryGetDefaultEndpointVolume(1 /* eCapture */, 2 /* eCommunications */)
            ?? TryGetDefaultEndpointVolume(1 /* eCapture */, 0 /* eConsole */);
        if (mic is null)
            return false;

        try
        {
            mic.GetMute(out bool muted);
            return muted;
        }
        catch
        {
            return false;
        }
        finally
        {
            Marshal.ReleaseComObject(mic);
        }
    }

    /// <summary>
    /// Toggles microphone mute globally across all active Windows capture endpoints
    /// so Discord, Google Meet, and games all reflect the mute state reliably.
    /// </summary>
    public static bool ToggleMicMute()
    {
        bool nextMuted = !IsMicMuted();
        bool anySet = false;
        Guid ctx = Guid.Empty;

        foreach (IAudioEndpointVolume ep in EnumerateActiveEndpoints(1 /* eCapture */))
        {
            try
            {
                ep.SetMute(nextMuted, ref ctx);
                anySet = true;
            }
            catch { }
            finally
            {
                Marshal.ReleaseComObject(ep);
            }
        }

        if (!anySet)
        {
            IAudioEndpointVolume? fallback = TryGetDefaultEndpointVolume(1 /* eCapture */, 0 /* eConsole */);
            if (fallback is not null)
            {
                try
                {
                    fallback.SetMute(nextMuted, ref ctx);
                }
                catch { }
                finally
                {
                    Marshal.ReleaseComObject(fallback);
                }
            }
        }

        return nextMuted;
    }

    private static IAudioEndpointVolume? TryGetDefaultEndpointVolume(int dataFlow, int role)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        try
        {
            Type? type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null)
                return null;

            enumerator = Activator.CreateInstance(type) as IMMDeviceEnumerator;
            if (enumerator is null)
                return null;

            enumerator.GetDefaultAudioEndpoint(dataFlow, role, out device);
            if (device is null)
                return null;

            Guid iid = IidIAudioEndpointVolume;
            device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out object epObj);
            return epObj as IAudioEndpointVolume;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (device is not null) Marshal.ReleaseComObject(device);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    private static List<IAudioEndpointVolume> EnumerateActiveEndpoints(int dataFlow)
    {
        var results = new List<IAudioEndpointVolume>();
        IMMDeviceEnumerator? enumerator = null;
        IMMDeviceCollection? collection = null;
        try
        {
            Type? type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null)
                return results;

            enumerator = Activator.CreateInstance(type) as IMMDeviceEnumerator;
            if (enumerator is null)
                return results;

            enumerator.EnumAudioEndpoints(dataFlow, 1 /* DEVICE_STATE_ACTIVE */, out collection);
            if (collection is null)
                return results;

            collection.GetCount(out uint count);
            Guid iid = IidIAudioEndpointVolume;
            for (uint i = 0; i < count; i++)
            {
                IMMDevice? dev = null;
                try
                {
                    collection.Item(i, out dev);
                    if (dev is not null)
                    {
                        dev.Activate(ref iid, 23, IntPtr.Zero, out object obj);
                        if (obj is IAudioEndpointVolume ep)
                            results.Add(ep);
                    }
                }
                catch { }
                finally
                {
                    if (dev is not null) Marshal.ReleaseComObject(dev);
                }
            }
        }
        catch { }
        finally
        {
            if (collection is not null) Marshal.ReleaseComObject(collection);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }

        return results;
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IMMDeviceCollection ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        int GetCount(out uint pcDevices);
        int Item(uint nDevice, out IMMDevice ppDevice);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out uint pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }
}
