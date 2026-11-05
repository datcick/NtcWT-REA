using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NtcWT.Core;

namespace NtcWT.App;

/// <summary>
/// Drawing surface. Renders the design into a device-pixel WriteableBitmap with the NtcMach grid
/// (green per stitch, amber every 10, cyan master tile, red repeat seams) and handles all mouse tools.
///
/// Shape tools (line, rectangles, ellipses, diamond, block select) are placed with two clicks: the first click
/// fixes the start point, then the view can be panned and zoomed freely while the shape follows the mouse, and the
/// second click draws it. Dragging and releasing still works too.
/// </summary>
public sealed class PatternCanvas : FrameworkElement
{
    static readonly int[] ColorArgb = new int[256];
    static readonly int[] ColorArgbDim = new int[256];
    const int MinorGrid = unchecked((int)0xFF007D2A);
    const int MajorGrid = unchecked((int)0xFFE9970A);
    const int MasterBorder = unchecked((int)0xFF38BDF8);
    const int TileSeam = unchecked((int)0xFFCB3A3A);
    const int Outside = unchecked((int)0xFF0A0F1D);

    /// <summary>Width of the band along the canvas edge that scrolls the view while drawing or placing.</summary>
    const double EdgeBand = 28;

    static PatternCanvas()
    {
        for (int i = 0; i < 256; i++)
        {
            var (r, g, b) = Palette.Rgb((byte)i);
            ColorArgb[i] = Pack(r, g, b, 1.0);
            ColorArgbDim[i] = Pack(r, g, b, 0.72);
        }
    }

    static int Pack(byte r, byte g, byte b, double f) =>
        unchecked((int)0xFF000000) | ((int)(r * f) << 16) | ((int)(g * f) << 8) | (int)(b * f);

    public static bool IsShapeTool(Tool t) =>
        t is Tool.Line or Tool.Rect or Tool.RectFill or Tool.Ellipse or Tool.EllipseFill or Tool.Diamond or Tool.Select;

    public Editor Editor { get; }
    public int Zoom { get; private set; } = 12;
    public int CamX { get; set; }
    public int CamY { get; set; }
    public bool ShowGrid { get; set; } = true;
    public bool Surround { get; set; } = true;
    public bool DimSurround { get; set; } = true;

    /// <summary>Shape being placed, drawn on a copy of the cells until it is committed.</summary>
    public byte[]? PreviewCells { get; private set; }

    /// <summary>Start point of the shape being placed, or null when no placement is in progress.</summary>
    public (int X, int Y)? Anchor { get; private set; }

    public event Action<int, int>? CursorMoved;
    public event Action<string>? Message;
    public event Action? ColorsPicked;
    public event Action? ViewChanged;
    public bool HasHover => hasHover;

    WriteableBitmap? bitmap;
    int[] pixels = [];
    bool drawing, panning, spaceDown, anchorDragged, hasHover;
    Point panStart;
    int panCamX, panCamY;
    (int X, int Y) strokeLast;
    readonly DispatcherTimer edgeTimer;
    readonly DispatcherTimer highlightTimer;
    (int X, int Y)? targetHighlight;
    int highlightFlashes = 0;
    static readonly Pen HighlightPen = Frozen(new Pen(Brushes.Red, 2.5));

    public PatternCanvas(Editor editor)
    {
        Editor = editor;
        Focusable = true;
        ClipToBounds = true;
        Cursor = Cursors.Cross;
        SizeChanged += (_, _) => Render();
        // Not started here: it only runs while a stroke or shape is in progress.
        edgeTimer = new DispatcherTimer(DispatcherPriority.Input, Dispatcher) { Interval = TimeSpan.FromMilliseconds(40) };
        edgeTimer.Tick += OnEdgeTick;
        highlightTimer = new DispatcherTimer(DispatcherPriority.Render, Dispatcher) { Interval = TimeSpan.FromMilliseconds(200) };
        highlightTimer.Tick += (_, _) =>
        {
            highlightFlashes++;
            if (highlightFlashes >= 6)
            {
                targetHighlight = null;
                highlightTimer.Stop();
            }
            InvalidateVisual();
        };
        editor.DesignReplaced += OnDesignReplaced;
    }

