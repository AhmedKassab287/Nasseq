using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace WinUI.Core;

internal readonly record struct DriveStat(string Name, int UsedPercent, double UsedGb, double TotalGb);

internal readonly record struct TelemetrySnapshot(
    int CpuPercent,
    int RamPercent,
    double RamUsedGb,
    double RamTotalGb,
    bool HasBattery,
    int BatteryPercent,
    bool IsCharging,
    IReadOnlyList<DriveStat> Drives);

/// <summary>
/// Lightweight Win32/BCL system telemetry sampler for the Glassmorphism widgets.
/// </summary>
internal sealed class SystemTelemetry
{
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasCpuBaseline;
    private long _lastDriveSampleTick;
    private IReadOnlyList<DriveStat> _cachedDrives = [];

    public TelemetrySnapshot Sample()
    {
        int cpu = SampleCpuPercent();
        var (ramPct, ramUsed, ramTotal) = SampleMemory();
        var (hasBattery, batPct, charging) = SamplePower();

        long nowTicks = Environment.TickCount64;
        if (_cachedDrives.Count == 0 || nowTicks - _lastDriveSampleTick >= 8000)
        {
            _cachedDrives = SampleDrives();
            _lastDriveSampleTick = nowTicks;
        }

        return new TelemetrySnapshot(cpu, ramPct, ramUsed, ramTotal, hasBattery, batPct, charging, _cachedDrives);
    }

    private int SampleCpuPercent()
    {
        if (!NativeMethods.GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
            return 0;

        ulong idle = idleFt.ToUInt64();
        ulong kernel = kernelFt.ToUInt64();
        ulong user = userFt.ToUInt64();

        if (!_hasCpuBaseline)
        {
            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
            _hasCpuBaseline = true;
            return 0;
        }

        ulong idleDiff = idle - _prevIdle;
        ulong kernelDiff = kernel - _prevKernel;
        ulong userDiff = user - _prevUser;

        _prevIdle = idle;
        _prevKernel = kernel;
        _prevUser = user;

        ulong total = kernelDiff + userDiff;
        if (total == 0)
            return 0;

        double usage = (double)(total - idleDiff) * 100.0 / total;
        return Math.Clamp((int)Math.Round(usage), 0, 100);
    }

    private static (int percent, double usedGb, double totalGb) SampleMemory()
    {
        var status = new NativeMethods.MemoryStatusEx
        {
            dwLength = (uint)Marshal.SizeOf<NativeMethods.MemoryStatusEx>()
        };
        if (!NativeMethods.GlobalMemoryStatusEx(ref status) || status.ullTotalPhys == 0)
            return (0, 0, 0);

        const double bytesPerGb = 1024.0 * 1024.0 * 1024.0;
        double totalGb = status.ullTotalPhys / bytesPerGb;
        double usedGb = (status.ullTotalPhys - status.ullAvailPhys) / bytesPerGb;
        int pct = Math.Clamp((int)status.dwMemoryLoad, 0, 100);
        return (pct, usedGb, totalGb);
    }

    private static (bool hasBattery, int percent, bool isCharging) SamplePower()
    {
        if (!NativeMethods.GetSystemPowerStatus(out var power))
            return (false, 100, true);

        bool noBattery = (power.BatteryFlag & 128) != 0 || power.BatteryFlag == 255;
        if (noBattery)
            return (false, 100, true);

        int pct = power.BatteryLifePercent <= 100 ? power.BatteryLifePercent : 100;
        bool charging = power.ACLineStatus == 1 || (power.BatteryFlag & 8) != 0;
        return (true, pct, charging);
    }

    private static IReadOnlyList<DriveStat> SampleDrives()
    {
        var list = new List<DriveStat>(2);
        try
        {
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady || drive.TotalSize <= 0)
                    continue;

                const double bytesPerGb = 1024.0 * 1024.0 * 1024.0;
                double totalGb = drive.TotalSize / bytesPerGb;
                double usedGb = (drive.TotalSize - drive.TotalFreeSpace) / bytesPerGb;
                int pct = Math.Clamp((int)Math.Round(usedGb * 100.0 / totalGb), 0, 100);
                string shortName = drive.Name.TrimEnd('\\');
                list.Add(new DriveStat(shortName, pct, usedGb, totalGb));
                if (list.Count == 2)
                    break;
            }
        }
        catch
        {
            // Ignore transient drive query errors.
        }
        return list;
    }
}
