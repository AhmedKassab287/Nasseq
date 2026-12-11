using System;
using System.Collections.Generic;
using WinUI.Windows;

namespace WinUI.Core;

/// <summary>
/// Manages floating Smart Glass Folders on the Windows desktop.
/// </summary>
internal sealed class SmartFolderManager
{
    private readonly Dictionary<string, FolderStackWindow> _windows = [];

    public event Action? FoldersChanged;
    public event Action? NoSpaceForFolderRequested;

    public void RestoreFromSettings()
    {
        int slot = 0;
        foreach (SmartFolderConfig cfg in AppSettings.Current.SmartFolders)
        {
            if (cfg.PinnedOnDesktop)
            {
                if (_windows.Count >= DesktopIconGridService.MaxPinnedFolders || !TryVerifyOrRelocateSlot(cfg))
                {
                    cfg.PinnedOnDesktop = false;
                    AppSettings.Save();
                    continue;
                }
                ShowFolder(cfg, slot++);
            }
        }
    }

    public bool SetFolderPinned(string folderId, bool pinned)
    {
        SmartFolderConfig? cfg = AppSettings.Current.SmartFolders.Find(f => f.Id == folderId);
        if (cfg is null)
            return false;

        if (pinned)
        {
            if (!_windows.ContainsKey(folderId))
            {
                if (_windows.Count >= DesktopIconGridService.MaxPinnedFolders || !TryVerifyOrRelocateSlot(cfg))
                {
                    cfg.PinnedOnDesktop = false;
                    AppSettings.Save();
                    NoSpaceForFolderRequested?.Invoke();
                    FoldersChanged?.Invoke();
                    return false;
                }
            }
            cfg.PinnedOnDesktop = true;
            AppSettings.Save();
            ShowFolder(cfg, _windows.Count);
        }
        else
        {
            cfg.PinnedOnDesktop = false;
            AppSettings.Save();
            RemoveFolderWindow(folderId);
        }

        FoldersChanged?.Invoke();
        return true;
    }

    public void MoveFolderToPixel(string folderId, int x, int y)
    {
        SmartFolderConfig? cfg = AppSettings.Current.SmartFolders.Find(f => f.Id == folderId);
        if (cfg is null) return;
        cfg.X = x;
        cfg.Y = y;
        cfg.PinnedOnDesktop = true;
        AppSettings.Save();

        if (_windows.TryGetValue(folderId, out var win))
            win.MoveToExact(x, y);
        else
            ShowFolder(cfg, _windows.Count);
        FoldersChanged?.Invoke();
    }

    /// <summary>
    /// Creates a new Smart Glass Folder in the next free desktop 2x2 grid slot and immediately
    /// opens an inline rename box with its default Windows-style name selected so the user can name it right away.
    /// </summary>
    public bool CreateQuickFolderAndRename()
    {
        string baseName = Loc.Shared.IsArabic ? "مجلد جديد" : "New Folder";
        string name = baseName;
        int suffix = 2;
        while (AppSettings.Current.SmartFolders.Exists(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)))
            name = $"{baseName} ({suffix++})";

        var newCfg = new SmartFolderConfig
        {
            Name = name,
            Style = FolderStyleKind.AppleGrid,
            AccentHex = "#38BDF8",
            PinnedOnDesktop = true
        };
        AppSettings.Current.SmartFolders.Add(newCfg);

        if (_windows.Count >= DesktopIconGridService.MaxPinnedFolders || !TryVerifyOrRelocateSlot(newCfg))
        {
            AppSettings.Current.SmartFolders.Remove(newCfg);
            AppSettings.Save();
            NoSpaceForFolderRequested?.Invoke();
            return false;
        }

        AppSettings.Save();
        ShowFolder(newCfg, _windows.Count);
        FoldersChanged?.Invoke();

        if (_windows.TryGetValue(newCfg.Id, out var win))
            win.BeginInlineRename();

        return true;
    }

    private static bool TryVerifyOrRelocateSlot(SmartFolderConfig cfg)
    {
        double scale = DesktopIconGridService.GetPrimaryDpiScale();
        var (lw, lh) = DesktopIconGridService.GetFolderLogicalSize(cfg.Style);
        int pw = (int)Math.Round(lw * scale);
        int ph = (int)Math.Round(lh * scale);

        if (cfg.X >= 0 && cfg.Y >= 0 &&
            !DesktopIconGridService.HasDesktopCollision(cfg.X, cfg.Y, pw, ph, excludeFolderId: cfg.Id))
        {
            return true;
        }

        if (DesktopIconGridService.TryFindFreeFolderSlot(pw, ph, out int nx, out int ny, excludeFolderId: cfg.Id, cfg.X, cfg.Y))
        {
            cfg.X = nx;
            cfg.Y = ny;
            return true;
        }
        return false;
    }

    public void RefreshFolder(string folderId)
    {
        if (_windows.TryGetValue(folderId, out var win))
            win.RefreshVisual();
    }

    public void RelocateAllIfColliding()
    {
        foreach (var win in _windows.Values)
            win.RelocateIfColliding();
    }

    public void AlignAllFolders(FolderAnchorEdge edge)
    {
        // Reset coordinates before packing along chosen edge so folders pack sequentially without overlapping each other
        foreach (var win in _windows.Values)
        {
            SmartFolderConfig? cfg = AppSettings.Current.SmartFolders.Find(f => f.Id == win.FolderId);
            if (cfg is not null) { cfg.X = -1; cfg.Y = -1; }
        }
        foreach (var win in _windows.Values)
            win.MoveToEdge(edge);
        FoldersChanged?.Invoke();
    }

    public void DeleteFolder(string folderId)
    {
        RemoveFolderWindow(folderId);
        AppSettings.Current.SmartFolders.RemoveAll(f => f.Id == folderId);
        AppSettings.Save();
        FoldersChanged?.Invoke();
    }

    public void CloseAll()
    {
        foreach (var w in _windows.Values)
            w.DisposeWindow();
        _windows.Clear();
    }

    private void ShowFolder(SmartFolderConfig cfg, int slot)
    {
        if (_windows.ContainsKey(cfg.Id))
            return;

        var win = new FolderStackWindow(cfg);
        win.RemoveRequested += id => SetFolderPinned(id, false);
        win.ItemsModified += _ => FoldersChanged?.Invoke();
        _windows[cfg.Id] = win;
        win.ShowAtSavedOrDefault(slot);
    }

    private void RemoveFolderWindow(string id)
    {
        if (_windows.Remove(id, out var win))
            win.DisposeWindow();
    }
}
