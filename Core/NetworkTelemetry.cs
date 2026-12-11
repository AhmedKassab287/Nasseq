using System;
using System.Globalization;
using System.Net.NetworkInformation;

namespace WinUI.Core;

internal readonly record struct NetworkSnapshot(string DownloadText, string UploadText, int ActivityPercent);

/// <summary>
/// Samples real network adapter throughput (Download / Upload bytes per second).
/// </summary>
internal sealed class NetworkTelemetry
{
    private long _prevRx;
    private long _prevTx;
    private long _prevTick;
    private bool _hasBaseline;

    public NetworkSnapshot Sample()
    {
        long rx = 0;
        long tx = 0;
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                    continue;

                IPv4InterfaceStatistics stats = ni.GetIPv4Statistics();
                rx += stats.BytesReceived;
                tx += stats.BytesSent;
            }
        }
        catch
        {
            return new NetworkSnapshot("0 KB/s", "0 KB/s", 0);
        }

        long now = Environment.TickCount64;
        if (!_hasBaseline || now <= _prevTick)
        {
            _prevRx = rx;
            _prevTx = tx;
            _prevTick = now;
            _hasBaseline = true;
            return new NetworkSnapshot("0 KB/s", "0 KB/s", 0);
        }

        double seconds = Math.Max(0.25, (now - _prevTick) / 1000.0);
        double downRate = Math.Max(0, (rx - _prevRx) / seconds);
        double upRate = Math.Max(0, (tx - _prevTx) / seconds);

        _prevRx = rx;
        _prevTx = tx;
        _prevTick = now;

        // Normalize activity bar against 5 MB/s for clean visual feedback
        int activity = Math.Clamp((int)Math.Round((downRate + upRate) / (5.0 * 1024 * 1024) * 100.0), 0, 100);
        return new NetworkSnapshot(FormatSpeed(downRate), FormatSpeed(upRate), activity);
    }

    private static string FormatSpeed(double bytesPerSec)
    {
        if (bytesPerSec >= 1024 * 1024)
            return string.Create(CultureInfo.InvariantCulture, $"{bytesPerSec / (1024 * 1024):0.0} MB/s");
        return string.Create(CultureInfo.InvariantCulture, $"{bytesPerSec / 1024.0:0} KB/s");
    }
}
