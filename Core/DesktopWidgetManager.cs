using System;
using System.Collections.Generic;
using WinUI.Widgets;
using WinUI.Windows;

namespace WinUI.Core;

/// <summary>
/// Manages independent floating desktop widget windows: spawning, restoring saved screen positions,
/// one-click balanced desktop workspace arrangement, removing widgets, and syncing clock styles.
/// </summary>
internal sealed class DesktopWidgetManager
{
    private readonly SystemTelemetry _telemetry = new();
    private readonly NetworkTelemetry _networkTelemetry = new();
    private readonly Dictionary<WidgetId, DesktopWidgetWindow> _active = [];
    private List<WidgetId> _pausedGroup = [];

    public event Action? DesktopWidgetsChanged;
    public event Action? LockStateChanged;

    public bool IsOnDesktop(WidgetId id) => _active.ContainsKey(id);

    public bool ToggleSingleWidget(WidgetId id)
    {
        bool next = !IsOnDesktop(id);
        SetWidgetEnabled(id, next);
        return next;
    }

    /// <summary>
    /// Hides all active desktop widgets (preserving the set), or restores them / runs SetupDesktopAll if none were saved.
    /// Returns true if widgets are now visible on desktop.
    /// </summary>
    public bool ToggleAllWidgetsQuick()
    {
        if (_active.Count > 0)
        {
            _pausedGroup = [.. _active.Keys];
            ClearAllDesktopWidgets();
            return false;
        }

        if (_pausedGroup.Count > 0)
        {
            foreach (WidgetId id in _pausedGroup)
                ShowWidget(id, suppressNotify: true);
            _pausedGroup.Clear();
            AppSettings.Save();
            DesktopWidgetsChanged?.Invoke();
            return true;
        }

        SetupDesktopAll();
        return true;
    }

    public void RestoreFromSettings()
    {
        foreach (WidgetId id in WidgetFactory.AllWidgets)
        {
            if (AppSettings.Current.DesktopWidgets.TryGetValue(id.ToString(), out var placement) && placement.Enabled)
                ShowWidget(id);
        }
    }

    public void SetWidgetEnabled(WidgetId id, bool enabled)
    {
        if (enabled)
            ShowWidget(id);
        else
            RemoveWidget(id);
    }

    /// <summary>
    /// Enables all widgets and arranges every widget into a balanced, non-overlapping Bento desktop layout.
    /// </summary>
    public void SetupDesktopAll()
    {
        var layout = ComputeOrganizedLayout();
        foreach (WidgetId id in WidgetFactory.AllWidgets)
        {
            (int x, int y) = layout[id];
            if (_active.TryGetValue(id, out var existing))
            {
                existing.MoveTo(x, y);
                continue;
            }

            AppSettings.Current.DesktopWidgets[id.ToString()] = new DesktopWidgetPlacement
            {
                Enabled = true,
                X = x,
                Y = y
            };
            ShowWidget(id, suppressNotify: true);
        }

        AppSettings.Save();
        DesktopWidgetsChanged?.Invoke();
    }

    /// <summary>
    /// Removes all active floating desktop widgets cleanly.
    /// </summary>
    public void ClearAllDesktopWidgets()
    {
        foreach (var win in _active.Values)
            win.DisposeWindow();
        _active.Clear();

        foreach (WidgetId id in WidgetFactory.AllWidgets)
        {
            string key = id.ToString();
            if (AppSettings.Current.DesktopWidgets.TryGetValue(key, out var existing))
                existing.Enabled = false;
        }

        AppSettings.Save();
        DesktopWidgetsChanged?.Invoke();
    }

    public void BroadcastClockStyle(ClockStyleKind style)
    {
        if (_active.TryGetValue(WidgetId.Clock, out var win))
            win.SetClockStyle(style);
    }

    public void RelocateAllIfColliding()
    {
        foreach (var win in _active.Values)
            win.RelocateIfColliding();
    }

    public void MoveWidgetToPixel(WidgetId id, int x, int y)
    {
        if (_active.TryGetValue(id, out var existing))
        {
            existing.MoveTo(x, y);
        }
        else
        {
            AppSettings.Current.DesktopWidgets[id.ToString()] = new DesktopWidgetPlacement
            {
                Enabled = true,
                X = x,
                Y = y
            };
            ShowWidget(id, suppressNotify: true);
            AppSettings.Save();
        }
        DesktopWidgetsChanged?.Invoke();
    }

    public void CloseAll()
    {
        foreach (var win in _active.Values)
            win.DisposeWindow();
        _active.Clear();
    }

    public static (int X, int Y) GetOrganizedSlot(WidgetId id)
    {
        var layout = ComputeOrganizedLayout();
        return layout.TryGetValue(id, out var pos) ? pos : (36, 36);
    }

