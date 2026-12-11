using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WinUI.Core;

internal enum FolderAnchorEdge
{
    Left,
    Right,
    Top,
    Bottom
}

internal enum GridAnchorZone
{
    TopLeft,
    TopCenter,
    TopRight,
    MiddleLeft,
    MiddleRight,
    BottomLeft,
    BottomCenter,
    BottomRight,
    BestFree
}

/// <summary>
/// Reads the real Windows Desktop SysListView32 icon grid and active Nasseq surfaces
/// to enforce non-overlapping grid placement (e.g., 2x2 or 3x2 desktop icon cells)
/// when creating, restoring, resizing, or dragging Smart Glass Folders and Widgets.
/// </summary>
internal static class DesktopIconGridService
{
    private const uint ProcessVmOperation = 0x0008;
    private const uint ProcessVmRead = 0x0010;
    private const uint MemCommit = 0x1000;
    private const uint MemRelease = 0x8000;
    private const uint PageReadWrite = 0x04;
    private const uint LvmGetItemCount = 0x1004;
    private const uint LvmGetItemRect = 0x100E;
    private const uint LvmGetItemPosition = 0x1010;
    private const uint LvmGetItemSpacing = 0x1033;

    internal const int MaxPinnedFolders = 10;

    internal readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
    {
        public bool Intersects(PixelRect other) =>
            Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;
    }

    internal sealed record DesktopGridSnapshot(
        int Cols, int Rows, int CellW, int CellH, int MinX, int MinY,
        int AreaL, int AreaT, int AreaW, int AreaH, double Scale,
        List<PixelRect> DesktopIcons, PixelRect? DockRect);

    public static bool HasDesktopCollision(
        int x, int y, int widthPx, int heightPx,
        string? excludeFolderId = null, string? excludeWidgetKey = null)
    {
        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        double scale = GetPrimaryDpiScale();
        var occupied = CollectAllOccupiedRects(scale, excludeFolderId, excludeWidgetKey, areaL, areaT, areaW, areaH);
        return IntersectsAny(occupied, x, y, widthPx, heightPx, padPx: -3);
    }

    internal static bool IntersectsAny(List<PixelRect> occupied, int x, int y, int widthPx, int heightPx, int padPx = -3)
    {
        var candidate = new PixelRect(x - padPx, y - padPx, x + widthPx + padPx, y + heightPx + padPx);
        if (candidate.Left >= candidate.Right || candidate.Top >= candidate.Bottom)
            return false;
        for (int i = 0; i < occupied.Count; i++)
        {
            if (candidate.Intersects(occupied[i]))
                return true;
        }
        return false;
    }

    internal static List<PixelRect> GetOccupiedRectsFromSnapshot(
        DesktopGridSnapshot snap,
        string? excludeFolderId = null,
        string? excludeWidgetKey = null)
    {
        var occupied = new List<PixelRect>(snap.DesktopIcons.Count + 16);
        occupied.AddRange(snap.DesktopIcons);
        CollectActiveNasseqRects(occupied, snap.Scale, excludeFolderId, excludeWidgetKey, snap.AreaL, snap.AreaT, snap.AreaW, snap.AreaH);
        return occupied;
    }

    public static bool TryFindFreeFolderSlot(
        int widthPx, int heightPx,
        out int x, out int y,
        string? excludeFolderId = null,
        int preferredX = -1, int preferredY = -1)
    {
        return TryFindFreeSlotInternal(widthPx, heightPx, excludeFolderId, excludeWidgetKey: null, preferredX, preferredY, out x, out y);
    }

    public static (int X, int Y) FindFreeFolderSlot(
        int widthPx, int heightPx,
        string? excludeFolderId = null,
        int preferredX = -1, int preferredY = -1)
    {
        return TryFindFreeSlotInternal(widthPx, heightPx, excludeFolderId, null, preferredX, preferredY, out int x, out int y)
            ? (x, y)
            : (-1, -1);
    }

    public static bool TryFindFreeWidgetSlot(
        int widthPx, int heightPx,
        string excludeWidgetKey,
        out int x, out int y,
        int preferredX = -1, int preferredY = -1)
    {
        return TryFindFreeSlotInternal(widthPx, heightPx, excludeFolderId: null, excludeWidgetKey: excludeWidgetKey, preferredX, preferredY, out x, out y);
    }