    /// <summary>A preview or stroke built on the old cells array must not outlive it (it may have another size).</summary>
    void OnDesignReplaced()
    {
        if (Anchor != null) Message?.Invoke($"ยกเลิก{ToolNames.Name(Editor.Tool)}ที่ยังวาดไม่เสร็จ เพราะลายถูกเปลี่ยน");
        Anchor = null;
        PreviewCells = null;
        if (drawing)
        {
            drawing = false;
            ReleaseMouseCapture();
        }
        edgeTimer.Stop();
    }

    double Dpi => VisualTreeHelper.GetDpi(this).DpiScaleX;

    // ---- view ------------------------------------------------------------------------------

    public void SetZoom(int zoom, Point? anchor = null)
    {
        zoom = Math.Clamp(zoom, 1, 40);
        if (zoom == Zoom) return;
        // Keep the stitch under the mouse in place while zooming.
        var p = anchor ?? new Point(ActualWidth / 2, ActualHeight / 2);
        double px = p.X * Dpi, py = p.Y * Dpi;
        double wx = CamX + px / Zoom, wy = CamY + py / Zoom;
        Zoom = zoom;
        CamX = (int)Math.Floor(wx - px / Zoom);
        CamY = (int)Math.Floor(wy - py / Zoom);
        ViewMoved();
    }

    public void PanBy(int dx, int dy)
    {
        CamX += dx;
        CamY += dy;
        ViewMoved();
    }

    public void CenterOn(int x, int y)
    {
        int visCols = Math.Max(1, (int)(ActualWidth * Dpi) / Zoom);
        int visRows = Math.Max(1, (int)(ActualHeight * Dpi) / Zoom);
        CamX = x - visCols / 2;
        CamY = y - visRows / 2;
        ViewMoved();
    }

    public void HighlightPoint(int x, int y)
    {
        targetHighlight = (x, y);
        highlightFlashes = 0;
        highlightTimer.Start();
        InvalidateVisual();
    }

    public void CenterView()
    {
        int visCols = Math.Max(1, (int)(ActualWidth * Dpi) / Zoom);
        int visRows = Math.Max(1, (int)(ActualHeight * Dpi) / Zoom);
        CamX = (Editor.Width - visCols) / 2;
        CamY = (Editor.Height - visRows) / 2;
        ViewMoved();
    }

    /// <summary>Largest zoom that shows the whole pattern, then centred.</summary>
    public void FitView()
    {
        if (ActualWidth <= 0) return;
        int fit = (int)Math.Min(ActualWidth * Dpi / (Editor.Width + 4), ActualHeight * Dpi / (Editor.Height + 4));
        Zoom = Math.Clamp(fit, 1, 24);
        CenterView();
    }

    /// <summary>After the camera moves, the stitch under the mouse changes: keep the shape glued to the cursor.</summary>
    void ViewMoved()
    {
        if (IsMouseOver || IsMouseCaptured)
        {
            var (wx, wy) = ToWorld(Mouse.GetPosition(this));
            LastWorld = (wx, wy);
            CursorMoved?.Invoke(Editor.Mod(wx, Editor.Width), Editor.Mod(wy, Editor.Height));
            ViewChanged?.Invoke();
            if (Anchor != null) { UpdatePlacement(wx, wy); return; }
            if (drawing) { StrokeTo(wx, wy); return; }
        }
        Render();
        ViewChanged?.Invoke();
    }

    // ---- rendering ----------------------------------------------------------------------