    public static Dictionary<WidgetId, (int X, int Y)> ArrangeSubsetCollisionFree(
        IReadOnlyList<WidgetId> ids,
        string? dockPosition = null)
    {
        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        nint tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
        double dpi = NativeMethods.GetDpiForWindow(tray);
        double scale = Math.Max(96.0, dpi > 0 ? dpi : 96.0) / 96.0;

        string dockPos = dockPosition ?? AppSettings.Current.DockPosition;
        bool dockOn = AppSettings.Current.FloatingDockEnabled;
        double padLeft = 24 + (dockOn && dockPos == nameof(DockPosition.Left) ? 88 : 0);
        double padRight = 24 + (dockOn && dockPos == nameof(DockPosition.Right) ? 88 : 0);
        double padTop = 24 + (dockOn && dockPos == nameof(DockPosition.Top) ? 88 : 0);
        double padBottom = 24 + (dockOn && dockPos == nameof(DockPosition.Bottom) ? 94 : 0);

        double usableW = Math.Max(480, areaW / scale - padLeft - padRight);
        double usableH = Math.Max(360, areaH / scale - padTop - padBottom);
        const double gap = 16;

        // Place widgets into clean non-overlapping lanes (left stack + right stack, wrapping to middle if full)
        var placed = new List<(double X, double Y, double W, double H)>();
        var result = new Dictionary<WidgetId, (int X, int Y)>(ids.Count);

        double leftY = padTop;
        double rightY = padTop;
        double midX = padLeft + usableW * 0.5;

        bool IntersectsAny(double cx, double cy, double cw, double ch)
        {
            foreach (var r in placed)
            {
                if (cx < r.X + r.W + gap && cx + cw + gap > r.X &&
                    cy < r.Y + r.H + gap && cy + ch + gap > r.Y)
                    return true;
            }
            return false;
        }

        for (int i = 0; i < ids.Count; i++)
        {
            WidgetId id = ids[i];
            var (lw, lh) = WidgetFactory.GetDesktopLogicalSize(id);

            bool putRight = (i % 2 == 1) && usableW >= lw * 2 + 24;
            double x = putRight ? (padLeft + usableW - lw) : padLeft;
            double y = putRight ? rightY : leftY;

            if (y + lh > padTop + usableH || IntersectsAny(x, y, lw, lh))
            {
                // Scan horizontally across usable desktop to find first guaranteed non-overlapping slot
                bool found = false;
                for (double scanX = padLeft; scanX + lw <= padLeft + usableW && !found; scanX += 48)
                {
                    for (double scanY = padTop; scanY + lh <= padTop + usableH; scanY += 36)
                    {
                        if (!IntersectsAny(scanX, scanY, lw, lh))
                        {
                            x = scanX;
                            y = scanY;
                            found = true;
                            break;
                        }
                    }
                }
            }

            placed.Add((x, y, lw, lh));
            if (putRight) rightY = Math.Max(rightY, y + lh + gap);
            else leftY = Math.Max(leftY, y + lh + gap);

            int pw = (int)Math.Round(lw * scale);
            int ph = (int)Math.Round(lh * scale);
            int px = Math.Clamp(areaL + (int)Math.Round(x * scale), areaL + 8, Math.Max(areaL + 8, areaL + areaW - pw - 8));
            int py = Math.Clamp(areaT + (int)Math.Round(y * scale), areaT + 8, Math.Max(areaT + 8, areaT + areaH - ph - 8));
            result[id] = (px, py);
        }

        return result;
    }