    public static (int X, int Y) FindFreeWidgetSlot(
        int widthPx, int heightPx,
        string excludeWidgetKey,
        int preferredX = -1, int preferredY = -1)
    {
        return TryFindFreeSlotInternal(widthPx, heightPx, null, excludeWidgetKey, preferredX, preferredY, out int x, out int y)
            ? (x, y)
            : (preferredX >= 0 ? preferredX : 24, preferredY >= 0 ? preferredY : 24);
    }

    public static bool TryFindAnchorSlot(
        int widthPx, int heightPx,
        string? excludeFolderId, string? excludeWidgetKey,
        GridAnchorZone zone,
        out int x, out int y)
    {
        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        double scale = GetPrimaryDpiScale();
        GetWorkMargins(scale, areaL, areaT, areaW, areaH, widthPx, heightPx, out int minX, out int minY, out int maxX, out int maxY);

        if (zone == GridAnchorZone.BestFree)
            return TryFindFreeSlotInternal(widthPx, heightPx, excludeFolderId, excludeWidgetKey, -1, -1, out x, out y);

        int midX = minX + (maxX - minX) / 2;
        int midY = minY + (maxY - minY) / 2;
        var (prefX, prefY) = zone switch
        {
            GridAnchorZone.TopLeft => (minX, minY),
            GridAnchorZone.TopCenter => (midX, minY),
            GridAnchorZone.TopRight => (maxX, minY),
            GridAnchorZone.MiddleLeft => (minX, midY),
            GridAnchorZone.MiddleRight => (maxX, midY),
            GridAnchorZone.BottomLeft => (minX, maxY),
            GridAnchorZone.BottomCenter => (midX, maxY),
            _ => (maxX, maxY) // BottomRight
        };

        return TryFindFreeSlotInternal(widthPx, heightPx, excludeFolderId, excludeWidgetKey, prefX, prefY, out x, out y);
    }

    public static DesktopGridSnapshot GetGridSnapshot()
    {
        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        double scale = GetPrimaryDpiScale();
        var (cellW, cellH) = QueryDesktopCellSize(scale);
        int stepW = Math.Max(cellW, (int)Math.Round(76 * scale));
        int stepH = Math.Max(cellH, (int)Math.Round(96 * scale));
        int minX = areaL + (int)Math.Round(12 * scale);
        int minY = areaT + (int)Math.Round(12 * scale);
        int cols = Math.Max(8, (areaW - (int)Math.Round(24 * scale)) / stepW);
        int rows = Math.Max(5, (areaH - (int)Math.Round(24 * scale)) / stepH);

        var desktopIcons = new List<PixelRect>();
        CollectDesktopIconRects(desktopIcons, scale, areaL, areaT);

        PixelRect? dockRect = null;
        var liveDock = Windows.FloatingDockWindow.CurrentDockBounds;
        if (liveDock.Visible)
        {
            dockRect = new PixelRect(liveDock.Left, liveDock.Top, liveDock.Right, liveDock.Bottom);
        }
        else if (AppSettings.Current.FloatingDockEnabled)
        {
            int band = (int)Math.Round(96 * scale);
            string dp = AppSettings.Current.DockPosition;
            dockRect = dp switch
            {
                nameof(DockPosition.Top) => new PixelRect(areaL, areaT, areaL + areaW, areaT + band),
                nameof(DockPosition.Left) => new PixelRect(areaL, areaT, areaL + band, areaT + areaH),
                nameof(DockPosition.Right) => new PixelRect(areaL + areaW - band, areaT, areaL + areaW, areaT + areaH),
                _ => new PixelRect(areaL, areaT + areaH - band, areaL + areaW, areaT + areaH)
            };
        }

        return new DesktopGridSnapshot(cols, rows, stepW, stepH, minX, minY, areaL, areaT, areaW, areaH, scale, desktopIcons, dockRect);
    }

