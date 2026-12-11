using System;
using System.Collections.Generic;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinUI.Core;
using WinUI.Theming;
using WinUI.Widgets;

namespace WinUI.Controls;

/// <summary>
/// High-performance, 120fps visual Desktop Grid Layout Designer ("ساحة تصميم سطح المكتب"):
/// - Pre-caches desktop icon & Nasseq occupancy once per Rebuild (zero Win32/IPC calls during mouse move)
/// - Reuses frozen SolidColorBrushes & updates only changed hover cells
/// - Mouse cursor stays free/empty until press-and-hold/drag, then drops and clears immediately on release.
/// </summary>
internal sealed class DesktopGridDesignerControl : Grid
{
    internal sealed record SelectableItem(
        bool IsFolder,
        WidgetId WidgetId,
        string? FolderId,
        string Title,
        string Glyph,
        int PixelW,
        int PixelH);

    // Pre-allocated brushes (zero GC pressure on hover frames)
    private static readonly SolidColorBrush FreeBgBrush = new(Color.FromArgb(22, 34, 197, 94));
    private static readonly SolidColorBrush FreeBorderBrush = new(Color.FromArgb(50, 74, 222, 128));
    private static readonly SolidColorBrush BusyBgBrush = new(Color.FromArgb(62, 239, 68, 68));
    private static readonly SolidColorBrush BusyBorderBrush = new(Color.FromArgb(115, 248, 113, 113));
    private static readonly SolidColorBrush HoverOkBgBrush = new(Color.FromArgb(135, 34, 197, 94));
    private static readonly SolidColorBrush HoverBadBgBrush = new(Color.FromArgb(145, 239, 68, 68));
    private static readonly SolidColorBrush PreviewOkFill = new(Color.FromArgb(135, 34, 197, 94));
    private static readonly SolidColorBrush PreviewOkEdge = new(Color.FromArgb(250, 74, 222, 128));
    private static readonly SolidColorBrush PreviewBadFill = new(Color.FromArgb(145, 239, 68, 68));
    private static readonly SolidColorBrush PreviewBadEdge = new(Color.FromArgb(250, 248, 113, 113));
    private static readonly SolidColorBrush WhiteTextBrush = new(Colors.White);
    private static readonly SolidColorBrush FolderFillBrush = new(Color.FromArgb(95, 56, 189, 248));
    private static readonly SolidColorBrush FolderDragFillBrush = new(Color.FromArgb(155, 56, 189, 248));
    private static readonly SolidColorBrush FolderEdgeBrush = new(Color.FromArgb(210, 56, 189, 248));
    private static readonly SolidColorBrush WidgetFillBrush = new(Color.FromArgb(95, 168, 85, 247));
    private static readonly SolidColorBrush WidgetDragFillBrush = new(Color.FromArgb(155, 168, 85, 247));
    private static readonly SolidColorBrush WidgetEdgeBrush = new(Color.FromArgb(210, 168, 85, 247));

    private readonly StackPanel _paletteRow1 = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    private readonly StackPanel _paletteRow2 = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    private readonly ScrollViewer _paletteScroller;
    private readonly TextBlock _hintLabel;
    private readonly Grid _canvasHost;
    private readonly Grid _cellsLayer = new();
    private readonly Canvas _overlayCanvas = new();
    private readonly Border _hoverPreviewBox;
    private readonly TextBlock _hoverPreviewText;

    private readonly GlassPillButton _lockBtn;
    private readonly TextBlock _lockTxt;
    private readonly GlassPillButton _arrangeBtn;
    private readonly TextBlock _arrangeTxt;
    private readonly GlassPillButton _refreshBtn;
    private readonly TextBlock _refreshTxt;

    private readonly DispatcherQueueTimer _holdTimer;

    private DesktopIconGridService.DesktopGridSnapshot _snap;
    private List<DesktopIconGridService.PixelRect> _dragOccupied = [];
    private Border[,] _cellGrid = new Border[0, 0];
    private bool[,] _cellBusy = new bool[0, 0];

    private readonly List<SelectableItem> _items = [];
    private readonly Dictionary<SelectableItem, (Border Chip, TextBlock Txt, FontIcon Icon)> _chipControls = [];

