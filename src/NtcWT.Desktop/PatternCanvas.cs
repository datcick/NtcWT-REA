using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Rendering;
using Avalonia.Threading;
using NtcWT.Core;

namespace NtcWT.Desktop;

/// <summary>
/// Drawing surface. Renders the design into a device-pixel WriteableBitmap with the NtcMach grid
/// (green per stitch, amber every 10, cyan master tile, red repeat seams) and handles all mouse tools.
///
/// Shape tools (line, rectangles, ellipses, diamond, block select) are placed with two clicks: the first click
/// fixes the start point, then the view can be panned and zoomed freely while the shape follows the mouse, and the
/// second click draws it. Dragging and releasing still works too.
/// </summary>
public sealed class PatternCanvas : Control, ICustomHitTest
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

    /// <summary>
    /// Screen pixels per stitch. Below 1 the board is zoomed out further than one pixel per stitch (1/2 = one pixel
    /// shows 2 stitches), so wide patterns — up to 16,384 stitches — still fit on the screen.
    /// </summary>
    public double Zoom { get; private set; } = 12;

    /// <summary>Zoom steps for +/−, the mouse wheel and the slider (fractions show several stitches per pixel).</summary>
    public static readonly double[] ZoomLevels =
        [1.0 / 16, 1.0 / 12, 1.0 / 8, 1.0 / 6, 1.0 / 4, 1.0 / 3, 1.0 / 2, 1, 2, 3, 4, 5, 6, 8, 10, 12, 14, 16, 20, 24, 28, 32, 40];

    /// <summary>Position of the current zoom on <see cref="ZoomLevels"/> (nearest step).</summary>
    public int ZoomIndex
    {
        get
        {
            int best = 0;
            for (int i = 1; i < ZoomLevels.Length; i++)
                if (Math.Abs(Math.Log(ZoomLevels[i] / Zoom)) < Math.Abs(Math.Log(ZoomLevels[best] / Zoom))) best = i;
            return best;
        }
    }

    /// <summary>Next zoom step in (<paramref name="direction"/> &gt; 0) or out, keeping the stitch under <paramref name="anchor"/>.</summary>
    public void ZoomStep(int direction, Point? anchor = null) =>
        SetZoom(ZoomLevels[Math.Clamp(ZoomIndex + Math.Sign(direction), 0, ZoomLevels.Length - 1)], anchor);

    /// <summary>
    /// One zoom step in or out: above 1 px per stitch by about 1/<paramref name="fraction"/> of the current zoom (fine
    /// steps), at or below 1 along <see cref="ZoomLevels"/> (1/2, 1/3, 1/4 … stitches per pixel).
    /// </summary>
    public void ZoomBy(int direction, int fraction, Point? anchor = null)
    {
        if (Zoom < 1 || (Zoom <= 1 && direction < 0)) ZoomStep(direction, anchor);
        else SetZoom(Zoom + direction * Math.Max(1, Math.Floor(Zoom / fraction)), anchor);
    }

    /// <summary>"12 px ต่อเข็ม" or "1 px ต่อ 4 เข็ม".</summary>
    public string ZoomText => Zoom >= 1 ? $"{Zoom:0} px ต่อเข็ม" : $"1 px ต่อ {1 / Zoom:0} เข็ม";

    /// <summary>Stitches per screen pixel when zoomed out below 1 px per stitch (1 otherwise).</summary>
    int StitchesPerPixel => Zoom >= 1 ? 1 : (int)Math.Round(1 / Zoom);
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
    bool drawing, panning, spaceDown, shiftDown, anchorDragged, hasHover, isPointerInside;
    Point lastPointerPos;
    IPointer? capturedPointer;
    Point panStart;
    int panCamX, panCamY;
    (int X, int Y) strokeLast;
    readonly DispatcherTimer edgeTimer;
    readonly DispatcherTimer highlightTimer;
    (int X, int Y)? targetHighlight;
    int highlightFlashes;

    static readonly IPen HighlightPen = new ImmutablePen(Brushes.Red, 2.5);
    static readonly IPen SelectionPen = new ImmutablePen(Brushes.Yellow, 1.5, new ImmutableDashStyle([3, 2], 0));
    static readonly IPen HoverPen = new ImmutablePen(Brushes.White, 1);
    static readonly IPen HoverShadow = new ImmutablePen(Brushes.Black, 3);
    static readonly IPen AnchorPen = new ImmutablePen(Brushes.Yellow, 2);
    static readonly IPen ResizePen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6)), 2, new ImmutableDashStyle([3, 2], 0));

    public PatternCanvas(Editor editor)
    {
        Editor = editor;
        Focusable = true;
        ClipToBounds = true;
        Cursor = HandCursors.Cross;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
        SizeChanged += (_, _) => Render();
        AttachedToVisualTree += (_, _) => Render();
        // Not started here: it only runs while a stroke or shape is in progress.
        edgeTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(40), DispatcherPriority.Input, OnEdgeTick);
        highlightTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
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

    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    bool IsPointerCaptured => capturedPointer != null;

    void Capture(IPointer pointer)
    {
        pointer.Capture(this);
        capturedPointer = pointer;
    }

    void ReleaseCapture()
    {
        if (capturedPointer is { } p)
        {
            capturedPointer = null;
            p.Capture(null);
        }
    }

    // ---- resizing the selection by its handles (select tool) --------------------------------------

    const double HandleSize = 8;
    int resizeHandle = -1;              // 0 TL, 1 T, 2 TR, 3 R, 4 BR, 5 B, 6 BL, 7 L; -1 = not resizing
    SelectionRect resizeFrom, resizeTo;

    public bool IsResizingSelection => resizeHandle >= 0;

    Point[] HandlePoints(SelectionRect s)
    {
        var r = CellRect(s.X, s.Y, s.W, s.H);
        double cx = (r.Left + r.Right) / 2, cy = (r.Top + r.Bottom) / 2;
        return [new(r.Left, r.Top), new(cx, r.Top), new(r.Right, r.Top), new(r.Right, cy),
                new(r.Right, r.Bottom), new(cx, r.Bottom), new(r.Left, r.Bottom), new(r.Left, cy)];
    }

    /// <summary>
    /// A selection this small on screen would be covered by its handles: only the corners are shown, and they are
    /// grabbed from outside the frame, so pressing inside always moves it.
    /// </summary>
    bool SmallOnScreen(SelectionRect s)
    {
        var r = CellRect(s.X, s.Y, s.W, s.H);
        return r.Width < 4 * HandleSize || r.Height < 4 * HandleSize;
    }

    static bool IsCornerHandle(int h) => h is 0 or 2 or 4 or 6;

    /// <summary>The selection handle under a screen point, or -1.</summary>
    int HitHandle(Point p)
    {
        if (Editor.Tool != Tool.Select || Editor.Selection is not { } s || Anchor != null || floating != null) return -1;
        bool small = SmallOnScreen(s);
        if (small && CellRect(s.X, s.Y, s.W, s.H).Contains(p)) return -1;
        var pts = HandlePoints(s);
        for (int i = 0; i < pts.Length; i++)
        {
            if (small && !IsCornerHandle(i)) continue;
            if (Math.Abs(p.X - pts[i].X) <= HandleSize && Math.Abs(p.Y - pts[i].Y) <= HandleSize) return i;
        }
        return -1;
    }

    static Cursor HandleCursor(int h) => h switch
    {
        0 or 4 => HandCursors.SizeNWSE,
        2 or 6 => HandCursors.SizeNESW,
        1 or 5 => HandCursors.SizeNS,
        _ => HandCursors.SizeWE,
    };

    /// <summary>New rectangle while dragging a handle to stitch (wx, wy); Shift on a corner keeps the proportions.</summary>
    SelectionRect ResizedRect(int wx, int wy)
    {
        var f = resizeFrom;
        int left = f.X, top = f.Y, right = f.X + f.W, bottom = f.Y + f.H; // right/bottom exclusive
        int h = resizeHandle;
        if (h is 0 or 6 or 7) left = Math.Min(wx, right - 1);
        if (h is 2 or 3 or 4) right = Math.Max(wx + 1, left + 1);
        if (h is 0 or 1 or 2) top = Math.Min(wy, bottom - 1);
        if (h is 4 or 5 or 6) bottom = Math.Max(wy + 1, top + 1);
        if (h is 0 or 2 or 4 or 6 && shiftDown)
        {
            double k = Math.Max((double)(right - left) / f.W, (double)(bottom - top) / f.H);
            int w = Math.Max(1, (int)Math.Round(f.W * k)), hh = Math.Max(1, (int)Math.Round(f.H * k));
            if (h is 0 or 6) left = right - w; else right = left + w;
            if (h is 0 or 2) top = bottom - hh; else bottom = top + hh;
        }
        return new SelectionRect(left, top, right - left, bottom - top);
    }

    bool CancelResize()
    {
        if (resizeHandle < 0) return false;
        resizeHandle = -1;
        StopEdgeScroll();
        ReleaseCapture();
        InvalidateVisual();
        return true;
    }

    // ---- a picture floating under the mouse (Import), placed with a click ------------------------

    Design? floating;
    bool[]? floatingKeep;
    int floatX, floatY;                 // top-left stitch of the floating block
    int grabX, grabY;                   // where in the block the pointer holds it
    bool floatingDrag;                  // moving the selection: placed when the button is released
    Action<int, int, int>? floatingPlaced;
    Action? floatingCancelled;

    public bool IsPlacingPicture => floating != null;

    /// <summary>
    /// The block (imported picture, pasted copy, or the selection being moved) follows the mouse, held at stitch
    /// (<paramref name="grabX"/>, <paramref name="grabY"/>) of it, drawn over the pattern; a left click — or, while
    /// moving the selection (<paramref name="drag"/>), releasing the button — puts it there with
    /// <see cref="Editor.Stamp"/>. Esc or a right click drops it (<paramref name="cancelled"/> then runs). Panning and
    /// zooming still work meanwhile. <paramref name="placed"/> gets the top-left corner and the stitches written.
    /// </summary>
    public void BeginPlacePicture(Design picture, bool[]? keep, Action<int, int, int> placed,
        int grabX = 0, int grabY = 0, bool drag = false, Action? cancelled = null)
    {
        CancelPlacement();
        floating = picture;
        floatingKeep = keep;
        floatingPlaced = placed;
        floatingCancelled = cancelled;
        floatingDrag = drag;
        this.grabX = grabX;
        this.grabY = grabY;
        var (mx, my) = isPointerInside || IsPointerCaptured ? ToWorld(lastPointerPos) : (CamX + grabX, CamY + grabY);
        (floatX, floatY) = (mx - grabX, my - grabY);
        edgeTimer.Start();
        Focus();
        Render();
    }

    void FollowPointer(int wx, int wy) => (floatX, floatY) = (wx - grabX, wy - grabY);

    /// <summary>Button pressed inside the selection, not moved yet: (selection, stitch pressed).</summary>
    (SelectionRect Sel, int X, int Y)? pendingMove;

    /// <summary>The mouse moved off the pressed stitch: lift the selection and let it follow (released = put down).</summary>
    void StartMove(int wx, int wy, IPointer pointer)
    {
        if (pendingMove is not { } pm) return;
        pendingMove = null;
        var sel = pm.Sel;
        var block = Editor.LiftSelection()!;
        BeginPlacePicture(block, null, (x, y, n) =>
                Message?.Invoke($"ย้ายส่วนที่เลือกไป X {x}, Y {y} แล้ว • Ctrl+Z = ย้อนกลับ"),
            grabX: pm.X - sel.X, grabY: pm.Y - sel.Y, drag: true,
            cancelled: () => Editor.CancelLift()); // back where it was, no undo/redo step left behind
        Capture(pointer);
        FollowPointer(wx, wy);
        Render();
        Message?.Invoke("ลากเพื่อย้ายส่วนที่เลือก — ปล่อยเมาส์ตรงที่จะวาง • Esc = ยกเลิก (กลับที่เดิม)");
    }

    /// <summary>Puts the floating block down where it is now.</summary>
    void PlaceFloating()
    {
        if (floating is not { } picture) return;
        var keep = floatingKeep;
        var placed = floatingPlaced;
        bool move = floatingDrag;
        int x = floatX, y = floatY;
        floating = null;
        floatingKeep = null;
        floatingPlaced = null;
        floatingCancelled = null;
        floatingDrag = false;
        StopEdgeScroll();
        ReleaseCapture();
        // A moved selection was lifted with its own undo step; placing it belongs to the same step, and moving
        // a block must not replace what was copied before.
        int written = Editor.Stamp(picture, keep, x, y, undoStep: !move, setClipboard: !move);
        placed?.Invoke(x, y, written);
    }

    /// <summary>Code shown at a board stitch: the floating picture's where it covers (and isn't transparent).</summary>
    byte FloatingCode(int x, int y, byte under)
    {
        if (floating is not { } f) return under;
        int sx = x - floatX, sy = y - floatY;
        if ((uint)sx >= (uint)f.Width || (uint)sy >= (uint)f.Height) return under;
        int i = sy * f.Width + sx;
        return floatingKeep == null || floatingKeep[i] ? f.Cells[i] : under;
    }

    bool CancelPicture()
    {
        if (floating == null) return false;
        var cancelled = floatingCancelled;
        floating = null;
        floatingKeep = null;
        floatingPlaced = null;
        floatingCancelled = null;
        floatingDrag = false;
        StopEdgeScroll();
        ReleaseCapture();
        cancelled?.Invoke(); // e.g. a moved selection goes back where it was
        Render();
        return true;
    }

    /// <summary>A preview or stroke built on the old cells array must not outlive it (it may have another size).</summary>
    void OnDesignReplaced()
    {
        // Drags that hold the mouse must let go of it too, or clicks elsewhere keep landing on the board.
        bool heldMouse = resizeHandle >= 0 || pendingMove != null || (floating != null && floatingDrag) || drawing;
        resizeHandle = -1;
        pendingMove = null;
        if (floating != null) Message?.Invoke("ยกเลิกการวางรูป เพราะลายถูกเปลี่ยน");
        floating = null;
        floatingKeep = null;
        floatingPlaced = null;
        floatingCancelled = null;
        floatingDrag = false;
        if (Anchor != null) Message?.Invoke($"ยกเลิก{ToolNames.Name(Editor.Tool)}ที่ยังวาดไม่เสร็จ เพราะลายถูกเปลี่ยน");
        Anchor = null;
        PreviewCells = null;
        drawing = false;
        if (heldMouse && !panning) ReleaseCapture();
        edgeTimer.Stop();
    }

    /// <summary>
    /// The mouse was taken away mid-drag (Alt+Tab, a window popping up…): the button-up will never come, so end
    /// the drag here instead of leaving it half done.
    /// </summary>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        capturedPointer = null;
        if (floating != null && floatingDrag)
        {
            CancelPicture(); // the moved block goes back where it was
            Message?.Invoke("ยกเลิกการย้าย (เมาส์หลุดจากหน้าต่าง) — ส่วนที่เลือกกลับที่เดิม");
        }
        if (resizeHandle >= 0)
        {
            CancelResize();
            Message?.Invoke("ยกเลิกการย่อ-ขยาย (เมาส์หลุดจากหน้าต่าง)");
        }
        pendingMove = null;
        if (panning)
        {
            panning = false;
            Cursor = IdleCursor;
        }
        if (drawing)
        {
            // Keep what was drawn so far, as if the button had been released.
            drawing = false;
            StopEdgeScroll();
            Editor.NotifyChanged();
        }
    }

    double Dpi => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;

    // ---- view ------------------------------------------------------------------------------

    public void SetZoom(double zoom, Point? anchor = null)
    {
        zoom = Math.Clamp(zoom, ZoomLevels[0], ZoomLevels[^1]);
        // Below 1 only whole "stitches per pixel" are drawn: snap to 1/n.
        if (zoom < 1) zoom = 1.0 / Math.Round(1 / zoom);
        else zoom = Math.Round(zoom);
        if (zoom == Zoom) return;
        // Keep the stitch under the mouse in place while zooming.
        var p = anchor ?? new Point(Bounds.Width / 2, Bounds.Height / 2);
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
        int visCols = Math.Max(1, (int)(Bounds.Width * Dpi / Zoom));
        int visRows = Math.Max(1, (int)(Bounds.Height * Dpi / Zoom));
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
        int visCols = Math.Max(1, (int)(Bounds.Width * Dpi / Zoom));
        int visRows = Math.Max(1, (int)(Bounds.Height * Dpi / Zoom));
        CamX = (Editor.Width - visCols) / 2;
        CamY = (Editor.Height - visRows) / 2;
        ViewMoved();
    }

    /// <summary>Largest zoom step that shows the whole pattern (zooming out below 1 px per stitch if needed), centred.</summary>
    public void FitView()
    {
        if (Bounds.Width <= 0) return;
        double fit = Math.Min(Bounds.Width * Dpi / (Editor.Width + 4), Bounds.Height * Dpi / (Editor.Height + 4));
        double best = ZoomLevels[0];
        foreach (double z in ZoomLevels) if (z <= fit && z <= 24) best = z;
        Zoom = best;
        CenterView();
    }

    /// <summary>After the camera moves, the stitch under the mouse changes: keep the shape glued to the cursor.</summary>
    void ViewMoved()
    {
        if (isPointerInside || IsPointerCaptured)
        {
            var (wx, wy) = ToWorld(lastPointerPos);
            LastWorld = (wx, wy);
            CursorMoved?.Invoke(Editor.Mod(wx, Editor.Width), Editor.Mod(wy, Editor.Height));
            ViewChanged?.Invoke();
            if (floating != null) FollowPointer(wx, wy); // the block stays under the pointer while the view moves
            if (resizeHandle >= 0) resizeTo = ResizedRect(wx, wy);
            if (Anchor != null) { UpdatePlacement(wx, wy); return; }
            if (drawing) { StrokeTo(wx, wy); return; }
        }
        Render();
        ViewChanged?.Invoke();
    }

    // ---- rendering ----------------------------------------------------------------------

    void FlushBitmap(int vw, int vh)
    {
        if (bitmap == null) return;
        using (var fb = bitmap.Lock())
        {
            if (fb.RowBytes == vw * 4)
                Marshal.Copy(pixels, 0, fb.Address, pixels.Length);
            else
            {
                for (int y = 0; y < vh; y++)
                    Marshal.Copy(pixels, y * vw, fb.Address + y * fb.RowBytes, vw);
            }
        }
        InvalidateVisual();
    }

    public void Render()
    {
        int vw = (int)Math.Round(Bounds.Width * Dpi), vh = (int)Math.Round(Bounds.Height * Dpi);
        if (vw <= 0 || vh <= 0) return;
        if (bitmap == null || bitmap.PixelSize.Width != vw || bitmap.PixelSize.Height != vh)
        {
            bitmap?.Dispose();
            // One bitmap pixel per screen pixel, but 96 DPI on purpose: DrawImage(bitmap, rect) reads the source size in
            // DIPs, so a bitmap at 96 × scale DPI would be cropped to its top-left 1/scale and magnified — at 125%/150%
            // Windows scaling the board then drifted away from the mouse (shapes, selection, ruler).
            bitmap = new WriteableBitmap(new PixelSize(vw, vh), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            pixels = new int[vw * vh];
        }

        int W = Editor.Width, H = Editor.Height;
        var cells = PreviewCells ?? Editor.D.Cells;
        if (Zoom < 1)
        {
            RenderZoomedOut(vw, vh, W, H, cells);
            return;
        }
        int scale = (int)Zoom;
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
                    byte code = master ? FloatingCode(worldX, worldY, cells[rowStart + wx]) : cells[rowStart + wx];
                    color = !master && DimSurround ? ColorArgbDim[code] : ColorArgb[code];
                }
                pixels[rowOut + px] = color;
            }
        }
        FlushBitmap(vw, vh);
    }

    /// <summary>
    /// Zoomed out below one pixel per stitch: each screen pixel shows the first of the n×n stitches it covers.
    /// No grid at this size; the pattern's edge and the repeat seams are still marked.
    /// </summary>
    void RenderZoomedOut(int vw, int vh, int W, int H, byte[] cells)
    {
        int n = StitchesPerPixel;
        static bool Crosses(int start, int n, int line) => start <= line && line < start + n;

        for (int py = 0; py < vh; py++)
        {
            int worldY = CamY + py * n, rowOut = py * vw;
            bool inY = worldY + n > 0 && worldY < H;
            if (!Surround && !inY) { Array.Fill(pixels, Outside, rowOut, vw); continue; }
            int wy = Editor.Mod(worldY, H), rowStart = wy * W;
            bool edgeY = Crosses(worldY, n, 0) || Crosses(worldY, n, H - 1);
            bool seamY = Surround && Crosses(wy, n, 0);
            for (int px = 0; px < vw; px++)
            {
                int worldX = CamX + px * n;
                bool inX = worldX + n > 0 && worldX < W;
                if (!Surround && !inX) { pixels[rowOut + px] = Outside; continue; }
                int wx = Editor.Mod(worldX, W);
                bool master = inX && inY;
                int color;
                if (master && (edgeY || Crosses(worldX, n, 0) || Crosses(worldX, n, W - 1)))
                    color = MasterBorder;
                else if ((seamY || (Surround && Crosses(wx, n, 0))) && ((px + py) & 4) == 0)
                    color = TileSeam;
                else
                {
                    byte code = master ? FloatingCode(worldX, worldY, cells[rowStart + wx]) : cells[rowStart + wx];
                    color = !master && DimSurround ? ColorArgbDim[code] : ColorArgb[code];
                }
                pixels[rowOut + px] = color;
            }
        }
        FlushBitmap(vw, vh);
    }

    Rect CellRect(int x, int y, int w = 1, int h = 1)
    {
        double k = Zoom / Dpi;
        return new Rect((x - CamX) * k, (y - CamY) * k, w * k, h * k);
    }

    public override void Render(DrawingContext dc)
    {
        if (bitmap == null) return;
        dc.DrawImage(bitmap, new Rect(0, 0, Bounds.Width, Bounds.Height));

        if (Editor.Selection is { } s && floating == null)
        {
            dc.DrawRectangle(null, SelectionPen, CellRect(s.X, s.Y, s.W, s.H));
            if (resizeHandle >= 0)
            {
                // The size it will become, while a handle is dragged
                var rr = CellRect(resizeTo.X, resizeTo.Y, resizeTo.W, resizeTo.H);
                dc.DrawRectangle(null, HoverShadow, rr);
                dc.DrawRectangle(null, ResizePen, rr);
            }
            else if (Editor.Tool == Tool.Select && Anchor == null)
            {
                // Handles to grab for resizing (corners only when the selection is small on screen)
                bool small = SmallOnScreen(s);
                var pts = HandlePoints(s);
                for (int i = 0; i < pts.Length; i++)
                {
                    if (small && !IsCornerHandle(i)) continue;
                    var hp = pts[i];
                    var hr = new Rect(hp.X - 4, hp.Y - 4, 8, 8);
                    dc.DrawRectangle(Brushes.White, HoverShadow, hr);
                    dc.DrawRectangle(Brushes.White, HoverPen, hr);
                }
            }
        }
        if (floating is { } f)
        {
            var fr = CellRect(floatX, floatY, f.Width, f.Height);
            dc.DrawRectangle(null, HoverShadow, fr);
            dc.DrawRectangle(null, SelectionPen, fr);
        }

        if (Anchor is { } a)
        {
            // Mark the fixed start point so it stays findable after panning/zooming.
            var r = CellRect(a.X, a.Y).Inflate(2);
            dc.DrawRectangle(null, AnchorPen, r);
        }

        if (targetHighlight is { } th && (highlightFlashes % 2 == 0))
        {
            var hr = CellRect(th.X, th.Y).Inflate(4);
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
        if (!shiftDown) return (x, y);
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

    /// <summary>Updates Shift modifier tracking and redraws the shape being placed (or selection resize).</summary>
    public void SetShift(bool down)
    {
        if (shiftDown == down) return;
        shiftDown = down;
        RefreshPlacement();
    }

    /// <summary>Redraws the shape being placed, e.g. when Shift is pressed or released.</summary>
    public void RefreshPlacement()
    {
        if (Anchor != null) UpdatePlacement(LastWorld.X, LastWorld.Y);
        else if (resizeHandle >= 0)
        {
            resizeTo = ResizedRect(LastWorld.X, LastWorld.Y);
            InvalidateVisual();
        }
    }

    /// <summary>Drops a shape that is being placed. Returns false if there was none.</summary>
    public bool CancelPlacement()
    {
        if (CancelPicture())
        {
            Message?.Invoke("ยกเลิกการวางรูปแล้ว");
            return true;
        }
        if (CancelResize())
        {
            Message?.Invoke("ยกเลิกการย่อ-ขยายแล้ว");
            return true;
        }
        if (Anchor == null) return false;
        if (Editor.Tool == Tool.Select) Editor.Selection = null;
        Anchor = null;
        PreviewCells = null;
        StopEdgeScroll();
        Message?.Invoke("ยกเลิกแล้ว");
        Render();
        return true;
    }

    // ---- mouse / pointer ----------------------------------------------------------------------------

    public (int X, int Y) ToWorld(Point p) =>
        (CamX + (int)Math.Floor(p.X * Dpi / Zoom), CamY + (int)Math.Floor(p.Y * Dpi / Zoom));

    public (int X, int Y) LastWorld { get; private set; }

    public void SetSpace(bool down)
    {
        spaceDown = down;
        if (panning) return; // the closed hand stays until the drag ends
        Cursor = IdleCursor;
    }

    /// <summary>Open hand when a drag would pan (Space held or the pan tool), else the cross.</summary>
    Cursor IdleCursor => spaceDown || Editor.Tool == Tool.Pan ? HandCursors.Open : HandCursors.Cross;

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        isPointerInside = true;
        lastPointerPos = e.GetPosition(this);
        shiftDown = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var pt = e.GetCurrentPoint(this);
        var pos = pt.Position;
        lastPointerPos = pos;
        isPointerInside = true;
        shiftDown = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var (wx, wy) = ToWorld(pos);
        var kind = pt.Properties.PointerUpdateKind;

        // A floating block is put down with a left click, whatever the tool (Space/middle button still pan).
        if (floating != null && !floatingDrag && kind == PointerUpdateKind.LeftButtonPressed && !spaceDown)
        {
            FollowPointer(wx, wy);
            PlaceFloating();
            e.Handled = true;
            return;
        }

        // Pressing inside the selection with the select tool gets ready to move it; it is lifted once the mouse moves
        // (so a plain click changes nothing) and put down when the button is released.
        if (kind == PointerUpdateKind.LeftButtonPressed && !spaceDown && Editor.Tool == Tool.Select && Anchor == null && floating == null &&
            Editor.Selection is { } sel && HitHandle(pos) < 0 &&
            wx >= sel.X && wx < sel.X + sel.W && wy >= sel.Y && wy < sel.Y + sel.H)
        {
            pendingMove = (sel, wx, wy);
            Capture(e.Pointer);
            e.Handled = true;
            return;
        }

        if (kind == PointerUpdateKind.MiddleButtonPressed || spaceDown || Editor.Tool == Tool.Pan)
        {
            panning = true;
            Cursor = HandCursors.Closed; // grabbing the board
            panStart = pos;
            panCamX = CamX;
            panCamY = CamY;
            Capture(e.Pointer);
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        bool right = kind == PointerUpdateKind.RightButtonPressed;
        if (right && CancelPlacement())
        {
            e.Handled = true;
            return;
        }

        // Grabbing a handle of the selection resizes it (select tool), instead of starting a new selection.
        if (kind == PointerUpdateKind.LeftButtonPressed && HitHandle(pos) is int handle and >= 0)
        {
            resizeHandle = handle;
            resizeFrom = resizeTo = Editor.Selection!.Value;
            Capture(e.Pointer);
            edgeTimer.Start(); // pointing at the board's edge scrolls, so the selection can grow past the screen
            Message?.Invoke($"ลากเพื่อย่อ-ขยายส่วนที่เลือก {resizeFrom.W}×{resizeFrom.H} • Shift ที่มุม = คงสัดส่วน • Esc/คลิกขวา = ยกเลิก");
            e.Handled = true;
            return;
        }

        if (right || Editor.Tool == Tool.Picker)
        {
            byte picked = Editor.Get(wx, wy);
            if (right && Editor.Tool != Tool.Picker) Editor.EraseCode = picked; else Editor.ActiveCode = picked;
            // Message first: the ColorsPicked handler may add to it (colour not usable, back to previous tool).
            Message?.Invoke($"ดูดสีที่ (X:{Editor.Mod(wx, Editor.Width)}, Y:{Editor.Mod(wy, Editor.Height)}): รหัส {picked}" +
                            (right && Editor.Tool != Tool.Picker ? " → สีลบ" : " → สีวาด"));
            ColorsPicked?.Invoke();
            e.Handled = true;
            return;
        }
        if (kind != PointerUpdateKind.LeftButtonPressed) return;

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
                e.Handled = true;
                return;
        }

        if (IsShapeTool(Editor.Tool))
        {
            if (Anchor == null)
            {
                if (Editor.Tool == Tool.Select) Editor.Selection = null;
                StartPlacement(wx, wy);
                Capture(e.Pointer);
            }
            else CommitPlacement(wx, wy);
            e.Handled = true;
            return;
        }

        // Freehand tools draw while the button is held.
        drawing = true;
        strokeLast = (wx, wy);
        Capture(e.Pointer);
        edgeTimer.Start();
        Editor.PushUndo();
        StrokeTo(wx, wy);
        e.Handled = true;
    }

    void StrokeTo(int wx, int wy)
    {
        byte code = Editor.Tool == Tool.Eraser ? Editor.EraseCode : Editor.ActiveCode;
        // Join to the previous point so fast strokes have no gaps.
        Editor.Line(Editor.D.Cells, strokeLast.X, strokeLast.Y, wx, wy, code, Editor.Tool == Tool.Dither);
        strokeLast = (wx, wy);
        Render();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pt = e.GetCurrentPoint(this);
        var pos = pt.Position;
        lastPointerPos = pos;
        isPointerInside = true;
        shiftDown = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        var (wx, wy) = ToWorld(pos);
        bool moved = (wx, wy) != LastWorld;
        LastWorld = (wx, wy);
        hasHover = true;
        CursorMoved?.Invoke(Editor.Mod(wx, Editor.Width), Editor.Mod(wy, Editor.Height));
        if (moved) ViewChanged?.Invoke();

        if (panning)
        {
            CamX = panCamX - (int)((pos.X - panStart.X) * Dpi / Zoom);
            CamY = panCamY - (int)((pos.Y - panStart.Y) * Dpi / Zoom);
            if (floating != null) { var (fx, fy) = ToWorld(pos); FollowPointer(fx, fy); }
            Render();
            return;
        }
        if (pendingMove is { } pm)
        {
            if ((wx, wy) != (pm.X, pm.Y)) StartMove(wx, wy, e.Pointer);
            return;
        }
        if (resizeHandle >= 0)
        {
            if (!moved) return;
            resizeTo = ResizedRect(wx, wy);
            Message?.Invoke($"ส่วนที่เลือก {resizeFrom.W}×{resizeFrom.H} → {resizeTo.W}×{resizeTo.H} เข็ม — ปล่อยเมาส์เพื่อย่อ-ขยาย • Shift ที่มุม = คงสัดส่วน • Esc = ยกเลิก");
            InvalidateVisual();
            return;
        }
        // Resize arrows over the selection's handles
        if (!drawing && !panning && Anchor == null && floating == null && Editor.Tool == Tool.Select && !spaceDown)
        {
            int over = HitHandle(pos);
            bool inside = Editor.Selection is { } hs && wx >= hs.X && wx < hs.X + hs.W && wy >= hs.Y && wy < hs.Y + hs.H;
            Cursor = over >= 0 ? HandleCursor(over) : inside ? HandCursors.SizeAll : HandCursors.Cross;
        }
        if (!moved) return;

        if (floating != null)
        {
            FollowPointer(wx, wy);
            Render();
        }
        else if (Anchor != null)
        {
            if (pt.Properties.IsLeftButtonPressed) anchorDragged = true;
            UpdatePlacement(wx, wy);
        }
        else if (drawing) StrokeTo(wx, wy);
        else InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var pt = e.GetCurrentPoint(this);
        var pos = pt.Position;
        lastPointerPos = pos;
        shiftDown = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        if (panning)
        {
            panning = false;
            Cursor = IdleCursor; // open hand again (or the cross after a middle-button drag)
            ReleaseCapture();
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (pt.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonReleased) return;

        if (pendingMove != null)
        {
            // Just a click inside the selection: nothing moved.
            pendingMove = null;
            ReleaseCapture();
            e.Handled = true;
            return;
        }

        if (floating != null && floatingDrag)
        {
            var (ux, uy) = ToWorld(pos);
            FollowPointer(ux, uy);
            PlaceFloating();
            e.Handled = true;
            return;
        }

        if (resizeHandle >= 0)
        {
            var to = resizeTo;
            var from = resizeFrom;
            CancelResize();
            if (to != from && Editor.ResizeSelection(to))
                Message?.Invoke($"ย่อ-ขยายส่วนที่เลือก {from.W}×{from.H} → {to.W}×{to.H} เข็ม แล้ว • Ctrl+Z = ย้อนกลับ");
            e.Handled = true;
            return;
        }

        if (Anchor != null)
        {
            // Press-drag-release still works; a plain click leaves the shape waiting for the second click.
            var (wx, wy) = ToWorld(pos);
            if (anchorDragged && (wx, wy) != Anchor) CommitPlacement(wx, wy);
            ReleaseCapture();
            e.Handled = true;
            return;
        }
        if (!drawing) return;
        drawing = false;
        StopEdgeScroll();
        ReleaseCapture();
        Editor.NotifyChanged();
        e.Handled = true;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        isPointerInside = false;
        hasHover = false;
        InvalidateVisual();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var pos = e.GetPosition(this);
        lastPointerPos = pos;
        shiftDown = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        int dirY = Math.Sign(e.Delta.Y);
        int dirX = Math.Sign(e.Delta.X);
        if (dirY != 0)
        {
            int step = (int)Math.Max(1, 60 / Zoom) * dirY;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) PanBy(-step, 0);
            else if (e.KeyModifiers.HasFlag(KeyModifiers.Control)) PanBy(0, -step);
            else ZoomBy(dirY, 6, pos);
        }
        else if (dirX != 0)
        {
            int step = (int)Math.Max(1, 60 / Zoom) * dirX;
            PanBy(-step, 0);
        }
        e.Handled = true;
    }

    // ---- edge auto-scroll -------------------------------------------------------------------

    void StopEdgeScroll()
    {
        if (!drawing && Anchor == null && floating == null && resizeHandle < 0) edgeTimer.Stop();
    }

    void OnEdgeTick(object? sender, EventArgs e)
    {
        if ((!drawing && Anchor == null && floating == null && resizeHandle < 0) || panning || spaceDown || !IsEffectivelyVisible || !isPointerInside) return;
        var p = lastPointerPos;
        // Only scroll while the pointer is inside the canvas near an edge, not when it has left for the toolbar.
        if (p.X < 0 || p.Y < 0 || p.X > Bounds.Width || p.Y > Bounds.Height) return;
        int dx = p.X < EdgeBand ? -1 : p.X > Bounds.Width - EdgeBand ? 1 : 0;
        int dy = p.Y < EdgeBand ? -1 : p.Y > Bounds.Height - EdgeBand ? 1 : 0;
        if (dx == 0 && dy == 0) return;
        int step = (int)Math.Max(1, 6 / Zoom);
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