    public static (int X, int Y) SnapToDesktopGrid(int rawX, int rawY, int widthPx, int heightPx)
    {
        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        double scale = GetPrimaryDpiScale();
        var (cellW, cellH) = QueryDesktopCellSize(scale);
        GetWorkMargins(scale, areaL, areaT, areaW, areaH, widthPx, heightPx, out int minX, out int minY, out int maxX, out int maxY);

        int col = (int)Math.Round((rawX - minX) / (double)Math.Max(48, cellW));
        int row = (int)Math.Round((rawY - minY) / (double)Math.Max(48, cellH));
        int snappedX = Math.Clamp(minX + col * cellW, minX, maxX);
        int snappedY = Math.Clamp(minY + row * cellH, minY, maxY);
        return (snappedX, snappedY);
    }

    public static (int X, int Y) FindEdgeAlignedFolderSlot(
        int widthPx, int heightPx,
        FolderAnchorEdge edge,
        string? excludeFolderId = null)
    {
        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        double scale = GetPrimaryDpiScale();
        var (cellW, cellH) = QueryDesktopCellSize(scale);
        var occupied = CollectAllOccupiedRects(scale, excludeFolderId, null, areaL, areaT, areaW, areaH);
        GetWorkMargins(scale, areaL, areaT, areaW, areaH, widthPx, heightPx, out int minX, out int minY, out int maxX, out int maxY);

        bool IsFree(int x, int y) =>
            x >= minX && x <= maxX && y >= minY && y <= maxY &&
            !IntersectsAny(occupied, x, y, widthPx, heightPx, padPx: -3);

        int stepX = Math.Max(cellW, (int)Math.Round(76 * scale));
        int stepY = Math.Max(cellH, (int)Math.Round(96 * scale));

        switch (edge)
        {
            case FolderAnchorEdge.Right:
            {
                int colCount = Math.Max(0, (maxX - minX) / stepX);
                for (int c = colCount; c >= 0; c--)
                {
                    int x = Math.Clamp(minX + c * stepX, minX, maxX);
                    for (int y = minY; y <= maxY; y += stepY)
                        if (IsFree(x, y)) return (x, y);
                }
                break;
            }
            case FolderAnchorEdge.Top:
            {
                for (int y = minY; y <= maxY; y += stepY)
                {
                    for (int x = minX; x <= maxX; x += stepX)
                        if (IsFree(x, y)) return (x, y);
                }
                break;
            }
            case FolderAnchorEdge.Bottom:
            {
                int rowCount = Math.Max(0, (maxY - minY) / stepY);
                for (int r = rowCount; r >= 0; r--)
                {
                    int y = Math.Clamp(minY + r * stepY, minY, maxY);
                    for (int x = minX; x <= maxX; x += stepX)
                        if (IsFree(x, y)) return (x, y);
                }
                break;
            }
            default: // Left
            {
                for (int x = minX; x <= maxX; x += stepX)
                {
                    for (int y = minY; y <= maxY; y += stepY)
                        if (IsFree(x, y)) return (x, y);
                }
                break;
            }
        }

        return TryFindFreeSlotInternal(widthPx, heightPx, excludeFolderId, null, -1, -1, out int fx, out int fy)
            ? (fx, fy)
            : (-1, -1);
    }

    private static void GetWorkMargins(
        double scale, int areaL, int areaT, int areaW, int areaH,
        int widthPx, int heightPx,
        out int minX, out int minY, out int maxX, out int maxY)
    {
        int marginX = (int)Math.Round(12 * scale);
        int marginY = (int)Math.Round(12 * scale);
        int dockLeft = (AppSettings.Current.FloatingDockEnabled &&
            string.Equals(AppSettings.Current.DockPosition, nameof(DockPosition.Left), StringComparison.OrdinalIgnoreCase))
            ? (int)Math.Round(96 * scale) : 0;
        int dockTop = (AppSettings.Current.FloatingDockEnabled &&
            string.Equals(AppSettings.Current.DockPosition, nameof(DockPosition.Top), StringComparison.OrdinalIgnoreCase))
            ? (int)Math.Round(96 * scale) : 0;
        int dockRight = (AppSettings.Current.FloatingDockEnabled &&
            string.Equals(AppSettings.Current.DockPosition, nameof(DockPosition.Right), StringComparison.OrdinalIgnoreCase))
            ? (int)Math.Round(96 * scale) : 0;
        int dockBottom = (AppSettings.Current.FloatingDockEnabled &&
            string.Equals(AppSettings.Current.DockPosition, nameof(DockPosition.Bottom), StringComparison.OrdinalIgnoreCase))
            ? (int)Math.Round(104 * scale) : 0;

        minX = areaL + marginX + dockLeft;
        minY = areaT + marginY + dockTop;
        maxX = Math.Max(minX, areaL + areaW - dockRight - widthPx - marginX);
        maxY = Math.Max(minY, areaT + areaH - dockBottom - heightPx - marginY);
    }