    private SelectableItem? _pendingCandidate;
    private SelectableItem? _activeDrag;
    private global::Windows.Foundation.Point _pressPt;
    private int _hoverCol = -1;
    private int _hoverRow = -1;
    private int _hoverPx = -1;
    private int _hoverPy = -1;
    private int _hoverSpanC;
    private int _hoverSpanR;
    private bool _hoverValid;

    public event Action<WidgetId, int, int>? PlaceWidgetRequested;
    public event Action<string, int, int>? PlaceFolderRequested;
    public event Action? LockToggled;
    public event Action? AutoArrangeRequested;

    public DesktopGridDesignerControl()
    {
        RowSpacing = 10;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _holdTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _holdTimer.Interval = TimeSpan.FromMilliseconds(125);
        _holdTimer.IsRepeating = false;
        _holdTimer.Tick += (_, _) =>
        {
            if (_pendingCandidate is not null && _activeDrag is null)
                ActivateDrag(_pendingCandidate);
        };

        _lockTxt = MakeBtnLabel(GetLockLabel(), 12);
        _lockBtn = new GlassPillButton(_lockTxt, Loc.Shared.LockWidgetsToggle, 12, new Thickness(14, 0, 14, 0), height: 38);
        _lockBtn.Clicked += () => LockToggled?.Invoke();

        _arrangeTxt = MakeBtnLabel(Loc.Shared.IsArabic ? "ترتيب كل العناصر تلقائياً" : "Auto-Arrange All", 12);
        _arrangeBtn = new GlassPillButton(_arrangeTxt, Loc.Shared.SetupDesktopBtn, 12, new Thickness(14, 0, 14, 0), height: 38);
        _arrangeBtn.Clicked += () => AutoArrangeRequested?.Invoke();

        _refreshTxt = MakeBtnLabel(Loc.Shared.IsArabic ? "تحديث الشبكة" : "Refresh Grid", 12);
        _refreshBtn = new GlassPillButton(_refreshTxt, "Refresh", 12, new Thickness(14, 0, 14, 0), height: 38);
        _refreshBtn.Clicked += Rebuild;

        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        toolbar.Children.Add(_lockBtn);
        toolbar.Children.Add(_arrangeBtn);
        toolbar.Children.Add(_refreshBtn);
        SetRow(toolbar, 0);
        Children.Add(toolbar);

        var paletteStack = new StackPanel { Spacing = 7 };
        paletteStack.Children.Add(_paletteRow1);
        paletteStack.Children.Add(_paletteRow2);
        _paletteScroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = paletteStack
        };
        SetRow(_paletteScroller, 1);
        Children.Add(_paletteScroller);

        _hintLabel = new TextBlock
        {
            FontFamily = AppFonts.Ui,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        };
        SetRow(_hintLabel, 2);
        Children.Add(_hintLabel);

        _hoverPreviewText = new TextBlock
        {
            FontFamily = AppFonts.Ui,
            FontSize = 11.5,
            Foreground = WhiteTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _hoverPreviewBox = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(2),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
            Child = _hoverPreviewText
        };

        _canvasHost = new Grid
        {
            Height = 330,
            FlowDirection = FlowDirection.LeftToRight,
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(6),
            Children = { _cellsLayer, _overlayCanvas }
        };
        _canvasHost.SizeChanged += (_, _) =>
        {
            double ow = _overlayCanvas.ActualWidth;
            double oh = _overlayCanvas.ActualHeight;
            if (ow > 0 && oh > 0)
                _overlayCanvas.Clip = new RectangleGeometry { Rect = new global::Windows.Foundation.Rect(0, 0, ow, oh) };
            RenderOverlayBlocks();
        };
        _canvasHost.PointerMoved += OnCanvasPointerMoved;
        _canvasHost.PointerReleased += OnCanvasPointerReleased;
        _canvasHost.PointerCaptureLost += (_, _) => CancelDrag();
        _canvasHost.PointerCanceled += (_, _) => CancelDrag();
        SetRow(_canvasHost, 3);
        Children.Add(_canvasHost);