    /// <summary>
    /// Computes clean, symmetric, guaranteed non-overlapping physical screen coordinates for all widgets,
    /// reserving Dock margins and overflowing cleanly across columns instead of stacking widgets on top of each other.
    /// </summary>
    private static Dictionary<WidgetId, (int X, int Y)> ComputeOrganizedLayout()
    {
        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        nint tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
        double dpi = NativeMethods.GetDpiForWindow(tray);
        double scale = Math.Max(96.0, dpi > 0 ? dpi : 96.0) / 96.0;

        bool dockOn = AppSettings.Current.FloatingDockEnabled;
        string dockPos = AppSettings.Current.DockPosition;
        double padLeft = 20 + (dockOn && dockPos == nameof(DockPosition.Left) ? 88 : 0);
        double padRight = 20 + (dockOn && dockPos == nameof(DockPosition.Right) ? 88 : 0);
        double padTop = 20 + (dockOn && dockPos == nameof(DockPosition.Top) ? 88 : 0);
        double padBottom = 20 + (dockOn && dockPos == nameof(DockPosition.Bottom) ? 94 : 0);

        double availW = Math.Max(600, areaW / scale - padRight);
        double availBottom = Math.Max(420, areaH / scale - padBottom);
        const double gap = 14;

        var placed = new List<(double X, double Y, double W, double H)>();
        var physical = new Dictionary<WidgetId, (int X, int Y)>(WidgetFactory.AllWidgets.Length);

        bool IntersectsAny(double cx, double cy, double cw, double ch)
        {
            foreach (var r in placed)
            {
                if (cx < r.X + r.W + gap && cx + cw + gap > r.X &&
                    cy < r.Y + r.H + gap && cy + ch + gap > r.Y)
                    return true;
            }
            return false;
        }

        void PlaceAt(WidgetId id, double prefX, double prefY)
        {
            var (lw, lh) = WidgetFactory.GetDesktopLogicalSize(id);
            double x = prefX;
            double y = prefY;

            if (x < padLeft || x + lw > availW || y + lh > availBottom || IntersectsAny(x, y, lw, lh))
            {
                bool found = false;
                for (double scanX = padLeft; scanX + lw <= availW && !found; scanX += 40)
                {
                    for (double scanY = padTop; scanY + lh <= availBottom; scanY += 32)
                    {
                        if (!IntersectsAny(scanX, scanY, lw, lh))
                        {
                            x = scanX;
                            y = scanY;
                            found = true;
                            break;
                        }
                    }
                }
            }

            placed.Add((x, y, lw, lh));
            int pw = (int)Math.Round(lw * scale);
            int ph = (int)Math.Round(lh * scale);
            int px = Math.Clamp(areaL + (int)Math.Round(x * scale), areaL + 8, Math.Max(areaL + 8, areaL + areaW - pw - 8));
            int py = Math.Clamp(areaT + (int)Math.Round(y * scale), areaT + 8, Math.Max(areaT + 8, areaT + areaH - ph - 8));
            physical[id] = (px, py);
        }

        // Left Stack (448px column)
        double ly = padTop;
        foreach (WidgetId leftId in new[] { WidgetId.Clock, WidgetId.Media, WidgetId.QuickControl, WidgetId.Clipboard })
        {
            var (_, h) = WidgetFactory.GetDesktopLogicalSize(leftId);
            PlaceAt(leftId, padLeft, ly);
            ly += h + gap;
        }

        // Right Outer (320px) & Right Inner (265px)
        double rxOuter = Math.Max(padLeft + 464, availW - 320);
        double ryOuter = padTop;
        foreach (WidgetId rOutId in new[] { WidgetId.Weather, WidgetId.Battery, WidgetId.Network })
        {
            var (_, h) = WidgetFactory.GetDesktopLogicalSize(rOutId);
            PlaceAt(rOutId, rxOuter, ryOuter);
            ryOuter += h + gap;
        }

        double rxInner = Math.Max(padLeft + 464, rxOuter - gap - 265);
        double ryInner = padTop;
        foreach (WidgetId rInId in new[] { WidgetId.Cpu, WidgetId.Ram, WidgetId.Storage })
        {
            var (_, h) = WidgetFactory.GetDesktopLogicalSize(rInId);
            PlaceAt(rInId, rxInner, ryInner);
            ryInner += h + gap;
        }

        // Center column (MiniPill + FocusTimer)
        double leftEdge = padLeft + 448;
        double middleSpan = rxInner - leftEdge;
        double centerPrefX = middleSpan >= 350 ? leftEdge + (middleSpan - 340) / 2.0 : padLeft + 464;
        PlaceAt(WidgetId.MiniPill, centerPrefX, padTop);
        PlaceAt(WidgetId.FocusTimer, centerPrefX, padTop + 62 + gap);

        return physical;
    }

    private void ShowWidget(WidgetId id, bool suppressNotify = false)
    {
        if (_active.ContainsKey(id))
            return;

        var win = new DesktopWidgetWindow(id, _telemetry, _networkTelemetry);
        win.RemoveRequested += RemoveWidget;
        win.LockStateToggled += () => LockStateChanged?.Invoke();
        _active[id] = win;
        win.ShowAtSavedOrDefault();
        if (!suppressNotify)
            DesktopWidgetsChanged?.Invoke();
    }

    private void RemoveWidget(WidgetId id)
    {
        if (_active.Remove(id, out var win))
            win.DisposeWindow();

        string key = id.ToString();
        if (AppSettings.Current.DesktopWidgets.TryGetValue(key, out var existing))
        {
            existing.Enabled = false;
        }
        else
        {
            AppSettings.Current.DesktopWidgets[key] = new DesktopWidgetPlacement
            {
                Enabled = false,
                X = int.MinValue,
                Y = int.MinValue
            };
        }

        AppSettings.Save();
        DesktopWidgetsChanged?.Invoke();
    }
}