    private static bool TryFindFreeSlotInternal(
        int widthPx, int heightPx,
        string? excludeFolderId, string? excludeWidgetKey,
        int preferredX, int preferredY,
        out int outX, out int outY)
    {
        NativeMethods.GetPrimaryDockSafeWorkArea(out int areaL, out int areaT, out int areaW, out int areaH);
        double scale = GetPrimaryDpiScale();

        var (cellW, cellH) = QueryDesktopCellSize(scale);
        var occupied = CollectAllOccupiedRects(scale, excludeFolderId, excludeWidgetKey, areaL, areaT, areaW, areaH);

        GetWorkMargins(scale, areaL, areaT, areaW, areaH, widthPx, heightPx, out int minX, out int minY, out int maxX, out int maxY);

        int gridX = Math.Max(cellW, (int)Math.Round(76 * scale));
        int gridY = Math.Max(cellH, (int)Math.Round(96 * scale));
        int stepX = excludeFolderId is not null ? gridX : Math.Max(48, gridX / 2);
        int stepY = excludeFolderId is not null ? gridY : Math.Max(48, gridY / 2);

        bool IsFree(int x, int y) =>
            x >= minX && x <= maxX && y >= minY && y <= maxY &&
            !IntersectsAny(occupied, x, y, widthPx, heightPx, padPx: -3);

        // When snapping near a user drop or anchor coordinate, pick the closest genuinely collision-free slot
        if (preferredX >= 0 && preferredY >= 0)
        {
            long bestDistSq = long.MaxValue;
            int bestX = -1, bestY = -1;
            for (int x = minX; x <= maxX; x += stepX)
            {
                for (int y = minY; y <= maxY; y += stepY)
                {
                    if (!IsFree(x, y))
                        continue;
                    long dx = x - preferredX;
                    long dy = y - preferredY;
                    long distSq = dx * dx + dy * dy;
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestX = x;
                        bestY = y;
                    }
                }
            }
            if (bestX >= 0)
            {
                outX = bestX;
                outY = bestY;
                return true;
            }
        }

        // Default creation order: align strictly to desktop grid columns downward
        for (int x = minX; x <= maxX; x += gridX)
        {
            for (int y = minY; y <= maxY; y += gridY)
            {
                if (IsFree(x, y))
                {
                    outX = x;
                    outY = y;
                    return true;
                }
            }
        }

        // Finer scan if screen margins leave a valid gap slightly off coarse columns
        for (int x = minX; x <= maxX; x += stepX)
        {
            for (int y = minY; y <= maxY; y += stepY)
            {
                if (IsFree(x, y))
                {
                    outX = x;
                    outY = y;
                    return true;
                }
            }
        }