        _snap = DesktopIconGridService.GetGridSnapshot();
        Rebuild();
    }

    public void Rebuild()
    {
        _holdTimer.Stop();
        _pendingCandidate = null;
        _activeDrag = null;
        _hoverCol = -1;
        _hoverRow = -1;
        _hoverPx = -1;
        _hoverPy = -1;
        _hoverSpanC = 0;
        _hoverSpanR = 0;
        _hoverPreviewBox.Visibility = Visibility.Collapsed;

        _snap = DesktopIconGridService.GetGridSnapshot();
        BuildItemsCatalog();
        BuildPaletteChips();
        BuildGridCellsIfNeeded();
        RecomputeBaseOccupancyCache(exFolder: null, exWid: null);
        RenderOverlayBlocks();
        ApplyTheme(ThemeManager.Shared.Current);
    }

    public void ApplyTheme(GlassTheme theme)
    {
        _lockTxt.Text = GetLockLabel();
        _lockTxt.FontFamily = AppFonts.Ui;
        _arrangeTxt.Text = Loc.Shared.IsArabic ? "ترتيب كل العناصر تلقائياً" : "Auto-Arrange All";
        _arrangeTxt.FontFamily = AppFonts.Ui;
        _refreshTxt.Text = Loc.Shared.IsArabic ? "تحديث الشبكة" : "Refresh Grid";
        _refreshTxt.FontFamily = AppFonts.Ui;

        bool locked = AppSettings.Current.WidgetsLocked;
        _lockBtn.SetAppearance(locked ? theme.PillBrush : theme.AccentGlowBrush, locked ? theme.GlassBorderBrush : theme.AccentBorderBrush);
        _lockTxt.Foreground = locked ? theme.TextPrimaryBrush : theme.AccentBrush;

        _arrangeBtn.SetAppearance(theme.AccentGlowBrush, theme.AccentBorderBrush);
        _arrangeTxt.Foreground = theme.AccentBrush;

        _refreshBtn.SetAppearance(theme.PillBrush, theme.GlassBorderBrush);
        _refreshTxt.Foreground = theme.TextPrimaryBrush;

        _canvasHost.Background = theme.CardElevatedBrush;
        _canvasHost.BorderBrush = theme.GlassBorderBrush;
        _hintLabel.Foreground = theme.TextSecondaryBrush;
        UpdateHintText();
        RefreshChipColors(theme);
    }

    private void RefreshChipColors(GlassTheme theme)
    {
        foreach (var (item, (chip, txt, ico)) in _chipControls)
        {
            bool isDragging = ReferenceEquals(item, _activeDrag);
            bool isOnDesktop = IsItemOnDesktop(item);
            chip.Background = isDragging ? theme.AccentBrush : (isOnDesktop ? theme.AccentGlowBrush : theme.PillBrush);
            chip.BorderBrush = isDragging || isOnDesktop ? theme.AccentBorderBrush : theme.GlassBorderBrush;
            Brush fg = isDragging ? theme.WhiteBrush : (isOnDesktop ? theme.AccentBrush : theme.TextPrimaryBrush);
            txt.Foreground = fg;
            ico.Foreground = fg;
        }
    }

    private void BeginCandidatePress(SelectableItem item, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        e.Handled = true;
        _pendingCandidate = item;
        _activeDrag = null;
        _pressPt = e.GetCurrentPoint(this).Position;
        _canvasHost.CapturePointer(e.Pointer);
        _holdTimer.Stop();
        _holdTimer.Start();
    }

    private void ActivateDrag(SelectableItem item)
    {
        _activeDrag = item;
        _hoverCol = -1;
        _hoverRow = -1;
        _hoverPx = -1;
        _hoverPy = -1;
        _hoverSpanC = 0;
        _hoverSpanR = 0;

        string? exFolder = item.IsFolder ? item.FolderId : null;
        string? exWid = item.IsFolder ? null : item.WidgetId.ToString();
        RecomputeBaseOccupancyCache(exFolder, exWid);

        RefreshChipColors(ThemeManager.Shared.Current);
        UpdateHintText();
    }

    private void RecomputeBaseOccupancyCache(string? exFolder, string? exWid)
    {
        _dragOccupied = DesktopIconGridService.GetOccupiedRectsFromSnapshot(_snap, exFolder, exWid);
        int cellW = _snap.CellW;
        int cellH = _snap.CellH;
        int checkW = Math.Max(16, cellW / 2);
        int checkH = Math.Max(16, cellH / 2);

        for (int c = 0; c < _snap.Cols; c++)
        {
            int px = _snap.MinX + c * cellW + cellW / 4;
            for (int r = 0; r < _snap.Rows; r++)
            {
                int py = _snap.MinY + r * cellH + cellH / 4;
                bool busy = DesktopIconGridService.IntersectsAny(_dragOccupied, px, py, checkW, checkH, padPx: 2);
                _cellBusy[c, r] = busy;
                Border cell = _cellGrid[c, r];
                cell.Background = busy ? BusyBgBrush : FreeBgBrush;
                cell.BorderBrush = busy ? BusyBorderBrush : FreeBorderBrush;
            }
        }
    }

    private void OnCanvasPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var ptInfo = e.GetCurrentPoint(_cellsLayer);

        if (_pendingCandidate is not null && _activeDrag is null)
        {
            if (!ptInfo.Properties.IsLeftButtonPressed)
            {
                CancelDrag();
                return;
            }
            var curRoot = e.GetCurrentPoint(this).Position;
            if (Math.Abs(curRoot.X - _pressPt.X) >= 5 || Math.Abs(curRoot.Y - _pressPt.Y) >= 5)
            {
                _holdTimer.Stop();
                ActivateDrag(_pendingCandidate);
            }
            else
            {
                return;
            }
        }

        if (_activeDrag is null)
            return;

        if (!ptInfo.Properties.IsLeftButtonPressed)
        {
            CancelDrag();
            return;
        }

        double actualW = _cellsLayer.ActualWidth;
        double actualH = _cellsLayer.ActualHeight;
        if (actualW <= 0 || actualH <= 0)
            return;

        var hostPt = e.GetCurrentPoint(_canvasHost).Position;
        if (hostPt.X < 0 || hostPt.X > _canvasHost.ActualWidth ||
            hostPt.Y < 0 || hostPt.Y > _canvasHost.ActualHeight)
        {
            ClearHoverRectOnly();
            return;
        }

        var pt = ptInfo.Position;
        double clampedX = Math.Clamp(pt.X, 0, Math.Max(0, actualW - 0.1));
        double clampedY = Math.Clamp(pt.Y, 0, Math.Max(0, actualH - 0.1));

        double cw = actualW / _snap.Cols;
        double ch = actualH / _snap.Rows;
        int col = Math.Clamp((int)(clampedX / cw), 0, _snap.Cols - 1);
        int row = Math.Clamp((int)(clampedY / ch), 0, _snap.Rows - 1);

        ResolvePlacementPixels(col, row, _activeDrag.PixelW, _activeDrag.PixelH, out int px, out int py, out bool insideBounds);
        if (px == _hoverPx && py == _hoverPy && _hoverCol >= 0)
            return;

        // Pure in-memory PixelRect loop (0 Win32 calls!); -3px tolerance lets adjacent grid-aligned folders sit side-by-side.
        bool collides = DesktopIconGridService.IntersectsAny(_dragOccupied, px, py, _activeDrag.PixelW, _activeDrag.PixelH, padPx: -3);
        bool valid = insideBounds && !collides;

        int startC = Math.Clamp((px - _snap.MinX) / Math.Max(1, _snap.CellW), 0, _snap.Cols - 1);
        int endC = Math.Clamp((int)Math.Ceiling((px + _activeDrag.PixelW - _snap.MinX) / (double)Math.Max(1, _snap.CellW)), startC + 1, _snap.Cols);
        int startR = Math.Clamp((py - _snap.MinY) / Math.Max(1, _snap.CellH), 0, _snap.Rows - 1);
        int endR = Math.Clamp((int)Math.Ceiling((py + _activeDrag.PixelH - _snap.MinY) / (double)Math.Max(1, _snap.CellH)), startR + 1, _snap.Rows);
        int spanCols = endC - startC;
        int spanRows = endR - startR;

        GetUsableCanvasSpan(out double spanW, out double spanH, out _, out _);
        double scaleX = actualW / spanW;
        double scaleY = actualH / spanH;

        double boxW = Math.Max(24, _activeDrag.PixelW * scaleX);
        double boxH = Math.Max(20, _activeDrag.PixelH * scaleY);
        _hoverPreviewBox.Width = boxW;
        _hoverPreviewBox.Height = boxH;
        Canvas.SetLeft(_hoverPreviewBox, Math.Clamp((px - _snap.MinX) * scaleX, 0, Math.Max(0, actualW - boxW)));
        Canvas.SetTop(_hoverPreviewBox, Math.Clamp((py - _snap.MinY) * scaleY, 0, Math.Max(0, actualH - boxH)));

        _hoverPreviewBox.Background = valid ? PreviewOkFill : PreviewBadFill;
        _hoverPreviewBox.BorderBrush = valid ? PreviewOkEdge : PreviewBadEdge;
        _hoverPreviewText.Text = valid
            ? $"{_activeDrag.Title} ({spanCols}×{spanRows})"
            : (Loc.Shared.IsArabic ? "محجوز" : "Blocked");
        _hoverPreviewBox.Visibility = Visibility.Visible;

        // Incremental cell repaint: ONLY update cells in previous hover or new hover!
        RestoreCellsRect(_hoverCol, _hoverRow, _hoverSpanC, _hoverSpanR);
        _hoverCol = startC;
        _hoverRow = startR;
        _hoverPx = px;
        _hoverPy = py;
        _hoverSpanC = spanCols;
        _hoverSpanR = spanRows;
        _hoverValid = valid;
        PaintHoverCellsRect(startC, startR, spanCols, spanRows, valid);
    }

    private void OnCanvasPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        SelectableItem? dropped = _activeDrag;
        bool validDrop = dropped is not null && _hoverValid && _hoverPx >= 0 && _hoverPy >= 0;
        int dropPx = _hoverPx;
        int dropPy = _hoverPy;

        try { _canvasHost.ReleasePointerCapture(e.Pointer); } catch { }
        CancelDrag();

        if (validDrop && dropped is not null)
        {
            if (dropped.IsFolder && dropped.FolderId is not null)
                PlaceFolderRequested?.Invoke(dropped.FolderId, dropPx, dropPy);
            else
                PlaceWidgetRequested?.Invoke(dropped.WidgetId, dropPx, dropPy);

            SoundService.PlayDroplet();
        }
    }

    private void CancelDrag()
    {
        bool hadDrag = _activeDrag is not null || _hoverCol >= 0;
        _holdTimer.Stop();
        _pendingCandidate = null;
        _activeDrag = null;
        ClearHoverRectOnly();
        if (hadDrag)
        {
            RecomputeBaseOccupancyCache(null, null);
            RefreshChipColors(ThemeManager.Shared.Current);
            UpdateHintText();
        }
    }

    private void ClearHoverRectOnly()
    {
        if (_hoverCol >= 0)
            RestoreCellsRect(_hoverCol, _hoverRow, _hoverSpanC, _hoverSpanR);
        _hoverCol = -1;
        _hoverRow = -1;
        _hoverPx = -1;
        _hoverPy = -1;
        _hoverSpanC = 0;
        _hoverSpanR = 0;
        _hoverValid = false;
        _hoverPreviewBox.Visibility = Visibility.Collapsed;
    }

    private void GetUsableCanvasSpan(out double spanW, out double spanH, out int maxScreenX, out int maxScreenY)
    {
        int edgePad = (int)Math.Round(10 * _snap.Scale);
        maxScreenX = _snap.AreaL + _snap.AreaW - edgePad;
        maxScreenY = _snap.AreaT + _snap.AreaH - edgePad;
        spanW = Math.Max(Math.Max(1, _snap.Cols * _snap.CellW), maxScreenX - _snap.MinX);
        spanH = Math.Max(Math.Max(1, _snap.Rows * _snap.CellH), maxScreenY - _snap.MinY);
    }

    private void ResolvePlacementPixels(
        int col, int row, int pixelW, int pixelH,
        out int px, out int py, out bool insideBounds)
    {
        GetUsableCanvasSpan(out _, out _, out int maxScreenX, out int maxScreenY);
        int rawPx = _snap.MinX + col * _snap.CellW;
        int rawPy = _snap.MinY + row * _snap.CellH;

        px = col == 0 ? _snap.MinX : Math.Min(rawPx, Math.Max(_snap.MinX, maxScreenX - pixelW));
        py = row == 0 ? _snap.MinY : Math.Min(rawPy, Math.Max(_snap.MinY, maxScreenY - pixelH));

        insideBounds = px >= _snap.MinX &&
                       py >= _snap.MinY &&
                       px + pixelW <= maxScreenX &&
                       py + pixelH <= maxScreenY;
    }

    private void RestoreCellsRect(int startC, int startR, int spanC, int spanR)
    {
        if (startC < 0 || startR < 0) return;
        int endC = Math.Min(_snap.Cols, startC + spanC);
        int endR = Math.Min(_snap.Rows, startR + spanR);
        for (int c = Math.Max(0, startC); c < endC; c++)
        {
            for (int r = Math.Max(0, startR); r < endR; r++)
            {
                bool busy = _cellBusy[c, r];
                Border cell = _cellGrid[c, r];
                cell.Background = busy ? BusyBgBrush : FreeBgBrush;
                cell.BorderBrush = busy ? BusyBorderBrush : FreeBorderBrush;
            }
        }
    }

    private void PaintHoverCellsRect(int startC, int startR, int spanC, int spanR, bool valid)
    {
        int endC = Math.Min(_snap.Cols, startC + spanC);
        int endR = Math.Min(_snap.Rows, startR + spanR);
        SolidColorBrush bg = valid ? HoverOkBgBrush : HoverBadBgBrush;
        SolidColorBrush bd = valid ? FreeBorderBrush : BusyBorderBrush;
        for (int c = Math.Max(0, startC); c < endC; c++)
        {
            for (int r = Math.Max(0, startR); r < endR; r++)
            {
                Border cell = _cellGrid[c, r];
                cell.Background = bg;
                cell.BorderBrush = bd;
            }
        }
    }

    private void BuildItemsCatalog()
    {
        _items.Clear();

        foreach (SmartFolderConfig f in AppSettings.Current.SmartFolders)
        {
            var (lw, lh) = DesktopIconGridService.GetFolderLogicalSize(f.Style);
            _items.Add(new SelectableItem(
                IsFolder: true,
                WidgetId: WidgetId.Clock,
                FolderId: f.Id,
                Title: f.Name,
                Glyph: "\uE8B7",
                PixelW: (int)Math.Round(lw * _snap.Scale),
                PixelH: (int)Math.Round(lh * _snap.Scale)));
        }

        foreach (WidgetId wid in WidgetFactory.AllWidgets)
        {
            var (lw, lh) = WidgetFactory.GetDesktopLogicalSize(wid);
            _items.Add(new SelectableItem(
                IsFolder: false,
                WidgetId: wid,
                FolderId: null,
                Title: WidgetFactory.GetLocalizedName(wid),
                Glyph: GetWidgetGlyph(wid),
                PixelW: (int)Math.Round(lw * _snap.Scale),
                PixelH: (int)Math.Round(lh * _snap.Scale)));
        }
    }

    private void BuildPaletteChips()
    {
        _paletteRow1.Children.Clear();
        _paletteRow2.Children.Clear();
        _chipControls.Clear();

        int half = (_items.Count + 1) / 2;
        for (int i = 0; i < _items.Count; i++)
        {
            SelectableItem item = _items[i];
            var icon = new FontIcon
            {
                FontFamily = new FontFamily("Segoe Fluent Icons"),
                Glyph = item.Glyph,
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center
            };
            var lbl = new TextBlock
            {
                Text = item.Title,
                FontFamily = AppFonts.Ui,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            row.Children.Add(icon);
            row.Children.Add(lbl);

            var chip = new Border
            {
                CornerRadius = new CornerRadius(11),
                BorderThickness = new Thickness(1.35),
                Padding = new Thickness(12, 0, 12, 0),
                Height = 36,
                Child = row
            };
            ToolTipService.SetToolTip(chip, Loc.Shared.IsArabic
                ? $"{item.Title} — اضغط مطوّلاً واسحب للشبكة"
                : $"{item.Title} — Press & hold to drag onto grid");
            MotionHelper.AttachLiquidHover(chip, 1.04f, -1f);
            chip.PointerPressed += (_, e) => BeginCandidatePress(item, e);

            _chipControls[item] = (chip, lbl, icon);
            if (i < half) _paletteRow1.Children.Add(chip);
            else _paletteRow2.Children.Add(chip);
        }
    }

    private void BuildGridCellsIfNeeded()
    {
        if (_cellGrid.GetLength(0) == _snap.Cols && _cellGrid.GetLength(1) == _snap.Rows)
            return;

        _cellsLayer.Children.Clear();
        _cellsLayer.ColumnDefinitions.Clear();
        _cellsLayer.RowDefinitions.Clear();
        _cellGrid = new Border[_snap.Cols, _snap.Rows];
        _cellBusy = new bool[_snap.Cols, _snap.Rows];

        for (int c = 0; c < _snap.Cols; c++)
            _cellsLayer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int r = 0; r < _snap.Rows; r++)
            _cellsLayer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        for (int c = 0; c < _snap.Cols; c++)
        {
            for (int r = 0; r < _snap.Rows; r++)
            {
                var cell = new Border
                {
                    Margin = new Thickness(1.5),
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1)
                };
                Grid.SetColumn(cell, c);
                Grid.SetRow(cell, r);
                _cellsLayer.Children.Add(cell);
                _cellGrid[c, r] = cell;
            }
        }
    }

    private void RenderOverlayBlocks()
    {
        _overlayCanvas.Children.Clear();
        double w = _cellsLayer.ActualWidth;
        double h = _cellsLayer.ActualHeight;
        if (w <= 20 || h <= 20)
            return;

        GetUsableCanvasSpan(out double spanW, out double spanH, out _, out _);
        double scaleX = w / spanW;
        double scaleY = h / spanH;
        GlassTheme theme = ThemeManager.Shared.Current;

        if (_snap.DockRect is { } dr)
        {
            var dockBox = CreateCanvasBlock(
                (dr.Left - _snap.MinX) * scaleX,
                (dr.Top - _snap.MinY) * scaleY,
                Math.Max(22, (dr.Right - dr.Left) * scaleX),
                Math.Max(16, (dr.Bottom - dr.Top) * scaleY),
                Loc.Shared.IsArabic ? "الشريط" : "Dock",
                theme.AccentGlowBrush,
                theme.AccentBorderBrush,
                theme.AccentBrush,
                clickable: false);
            _overlayCanvas.Children.Add(dockBox);
        }

        foreach (SmartFolderConfig f in AppSettings.Current.SmartFolders)
        {
            if (!f.PinnedOnDesktop || f.X < 0 || f.Y < 0) continue;
            var (lw, lh) = DesktopIconGridService.GetFolderLogicalSize(f.Style);
            int pw = (int)Math.Round(lw * _snap.Scale);
            int ph = (int)Math.Round(lh * _snap.Scale);
            SelectableItem? match = _items.Find(x => x.IsFolder && x.FolderId == f.Id);
            bool isDrag = match is not null && ReferenceEquals(match, _activeDrag);

            var block = CreateCanvasBlock(
                (f.X - _snap.MinX) * scaleX,
                (f.Y - _snap.MinY) * scaleY,
                Math.Max(28, pw * scaleX),
                Math.Max(24, ph * scaleY),
                f.Name,
                isDrag ? FolderDragFillBrush : FolderFillBrush,
                isDrag ? WhiteTextBrush : FolderEdgeBrush,
                WhiteTextBrush,
                clickable: true);
            if (match is not null)
                block.PointerPressed += (_, e) => BeginCandidatePress(match, e);
            _overlayCanvas.Children.Add(block);
        }

        foreach (WidgetId wid in WidgetFactory.AllWidgets)
        {
            if (!AppSettings.Current.DesktopWidgets.TryGetValue(wid.ToString(), out var pl) ||
                !pl.Enabled || pl.X == int.MinValue || pl.Y == int.MinValue)
                continue;
            var (lw, lh) = WidgetFactory.GetDesktopLogicalSize(wid);
            int pw = (int)Math.Round(lw * _snap.Scale);
            int ph = (int)Math.Round(lh * _snap.Scale);
            SelectableItem? match = _items.Find(x => !x.IsFolder && x.WidgetId == wid);
            bool isDrag = match is not null && ReferenceEquals(match, _activeDrag);

            var block = CreateCanvasBlock(
                (pl.X - _snap.MinX) * scaleX,
                (pl.Y - _snap.MinY) * scaleY,
                Math.Max(32, pw * scaleX),
                Math.Max(24, ph * scaleY),
                WidgetFactory.GetLocalizedName(wid),
                isDrag ? WidgetDragFillBrush : WidgetFillBrush,
                isDrag ? WhiteTextBrush : WidgetEdgeBrush,
                WhiteTextBrush,
                clickable: true);
            if (match is not null)
                block.PointerPressed += (_, e) => BeginCandidatePress(match, e);
            _overlayCanvas.Children.Add(block);
        }

        _overlayCanvas.Children.Add(_hoverPreviewBox);
    }

    private static Border CreateCanvasBlock(
        double x, double y, double w, double h, string label,
        Brush bg, Brush border, Brush fg, bool clickable)
    {
        var b = new Border
        {
            Width = w,
            Height = h,
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1.25),
            Background = bg,
            BorderBrush = border,
            Padding = new Thickness(5, 3, 5, 3),
            IsHitTestVisible = clickable,
            Child = new TextBlock
            {
                Text = label,
                FontFamily = AppFonts.Ui,
                FontSize = 10.5,
                Foreground = fg,
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        Canvas.SetLeft(b, Math.Max(0, x));
        Canvas.SetTop(b, Math.Max(0, y));
        return b;
    }

    private bool IsItemOnDesktop(SelectableItem item) => item.IsFolder
        ? AppSettings.Current.SmartFolders.Exists(f => f.Id == item.FolderId && f.PinnedOnDesktop)
        : (AppSettings.Current.DesktopWidgets.TryGetValue(item.WidgetId.ToString(), out var pl) && pl.Enabled);

    private void UpdateHintText()
    {
        bool ar = Loc.Shared.IsArabic;
        if (_activeDrag is not null)
        {
            _hintLabel.Text = ar
                ? $"جاري سحب «{_activeDrag.Title}» — أفلت فوق الخانات الخضراء لوضعه (والأحمر غير متاح)."
                : $"Dragging \"{_activeDrag.Title}\" — drop onto a GREEN slot to place (Red = blocked).";
            return;
        }

        _hintLabel.Text = ar
            ? "اضغط مطوّلاً على أي ويدجت أو مجلد ثم اسحبه على الشبكة لإفلاته (الأخضر: متاح · الأحمر: مشغول). عند الإفلات يصبح الماوس حراً."
            : "Press, hold & drag any widget or folder onto the grid (Green = free · Red = blocked). Releasing drops and frees your cursor.";
    }

    private string GetLockLabel() => Loc.Shared.IsArabic
        ? (AppSettings.Current.WidgetsLocked ? "تحريك الماوس: مقفل (انقر للفتح)" : "تحريك الماوس: حر (انقر للقفل)")
        : (AppSettings.Current.WidgetsLocked ? "Desktop Drag: Locked" : "Desktop Drag: Unlocked");

    private static TextBlock MakeBtnLabel(string text, double size) => new()
    {
        Text = text,
        FontFamily = AppFonts.Ui,
        FontSize = size,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    private static string GetWidgetGlyph(WidgetId id) => id switch
    {
        WidgetId.Clock => "\uE823",
        WidgetId.Cpu => "\uE950",
        WidgetId.Ram => "\uE964",
        WidgetId.Battery => "\uE83F",
        WidgetId.Storage => "\uEDA2",
        WidgetId.Media => "\uE8D6",
        WidgetId.Weather => "\uE753",
        WidgetId.Network => "\uE774",
        WidgetId.QuickControl => "\uE713",
        WidgetId.FocusTimer => "\uE916",
        WidgetId.Clipboard => "\uE77F",
        _ => "\uE8A1"
    };
}