    public void Render()
    {
        int vw = (int)Math.Round(ActualWidth * Dpi), vh = (int)Math.Round(ActualHeight * Dpi);
        if (vw <= 0 || vh <= 0) return;
        if (bitmap == null || bitmap.PixelWidth != vw || bitmap.PixelHeight != vh)
        {
            bitmap = new WriteableBitmap(vw, vh, 96 * Dpi, 96 * Dpi, PixelFormats.Bgr32, null);
            pixels = new int[vw * vh];
        }

        int W = Editor.Width, H = Editor.Height, scale = Zoom;
        var cells = PreviewCells ?? Editor.D.Cells;
        bool grid = ShowGrid && scale >= 4;

        // Per-column lookups are the same for every row.
        var colWorld = new int[vw];
        var colSub = new int[vw];
        for (int px = 0; px < vw; px++)
        {
            colWorld[px] = CamX + px / scale;
            colSub[px] = px % scale;
        }

        for (int py = 0; py < vh; py++)
        {
            int worldY = CamY + py / scale, subY = py % scale, rowOut = py * vw;
            bool inY = worldY >= 0 && worldY < H;
            if (!Surround && !inY)
            {
                Array.Fill(pixels, Outside, rowOut, vw);
                continue;
            }
            int wy = Editor.Mod(worldY, H);
            int rowStart = wy * W;
            bool masterTop = worldY == 0 && subY == 0, masterBottom = worldY == H - 1 && subY == scale - 1;
            bool seamY = wy == 0 && subY == 0;
            bool majorY = grid && wy % 10 == 0 && subY == 0;
            bool minorY = grid && subY == scale - 1;

            for (int px = 0; px < vw; px++)
            {
                int worldX = colWorld[px], subX = colSub[px];
                bool inX = worldX >= 0 && worldX < W;
                if (!Surround && !inX) { pixels[rowOut + px] = Outside; continue; }

                int wx = Editor.Mod(worldX, W);
                bool master = inX && inY;
                int color;
                if (master && (masterTop || masterBottom || (worldX == 0 && subX == 0) || (worldX == W - 1 && subX == scale - 1)))
                    color = MasterBorder;
                else if (Surround && (seamY || (wx == 0 && subX == 0)) && ((px + py) & 4) == 0)
                    color = TileSeam;
                else if (majorY || (grid && wx % 10 == 0 && subX == 0))
                    color = MajorGrid;
                else if (minorY || (grid && subX == scale - 1))
                    color = MinorGrid;
                else
                {
                    byte code = cells[rowStart + wx];
                    color = !master && DimSurround ? ColorArgbDim[code] : ColorArgb[code];
                }
                pixels[rowOut + px] = color;
            }
        }
        bitmap.WritePixels(new Int32Rect(0, 0, vw, vh), pixels, vw * 4, 0);
        InvalidateVisual();
    }

    static readonly Pen SelectionPen = Frozen(new Pen(Brushes.Yellow, 1.5) { DashStyle = new DashStyle([3, 2], 0) });
    static readonly Pen HoverPen = Frozen(new Pen(Brushes.White, 1));
    static readonly Pen HoverShadow = Frozen(new Pen(Brushes.Black, 3));
    static readonly Pen AnchorPen = Frozen(new Pen(Brushes.Yellow, 2));

    static Pen Frozen(Pen p) { p.Freeze(); return p; }

    Rect CellRect(int x, int y, int w = 1, int h = 1)
    {
        double k = Zoom / Dpi;
        return new Rect((x - CamX) * k, (y - CamY) * k, w * k, h * k);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (bitmap == null) return;
        dc.DrawImage(bitmap, new Rect(0, 0, ActualWidth, ActualHeight));

        if (Editor.Selection is { } s) dc.DrawRectangle(null, SelectionPen, CellRect(s.X, s.Y, s.W, s.H));

        if (Anchor is { } a)
        {
            // Mark the fixed start point so it stays findable after panning/zooming.
            var r = CellRect(a.X, a.Y);
            r.Inflate(2, 2);
            dc.DrawRectangle(null, AnchorPen, r);
        }

        if (targetHighlight is { } th && (highlightFlashes % 2 == 0))
        {
            var hr = CellRect(th.X, th.Y);
            hr.Inflate(4, 4);
            dc.DrawRectangle(null, HighlightPen, hr);
        }

        if (hasHover && !panning)
        {
            // Footprint of the brush (or a single stitch) under the cursor.
            int size = Editor.Tool is Tool.Pencil or Tool.Eraser or Tool.Dither ? Editor.BrushSize : 1;
            int lo = Editor.BrushReach(size).Lo;
            var r = CellRect(LastWorld.X + lo, LastWorld.Y + lo, size, size);
            dc.DrawRectangle(null, HoverShadow, r);
            dc.DrawRectangle(null, HoverPen, r);
        }
    }