        outX = -1;
        outY = -1;
        return false;
    }

    private static List<PixelRect> CollectAllOccupiedRects(
        double scale,
        string? excludeFolderId,
        string? excludeWidgetKey,
        int areaL, int areaT, int areaW, int areaH)
    {
        var occupied = new List<PixelRect>();
        CollectDesktopIconRects(occupied, scale, areaL, areaT);
        CollectActiveNasseqRects(occupied, scale, excludeFolderId, excludeWidgetKey, areaL, areaT, areaW, areaH);
        return occupied;
    }

    internal static double GetPrimaryDpiScale()
    {
        nint tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
        double dpi = NativeMethods.GetDpiForWindow(tray);
        return Math.Max(96.0, dpi > 0 ? dpi : 96.0) / 96.0;
    }

    private static (int CellW, int CellH) QueryDesktopCellSize(double scale)
    {
        try
        {
            nint lv = FindDesktopListView();
            if (lv != 0)
            {
                long sp = NativeMethods.SendMessage(lv, LvmGetItemSpacing, 0, 0).ToInt64();
                int cw = (int)(sp & 0xFFFF);
                int ch = (int)((sp >> 16) & 0xFFFF);
                if (cw >= 48 && cw <= 220 && ch >= 48 && ch <= 240)
                    return (cw, ch);
            }
        }
        catch { }

        return ((int)Math.Round(76 * scale), (int)Math.Round(98 * scale));
    }

    private static void CollectDesktopIconRects(List<PixelRect> occupied, double scale, int areaL, int areaT)
    {
        try
        {
            nint listView = FindDesktopListView();
            if (listView == 0 || !NativeMethods.IsWindowVisible(listView))
                return;

            int count = (int)NativeMethods.SendMessage(listView, LvmGetItemCount, 0, 0);
            if (count <= 0 || count > 512)
                return;

            NativeMethods.GetWindowThreadProcessId(listView, out uint pid);
            if (pid == 0)
                return;

            nint hProc = NativeMethods.OpenProcess(ProcessVmOperation | ProcessVmRead, false, pid);
            if (hProc == 0)
                return;

            int rectBytes = Marshal.SizeOf<NativeMethods.RectStruct>();
            int ptBytes = Marshal.SizeOf<NativeMethods.Win32Point>();
            int bufSize = Math.Max(rectBytes, ptBytes);

            nint remoteBuf = 0;
            nint localBuf = Marshal.AllocHGlobal(bufSize);
            try
            {
                remoteBuf = NativeMethods.VirtualAllocEx(hProc, 0, (nuint)bufSize, MemCommit, PageReadWrite);
                if (remoteBuf == 0)
                    return;

                var (cellW, cellH) = QueryDesktopCellSize(scale);

                for (int i = 0; i < count; i++)
                {
                    // Try exact icon+label bounds via LVM_GETITEMRECT (LVIR_BOUNDS = 0)
                    // Note: LVIR_BOUNDS = 0 sits in Left field of RECT passed via LPARAM; default zeroed RECT suffices!
                    nint gotRect = NativeMethods.SendMessage(listView, LvmGetItemRect, (nint)i, remoteBuf);
                    if (gotRect != 0 && NativeMethods.ReadProcessMemory(hProc, remoteBuf, localBuf, (nuint)rectBytes, out _))
                    {
                        var rc = Marshal.PtrToStructure<NativeMethods.RectStruct>(localBuf);
                        if (rc.Right > rc.Left && rc.Bottom > rc.Top)
                        {
                            NativeMethods.MapWindowPoints(listView, 0, ref rc, 2);
                            occupied.Add(new PixelRect(rc.Left - 8, rc.Top - 8, rc.Right + 8, rc.Bottom + 8));
                            continue;
                        }
                    }

                    // Fallback to LVM_GETITEMPOSITION + ClientToScreen
                    nint ok = NativeMethods.SendMessage(listView, LvmGetItemPosition, (nint)i, remoteBuf);
                    if (ok == 0 || !NativeMethods.ReadProcessMemory(hProc, remoteBuf, localBuf, (nuint)ptBytes, out _))
                        continue;

                    var pt = Marshal.PtrToStructure<NativeMethods.Win32Point>(localBuf);
                    NativeMethods.ClientToScreen(listView, ref pt);
                    occupied.Add(new PixelRect(pt.X - 6, pt.Y - 6, pt.X + cellW, pt.Y + cellH));
                }
            }
            finally
            {
                if (remoteBuf != 0)
                    NativeMethods.VirtualFreeEx(hProc, remoteBuf, 0, MemRelease);
                Marshal.FreeHGlobal(localBuf);
                NativeMethods.CloseHandle(hProc);
            }
        }
        catch { }
    }

    private static void CollectActiveNasseqRects(
        List<PixelRect> occupied,
        double scale,
        string? excludeFolderId,
        string? excludeWidgetKey,
        int areaL, int areaT, int areaW, int areaH)
    {
        foreach (SmartFolderConfig f in AppSettings.Current.SmartFolders)
        {
            if (!f.PinnedOnDesktop || string.Equals(f.Id, excludeFolderId, StringComparison.OrdinalIgnoreCase) || f.X < 0 || f.Y < 0)
                continue;
            var (lw, lh) = GetFolderLogicalSize(f.Style);
            occupied.Add(new PixelRect(f.X, f.Y, f.X + (int)Math.Round(lw * scale), f.Y + (int)Math.Round(lh * scale)));
        }

        foreach (var (key, placement) in AppSettings.Current.DesktopWidgets)
        {
            if (!placement.Enabled || string.Equals(key, excludeWidgetKey, StringComparison.OrdinalIgnoreCase)
                || placement.X == int.MinValue || placement.Y == int.MinValue)
                continue;
            if (!Enum.TryParse<Widgets.WidgetId>(key, out var wid))
                continue;
            var (lw, lh) = Widgets.WidgetFactory.GetDesktopLogicalSize(wid);
            occupied.Add(new PixelRect(placement.X, placement.Y, placement.X + (int)Math.Round(lw * scale), placement.Y + (int)Math.Round(lh * scale)));
        }

        var liveDock = Windows.FloatingDockWindow.CurrentDockBounds;
        if (liveDock.Visible)
        {
            int pad = (int)Math.Round(14 * scale);
            occupied.Add(new PixelRect(liveDock.Left - pad, liveDock.Top - pad, liveDock.Right + pad, liveDock.Bottom + pad));
        }
        else if (AppSettings.Current.FloatingDockEnabled)
        {
            int band = (int)Math.Round(96 * scale);
            string dp = AppSettings.Current.DockPosition;
            if (string.Equals(dp, nameof(DockPosition.Top), StringComparison.OrdinalIgnoreCase))
                occupied.Add(new PixelRect(areaL, areaT, areaL + areaW, areaT + band));
            else if (string.Equals(dp, nameof(DockPosition.Left), StringComparison.OrdinalIgnoreCase))
                occupied.Add(new PixelRect(areaL, areaT, areaL + band, areaT + areaH));
            else if (string.Equals(dp, nameof(DockPosition.Right), StringComparison.OrdinalIgnoreCase))
                occupied.Add(new PixelRect(areaL + areaW - band, areaT, areaL + areaW, areaT + areaH));
            else if (string.Equals(dp, nameof(DockPosition.Free), StringComparison.OrdinalIgnoreCase) &&
                     AppSettings.Current.DockFreeX >= 0 && AppSettings.Current.DockFreeY >= 0)
                occupied.Add(new PixelRect(AppSettings.Current.DockFreeX, AppSettings.Current.DockFreeY,
                    AppSettings.Current.DockFreeX + (int)Math.Round(560 * scale),
                    AppSettings.Current.DockFreeY + band));
            else
                occupied.Add(new PixelRect(areaL, areaT + areaH - band, areaL + areaW, areaT + areaH));
        }
    }

    internal static (int W, int H) GetFolderLogicalSize(FolderStyleKind style) => style switch
    {
        FolderStyleKind.NeonOrb => (124, 124),
        FolderStyleKind.MinimalStrip => (288, 60),
        FolderStyleKind.GlassCard => (240, 120),
        _ => (152, 184) // AppleGrid: 2x2 Windows desktop cell block
    };

    private static nint FindDesktopListView()
    {
        nint lv = 0;
        nint progman = NativeMethods.FindWindow("Progman", null);
        if (progman != 0)
        {
            var cls = new System.Text.StringBuilder(64);
            NativeMethods.EnumChildWindows(progman, (child, _) =>
            {
                cls.Clear();
                NativeMethods.GetClassName(child, cls, cls.Capacity);
                if (cls.ToString() == "SysListView32")
                {
                    lv = child;
                    return false;
                }
                return true;
            }, 0);
        }

        if (lv != 0)
            return lv;

        var clsTop = new System.Text.StringBuilder(64);
        var clsChild = new System.Text.StringBuilder(64);
        NativeMethods.EnumWindows((win, _) =>
        {
            clsTop.Clear();
            NativeMethods.GetClassName(win, clsTop, clsTop.Capacity);
            if (clsTop.ToString() == "WorkerW")
            {
                NativeMethods.EnumChildWindows(win, (child, _) =>
                {
                    clsChild.Clear();
                    NativeMethods.GetClassName(child, clsChild, clsChild.Capacity);
                    if (clsChild.ToString() == "SysListView32")
                    {
                        lv = child;
                        return false;
                    }
                    return true;
                }, 0);
            }
            return lv == 0;
        }, 0);

        return lv;
    }
}