    // ---- shapes ----------------------------------------------------------------------------

    /// <summary>Second point of a shape, squared up (or snapped to 0/45/90° for lines) while Shift is held.</summary>
    (int X, int Y) Constrain((int X, int Y) a, int x, int y)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) return (x, y);
        int dx = x - a.X, dy = y - a.Y;
        if (Editor.Tool == Tool.Line)
        {
            if (Math.Abs(dx) > 2 * Math.Abs(dy)) return (x, a.Y);
            if (Math.Abs(dy) > 2 * Math.Abs(dx)) return (a.X, y);
        }
        int side = Math.Max(Math.Abs(dx), Math.Abs(dy));
        return (a.X + (dx < 0 ? -side : side), a.Y + (dy < 0 ? -side : side));
    }

    void DrawShape(byte[] buf, (int X, int Y) a, (int X, int Y) b, byte code)
    {
        switch (Editor.Tool)
        {
            case Tool.Line: Editor.Line(buf, a.X, a.Y, b.X, b.Y, code); break;
            case Tool.Rect: Editor.Rect(buf, a.X, a.Y, b.X, b.Y, code, false); break;
            // Filled shapes take the fill source of the options bar: drawing colour, or the chosen pattern (FillTile).
            case Tool.RectFill: Editor.Rect(buf, a.X, a.Y, b.X, b.Y, code, true, Editor.FillTile); break;
            case Tool.Ellipse: Editor.EllipseBox(buf, a.X, a.Y, b.X, b.Y, code, false); break;
            case Tool.EllipseFill: Editor.EllipseBox(buf, a.X, a.Y, b.X, b.Y, code, true, Editor.FillTile); break;
            case Tool.Diamond: Editor.DiamondBox(buf, a.X, a.Y, b.X, b.Y, code, Editor.FillTile); break;
        }
    }

    void StartPlacement(int wx, int wy)
    {
        Anchor = (wx, wy);
        anchorDragged = false;
        edgeTimer.Start();
        UpdatePlacement(wx, wy);
    }

    void UpdatePlacement(int wx, int wy)
    {
        if (Anchor is not { } a) return;
        var b = Constrain(a, wx, wy);
        int w = Math.Abs(b.X - a.X) + 1, h = Math.Abs(b.Y - a.Y) + 1;
        if (Editor.Tool == Tool.Select)
        {
            Editor.Selection = new SelectionRect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), w, h);
            PreviewCells = null;
        }
        else
        {
            PreviewCells = (byte[])Editor.D.Cells.Clone();
            DrawShape(PreviewCells, a, b, Editor.ActiveCode);
        }
        Message?.Invoke($"{ToolNames.Name(Editor.Tool)} {w}×{h} เข็ม — คลิกอีกครั้งเพื่อ{(Editor.Tool == Tool.Select ? "เลือก" : "วาด")} • " +
                        "เลื่อน/ซูมได้อิสระ • Shift = จัตุรัส/แนวตรง • Esc หรือคลิกขวา = ยกเลิก");
        Render();
    }

    void CommitPlacement(int wx, int wy)
    {
        if (Anchor is not { } a) return;
        var b = Constrain(a, wx, wy);
        Anchor = null;
        PreviewCells = null;
        StopEdgeScroll();
        if (Editor.Tool == Tool.Select)
        {
            // From the click itself, not the last mouse-move: a click with no move before it must still select the area.
            var s = new SelectionRect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X) + 1, Math.Abs(b.Y - a.Y) + 1);
            Editor.Selection = s;
            Message?.Invoke($"เลือกบล็อก {s.W}×{s.H} — Ctrl+C คัดลอก • Ctrl+V วาง • Delete ลบ • Esc ยกเลิก");
            Render();
            return;
        }
        Editor.PushUndo();
        DrawShape(Editor.D.Cells, a, b, Editor.ActiveCode);
        Message?.Invoke($"วาด{ToolNames.Name(Editor.Tool)} {Math.Abs(b.X - a.X) + 1}×{Math.Abs(b.Y - a.Y) + 1} แล้ว");
        Editor.NotifyChanged();
    }

    /// <summary>Redraws the shape being placed, e.g. when Shift is pressed or released.</summary>
    public void RefreshPlacement()
    {
        if (Anchor != null) UpdatePlacement(LastWorld.X, LastWorld.Y);
    }

    /// <summary>Drops a shape that is being placed. Returns false if there was none.</summary>
    public bool CancelPlacement()
    {
        if (Anchor == null) return false;
        if (Editor.Tool == Tool.Select) Editor.Selection = null;
        Anchor = null;
        PreviewCells = null;
        StopEdgeScroll();
        Message?.Invoke("ยกเลิกแล้ว");
        Render();
        return true;
    }

    // ---- mouse ----------------------------------------------------------------------------

    public (int X, int Y) ToWorld(Point p) =>
        (CamX + (int)Math.Floor(p.X * Dpi / Zoom), CamY + (int)Math.Floor(p.Y * Dpi / Zoom));

    public (int X, int Y) LastWorld { get; private set; }

    public void SetSpace(bool down)
    {
        spaceDown = down;
        Cursor = down ? Cursors.Hand : Editor.Tool == Tool.Pan ? Cursors.Hand : Cursors.Cross;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        var (wx, wy) = ToWorld(e.GetPosition(this));

        if (e.ChangedButton == MouseButton.Middle || spaceDown || Editor.Tool == Tool.Pan)
        {
            panning = true;
            panStart = e.GetPosition(this);
            panCamX = CamX;
            panCamY = CamY;
            CaptureMouse();
            InvalidateVisual();
            return;
        }

        bool right = e.ChangedButton == MouseButton.Right;
        if (right && CancelPlacement()) return;

        if (right || Editor.Tool == Tool.Picker)
        {
            byte picked = Editor.Get(wx, wy);
            if (right && Editor.Tool != Tool.Picker) Editor.EraseCode = picked; else Editor.ActiveCode = picked;
            // Message first: the ColorsPicked handler may add to it (colour not usable, back to previous tool).
            Message?.Invoke($"ดูดสีที่ (X:{Editor.Mod(wx, Editor.Width)}, Y:{Editor.Mod(wy, Editor.Height)}): รหัส {picked}" +
                            (right && Editor.Tool != Tool.Picker ? " → สีลบ" : " → สีวาด"));
            ColorsPicked?.Invoke();
            return;
        }
        if (e.ChangedButton != MouseButton.Left) return;

        switch (Editor.Tool)
        {
            case Tool.Fill or Tool.Replace:
                byte target = Editor.Get(wx, wy);
                bool whole = Editor.Tool == Tool.Replace;
                int changed = Editor.FillAt(wx, wy, contiguous: !whole);
                string with = Editor.FillTile is { } tile ? $"ลวดลาย \"{tile.Name}\"" : $"สีรหัส {Editor.ActiveCode}";
                Message?.Invoke(changed == 0
                    ? $"ไม่มีอะไรเปลี่ยน — พื้นที่นี้เป็น{with}อยู่แล้ว"
                    : $"เท{with} {changed:N0} เข็ม {(whole ? $"(ทุกจุดที่เป็นสีรหัส {target} ทั้งผืน)" : "")}");
                return;
        }

        if (IsShapeTool(Editor.Tool))
        {
            if (Anchor == null)
            {
                if (Editor.Tool == Tool.Select) Editor.Selection = null;
                StartPlacement(wx, wy);
                CaptureMouse();
            }
            else CommitPlacement(wx, wy);
            return;
        }

        // Freehand tools draw while the button is held.
        drawing = true;
        strokeLast = (wx, wy);
        CaptureMouse();
        edgeTimer.Start();
        Editor.PushUndo();
        StrokeTo(wx, wy);
    }

    void StrokeTo(int wx, int wy)
    {
        byte code = Editor.Tool == Tool.Eraser ? Editor.EraseCode : Editor.ActiveCode;
        // Join to the previous point so fast strokes have no gaps.
        Editor.Line(Editor.D.Cells, strokeLast.X, strokeLast.Y, wx, wy, code, Editor.Tool == Tool.Dither);
        strokeLast = (wx, wy);
        Render();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var (wx, wy) = ToWorld(e.GetPosition(this));
        bool moved = (wx, wy) != LastWorld;
        LastWorld = (wx, wy);
        hasHover = true;
        CursorMoved?.Invoke(Editor.Mod(wx, Editor.Width), Editor.Mod(wy, Editor.Height));
        if (moved) ViewChanged?.Invoke();

        if (panning)
        {
            var p = e.GetPosition(this);
            CamX = panCamX - (int)((p.X - panStart.X) * Dpi / Zoom);
            CamY = panCamY - (int)((p.Y - panStart.Y) * Dpi / Zoom);
            Render();
            return;
        }
        if (!moved) return;

        if (Anchor != null)
        {
            if (e.LeftButton == MouseButtonState.Pressed) anchorDragged = true;
            UpdatePlacement(wx, wy);
        }
        else if (drawing) StrokeTo(wx, wy);
        else InvalidateVisual();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (panning)
        {
            panning = false;
            ReleaseMouseCapture();
            InvalidateVisual();
            return;
        }
        if (e.ChangedButton != MouseButton.Left) return;

        if (Anchor != null)
        {
            // Press-drag-release still works; a plain click leaves the shape waiting for the second click.
            var (wx, wy) = ToWorld(e.GetPosition(this));
            if (anchorDragged && (wx, wy) != Anchor) CommitPlacement(wx, wy);
            ReleaseMouseCapture();
            return;
        }
        if (!drawing) return;
        drawing = false;
        StopEdgeScroll();
        ReleaseMouseCapture();
        Editor.NotifyChanged();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        hasHover = false;
        InvalidateVisual();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        int step = Math.Max(1, 60 / Zoom) * Math.Sign(e.Delta);
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) PanBy(-step, 0);
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) PanBy(0, -step);
        else SetZoom(Zoom + (e.Delta > 0 ? 1 : -1) * Math.Max(1, Zoom / 6), e.GetPosition(this));
        e.Handled = true;
    }

    // ---- edge auto-scroll -------------------------------------------------------------------

    void StopEdgeScroll()
    {
        if (!drawing && Anchor == null) edgeTimer.Stop();
    }

    void OnEdgeTick(object? sender, EventArgs e)
    {
        if ((!drawing && Anchor == null) || panning || spaceDown || !IsVisible) return;
        var p = Mouse.GetPosition(this);
        // Only scroll while the pointer is inside the canvas near an edge, not when it has left for the toolbar.
        if (p.X < 0 || p.Y < 0 || p.X > ActualWidth || p.Y > ActualHeight) return;
        int dx = p.X < EdgeBand ? -1 : p.X > ActualWidth - EdgeBand ? 1 : 0;
        int dy = p.Y < EdgeBand ? -1 : p.Y > ActualHeight - EdgeBand ? 1 : 0;
        if (dx == 0 && dy == 0) return;
        int step = Math.Max(1, 6 / Zoom);
        PanBy(dx * step, dy * step);
    }
}

static class ToolNames
{
    public static string Name(Tool t) => t switch
    {
        Tool.Line => "เส้นตรง",
        Tool.Rect => "สี่เหลี่ยม",
        Tool.RectFill => "สี่เหลี่ยมทึบ",
        Tool.Ellipse => "วงรี",
        Tool.EllipseFill => "วงรีทึบ",
        Tool.Diamond => "ข้าวหลามตัด",
        Tool.Select => "เลือกบล็อก",
        Tool.Fill => "เทสี",
        Tool.Replace => "เทสีทั้งผืน",
        _ => t.ToString(),
    };
}
