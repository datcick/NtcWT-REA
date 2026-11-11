namespace NtcWT.Core;

public enum Tool { Pencil, Line, Rect, RectFill, Ellipse, EllipseFill, Diamond, Fill, Dither, Select, Picker, Replace, Eraser, Pan }

public enum DitherMode { Checker, Rib2, Twill, Dot25 }

public readonly record struct SelectionRect(int X, int Y, int W, int H);

/// <summary>Document, undo history and all pixel operations (no UI code, so it is tested in NtcWT.Tests).</summary>
public sealed class Editor
{
    public PatternDocument Doc { get; private set; }
    public string? FilePath { get; set; }

    static long nextStateId;
    static long NewStateId() => Interlocked.Increment(ref nextStateId);

    bool dirty;
    long currentStateId = NewStateId();
    long? cleanStateId;
    bool hasPendingUndoEdit;

    public bool Dirty
    {
        get => dirty;
        set
        {
            dirty = value;
            hasPendingUndoEdit = false;
            cleanStateId = value ? null : currentStateId;
        }
    }

    /// <summary>
    /// True when the header name came from a file or the user typed it; false for new, sample and imported patterns,
    /// whose placeholder name ("NEW.MD", sample names) is replaced by the file name on the first save.
    /// </summary>
    public bool HeaderNameExplicit { get; set; }

    public byte ActiveCode { get; set; } = 1;
    public byte EraseCode { get; set; } = Palette.Miss;
    public Tool Tool { get; set; } = Tool.Pencil;
    public int BrushSize { get; set; } = 1;
    public DitherMode Dither { get; set; } = DitherMode.Checker;
    public bool WrapAround { get; set; } = true;

    public SelectionRect? Selection { get; set; }
    Design? clipboard;

    /// <summary>One undo step: the stitches, the machine settings (F2/F3 changes undo too) and the state identity for clean-state tracking.</summary>
    internal readonly record struct Snapshot(Design Design, MdSettings Settings, long StateId);

    // Not readonly: switching tabs swaps in the other document's history (SwitchTo).
    List<Snapshot> undo = [];
    List<Snapshot> redo = [];

    public event Action? Changed;

    /// <summary>Raised when the design array is swapped (open, undo, resize…), so views drop anything built on the old one.</summary>
    public event Action? DesignReplaced;

    public Editor()
    {
        var settings = new MdSettings { PatternName = "JACQ3C.MD", Mode = 1, Gauge = 20, Needles = 1920, FeederCount = 3 };
        settings.KnitMasks[0] = 0b001; settings.KnitMasks[1] = 0b010; settings.KnitMasks[2] = 0b100;
        settings.TuckMasks[0] = 0b010; settings.TuckMasks[1] = 0b100; settings.TuckMasks[2] = 0b001;
        Doc = new PatternDocument { Design = Design.Blank(48, 36), Settings = settings };
        cleanStateId = currentStateId;
    }

    public Design D => Doc.Design;
    public int Width => D.Width;
    public int Height => D.Height;

    public void NotifyChanged(bool dirty = true)
    {
        if (dirty)
        {
            if (!hasPendingUndoEdit) cleanStateId = null;
            this.dirty = true;
        }
        hasPendingUndoEdit = false;
        Changed?.Invoke();
    }

    public void ReplaceDocument(PatternDocument doc, string? path)
    {
        // Undo history belongs to the previous document: undoing into it would put the old pattern under the
        // new file name, and the next save would overwrite the new file with it.
        lift = null;
        undo.Clear();
        redo.Clear();
        Doc = doc;
        FilePath = path;
        HeaderNameExplicit = path != null;
        Selection = null;
        currentStateId = NewStateId();
        cleanStateId = currentStateId;
        dirty = false;
        hasPendingUndoEdit = false;
        DesignReplaced?.Invoke();
        Changed?.Invoke();
    }

    // ---- several open documents (tabs) ------------------------------------------------------

    /// <summary>
    /// Everything that belongs to one open document: the pattern, its file, unsaved state, selection and its own
    /// undo/redo history. Drawing settings (tool, colours, brush) are not in it — they stay the same across tabs.
    /// </summary>
    public sealed class DocumentState
    {
        internal PatternDocument Doc = null!;
        internal string? FilePath;
        internal bool Dirty, HeaderNameExplicit;
        internal SelectionRect? Selection;
        internal List<Snapshot> Undo = [], Redo = [];
        internal long StateId;
        internal long? CleanStateId;

        public PatternDocument Document => Doc;
        public string? Path => FilePath;
        public bool IsDirty => Dirty;
        public bool NameExplicit => HeaderNameExplicit;
    }

    /// <summary>A document that is not on the board yet (a tab opened in the background).</summary>
    public static DocumentState NewDocument(PatternDocument doc, string? path, bool dirty = false, bool? headerNameExplicit = null)
    {
        long id = NewStateId();
        return new()
        {
            Doc = doc, FilePath = path, Dirty = dirty,
            HeaderNameExplicit = headerNameExplicit ?? path != null,
            StateId = id, CleanStateId = dirty ? null : id,
        };
    }

    /// <summary>Puts <paramref name="next"/> on the board and returns the document that was there, untouched.</summary>
    public DocumentState SwitchTo(DocumentState next)
    {
        var current = new DocumentState
        {
            Doc = Doc, FilePath = FilePath, Dirty = dirty, HeaderNameExplicit = HeaderNameExplicit,
            Selection = Selection, Undo = undo, Redo = redo,
            StateId = currentStateId, CleanStateId = cleanStateId,
        };
        lift = null;
        hasPendingUndoEdit = false;
        Doc = next.Doc;
        FilePath = next.FilePath;
        HeaderNameExplicit = next.HeaderNameExplicit;
        Selection = next.Selection;
        undo = next.Undo;
        redo = next.Redo;
        currentStateId = next.StateId;
        cleanStateId = next.CleanStateId;
        dirty = currentStateId != cleanStateId;
        DesignReplaced?.Invoke();
        Changed?.Invoke();
        return current;
    }

    public void SetDesign(Design d)
    {
        Doc.Design = d;
        Selection = null;
        DesignReplaced?.Invoke();
    }

    // ---- undo -----------------------------------------------------------------------------

    static Design Copy(Design d) => new(d.Width, d.Height, (byte[])d.Cells.Clone());

    Snapshot Take() => new(Copy(D), Doc.Settings.Clone(), currentStateId);

    void Restore(Snapshot s)
    {
        Doc.Settings = s.Settings;
        SetDesign(s.Design);
    }

    public void PushUndo()
    {
        lift = null; // any other change ends a move that could still be put back
        int max = Width * Height > 1_000_000 ? 5 : 40;
        undo.Add(Take());
        while (undo.Count > max) undo.RemoveAt(0);
        currentStateId = NewStateId();
        hasPendingUndoEdit = true;
        redo.Clear();
    }

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    public void Undo()
    {
        lift = null;
        if (undo.Count == 0) return;
        var prev = undo[^1];
        redo.Add(Take());
        undo.RemoveAt(undo.Count - 1);
        currentStateId = prev.StateId;
        hasPendingUndoEdit = false;
        dirty = currentStateId != cleanStateId;
        Restore(prev);
        Changed?.Invoke();
    }

    public void Redo()
    {
        lift = null;
        if (redo.Count == 0) return;
        var next = redo[^1];
        undo.Add(Take());
        redo.RemoveAt(redo.Count - 1);
        currentStateId = next.StateId;
        hasPendingUndoEdit = false;
        dirty = currentStateId != cleanStateId;
        Restore(next);
        Changed?.Invoke();
    }

    /// <summary>
    /// Machine settings change (F2, F3) as one undo step, including a new pattern size if <paramref name="width"/>
    /// / <paramref name="height"/> differ from the current one.
    /// </summary>
    public void ChangeSettings(Action<MdSettings> apply, int? width = null, int? height = null)
    {
        PushUndo();
        apply(Doc.Settings);
        int nw = width ?? Width, nh = height ?? Height;
        if (nw != Width || nh != Height) Resize(nw, nh, undoStep: false);
        NotifyChanged();
    }

    // ---- pixel helpers -------------------------------------------------------------------

    public static int Mod(int n, int m) => ((n % m) + m) % m;

    public byte Get(int x, int y) => D.Cells[Mod(y, Height) * Width + Mod(x, Width)];

    public void Set(byte[] buf, int x, int y, byte code)
    {
        if (WrapAround) { x = Mod(x, Width); y = Mod(y, Height); }
        else if (x < 0 || x >= Width || y < 0 || y >= Height) return;
        buf[y * Width + x] = code;
    }

    byte DitherValue(int x, int y, byte code) => Dither switch
    {
        DitherMode.Checker => ((x + y) & 1) == 0 ? code : EraseCode,
        DitherMode.Rib2 => (x & 1) == 0 ? code : EraseCode,
        DitherMode.Twill => Mod(x + y, 3) == 0 ? code : EraseCode,
        DitherMode.Dot25 => (x & 1) == 0 && (y & 1) == 0 ? code : EraseCode,
        _ => code,
    };

    /// <summary>
    /// Offsets from the centre stitch that a brush of <paramref name="size"/> covers: odd sizes are centred, even
    /// sizes reach one stitch further right and down, so a size-N brush is always exactly N×N.
    /// </summary>
    public static (int Lo, int Hi) BrushReach(int size)
    {
        int lo = -((Math.Max(size, 1) - 1) / 2);
        return (lo, lo + Math.Max(size, 1) - 1);
    }

    public void Brush(byte[] buf, int cx, int cy, byte code, bool dither)
    {
        var (lo, hi) = BrushReach(BrushSize);
        for (int dy = lo; dy <= hi; dy++)
            for (int dx = lo; dx <= hi; dx++)
            {
                int px = cx + dx, py = cy + dy;
                Set(buf, px, py, dither ? DitherValue(Mod(px, Width), Mod(py, Height), code) : code);
            }
    }

    public void Line(byte[] buf, int x0, int y0, int x1, int y1, byte code, bool dither = false)
    {
        int dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;
        while (true)
        {
            Brush(buf, x0, y0, code, dither);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 > -dy) { err -= dy; x0 += sx; }
            if (e2 < dx) { err += dx; y0 += sy; }
        }
    }

    /// <summary>Code for a filled area at (x, y): the fill pattern's stitch at that board position, else <paramref name="code"/>.</summary>
    byte AreaCode(PatternTile? tile, int x, int y, byte code) => tile?.At(Mod(x, Width), Mod(y, Height)) ?? code;

    /// <param name="tile">Filled shapes only: fill with this pattern instead of <paramref name="code"/>.</param>
    public void Rect(byte[] buf, int x0, int y0, int x1, int y1, byte code, bool filled, PatternTile? tile = null)
    {
        int minX = Math.Min(x0, x1), maxX = Math.Max(x0, x1), minY = Math.Min(y0, y1), maxY = Math.Max(y0, y1);
        if (filled)
        {
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++) Set(buf, x, y, AreaCode(tile, x, y, code));
            return;
        }
        for (int x = minX; x <= maxX; x++) { Set(buf, x, minY, code); Set(buf, x, maxY, code); }
        for (int y = minY; y <= maxY; y++) { Set(buf, minX, y, code); Set(buf, maxX, y, code); }
    }

    /// <summary>
    /// Draws a shape that fits the box between two corner stitches. `inside(nx, ny)` gets the stitch centre in
    /// box-relative coordinates (-1..1). Outlines keep only stitches with a 4-neighbour outside the shape,
    /// which gives a clean one-stitch edge at any size.
    /// </summary>
    void BoxShape(byte[] buf, int x0, int y0, int x1, int y1, byte code, bool filled, Func<double, double, bool> inside, PatternTile? tile = null)
    {
        int minX = Math.Min(x0, x1), maxX = Math.Max(x0, x1), minY = Math.Min(y0, y1), maxY = Math.Max(y0, y1);
        double cx = (minX + maxX + 1) / 2.0, cy = (minY + maxY + 1) / 2.0;
        double rx = (maxX - minX + 1) / 2.0, ry = (maxY - minY + 1) / 2.0;
        bool In(int x, int y) => x >= minX && x <= maxX && y >= minY && y <= maxY && inside((x + 0.5 - cx) / rx, (y + 0.5 - cy) / ry);

        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                if (!In(x, y)) continue;
                if (filled) Set(buf, x, y, AreaCode(tile, x, y, code));
                else if (!In(x - 1, y) || !In(x + 1, y) || !In(x, y - 1) || !In(x, y + 1)) Set(buf, x, y, code);
            }
    }

    public void EllipseBox(byte[] buf, int x0, int y0, int x1, int y1, byte code, bool filled, PatternTile? tile = null) =>
        BoxShape(buf, x0, y0, x1, y1, code, filled, (nx, ny) => nx * nx + ny * ny <= 1.0001, tile);

    public void DiamondBox(byte[] buf, int x0, int y0, int x1, int y1, byte code, PatternTile? tile = null) =>
        BoxShape(buf, x0, y0, x1, y1, code, true, (nx, ny) => Math.Abs(nx) + Math.Abs(ny) <= 1.0001, tile);

    // ---- whole-pattern operations ------------------------------------------------------

    /// <summary>Pattern the fill tool uses instead of the drawing colour; null = fill with the drawing colour.</summary>
    public PatternTile? FillTile { get; set; }

    /// <summary>
    /// Fills from (x, y) with the drawing colour or <see cref="FillTile"/>: the touching area of the same colour
    /// (Tool.Fill) or every cell of that colour on the board (Tool.Replace). Returns the cells changed.
    /// </summary>
    public int FillAt(int x, int y, bool contiguous)
    {
        var region = TileFill.Region(D.Cells, Width, Height, x, y, contiguous, WrapAround);
        Func<int, int, byte> source = FillTile is { } tile ? tile.At : (_, _) => ActiveCode;
        if (!TileFill.WouldChange(D.Cells, Width, region, source)) return 0;
        PushUndo();
        int changed = TileFill.Apply(D.Cells, Width, region, source);
        NotifyChanged();
        return changed;
    }

    /// <summary>The selected block as a fill pattern (null without a selection).</summary>
    public PatternTile? SelectionAsTile(string name)
    {
        if (Selection is not { } s) return null;
        var c = new byte[s.W * s.H];
        for (int y = 0; y < s.H; y++)
            for (int x = 0; x < s.W; x++) c[y * s.W + x] = Get(s.X + x, s.Y + y);
        return new PatternTile(name, s.W, s.H, c);
    }

    public void Shift(int dx, int dy)
    {
        PushUndo();
        var next = new byte[Width * Height];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                next[y * Width + x] = D.Cells[Mod(y - dy, Height) * Width + Mod(x - dx, Width)];
        SetDesign(new Design(Width, Height, next));
        NotifyChanged();
    }

    public void Flip(bool horizontal)
    {
        PushUndo();
        var next = new byte[Width * Height];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                next[y * Width + x] = D.Cells[(horizontal ? y : Height - 1 - y) * Width + (horizontal ? Width - 1 - x : x)];
        SetDesign(new Design(Width, Height, next));
        NotifyChanged();
    }

    public void Clear()
    {
        PushUndo();
        Array.Fill(D.Cells, Palette.Miss);
        DesignReplaced?.Invoke();
        NotifyChanged();
    }

    public void Resize(int nw, int nh, bool undoStep = true)
    {
        nw = Math.Clamp(nw, 1, MdCodec.MaxWidth);
        nh = Math.Clamp(nh, 1, MdCodec.MaxHeight);
        if (nw == Width && nh == Height) return;
        if (undoStep) PushUndo();
        var next = Design.Blank(nw, nh);
        for (int y = 0; y < Math.Min(nh, Height); y++)
            Array.Copy(D.Cells, y * Width, next.Cells, y * nw, Math.Min(nw, Width));
        SetDesign(next);
        if (undoStep) NotifyChanged();
    }

    // ---- selection / clipboard ---------------------------------------------------------

    public bool Copy()
    {
        if (Selection is not { } s) return false;
        var c = new byte[s.W * s.H];
        for (int y = 0; y < s.H; y++)
            for (int x = 0; x < s.W; x++) c[y * s.W + x] = Get(s.X + x, s.Y + y);
        clipboard = new Design(s.W, s.H, c);
        return true;
    }

    /// <summary>
    /// Puts <paramref name="picture"/> onto the board at its own size (1 cell = 1 stitch) with its top-left corner at
    /// (<paramref name="atX"/>, <paramref name="atY"/>). The board keeps its size: what falls outside is cut off (never
    /// wrapped round, unlike drawing). Cells where <paramref name="keep"/> is false (transparent in the picture) are left
    /// as they were. One undo step; the placed area becomes the selection and the clipboard, so Ctrl+V puts it
    /// elsewhere too. Returns the number of stitches written.
    /// </summary>
    /// <param name="undoStep">False to finish a move started with <see cref="LiftSelection"/> (same undo step).</param>
    /// <param name="setClipboard">False when moving a block: what was copied before stays on the clipboard.</param>
    public int Stamp(Design picture, bool[]? keep, int atX, int atY, bool undoStep = true, bool setClipboard = true)
    {
        if (!undoStep) lift = null; // the move is done: Ctrl+Z undoes it from now on
        int x0 = Math.Max(0, atX), y0 = Math.Max(0, atY);
        int x1 = Math.Min(Width, atX + picture.Width), y1 = Math.Min(Height, atY + picture.Height);
        if (x0 >= x1 || y0 >= y1)
        {
            if (!undoStep) NotifyChanged(); // a move that ends off the board still changed it (the block was lifted)
            return 0;
        }
        if (undoStep) PushUndo();
        int written = 0;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                int i = (y - atY) * picture.Width + (x - atX);
                if (keep != null && !keep[i]) continue;
                D.Cells[y * Width + x] = picture.Cells[i];
                written++;
            }
        if (setClipboard) clipboard = picture;
        Selection = new SelectionRect(x0, y0, x1 - x0, y1 - y0);
        NotifyChanged();
        return written;
    }

    /// <summary>The block last copied (or placed), for Ctrl+V; null when nothing was copied yet.</summary>
    public Design? Clipboard => clipboard;

    /// <summary>
    /// Takes the selected block off the board to move it: one undo step, the area becomes the erase colour, and the
    /// block is returned for placing with <c>Stamp(..., undoStep: false, setClipboard: false)</c> — so the whole move
    /// undoes at once. While it is lifted there is no selection (Delete, fill… have nothing to act on), and
    /// <see cref="CancelLift"/> puts it back as if nothing happened.
    /// </summary>
    public Design? LiftSelection()
    {
        if (Selection is not { } s) return null;
        var c = new byte[s.W * s.H];
        for (int y = 0; y < s.H; y++)
            for (int x = 0; x < s.W; x++) c[y * s.W + x] = Get(s.X + x, s.Y + y);
        var savedRedo = redo.ToList();
        long? savedCleanStateId = cleanStateId;
        PushUndo();
        for (int y = 0; y < s.H; y++)
            for (int x = 0; x < s.W; x++) Set(D.Cells, s.X + x, s.Y + y, EraseCode);
        Selection = null;
        lift = new LiftState(s, savedCleanStateId, savedRedo, undo, undo.Count);
        return new Design(s.W, s.H, c);
    }

    /// <summary>What <see cref="CancelLift"/> needs to undo a lift without a trace.</summary>
    sealed record LiftState(SelectionRect Selection, long? CleanStateId, List<Snapshot> Redo, List<Snapshot> UndoList, int UndoCount);

    /// <summary>The block lifted by <see cref="LiftSelection"/>, still not put down; null otherwise.</summary>
    LiftState? lift;

    /// <summary>
    /// A move dropped before it was put down (Esc): the board, selection, unsaved state and redo history go back to
    /// how they were before <see cref="LiftSelection"/>, and no undo or redo step is left behind. False when nothing
    /// is lifted (or something else changed the board since).
    /// </summary>
    public bool CancelLift()
    {
        var l = lift;
        lift = null;
        if (l == null || !ReferenceEquals(undo, l.UndoList) || undo.Count != l.UndoCount || undo.Count == 0) return false;
        var prev = undo[^1];
        undo.RemoveAt(undo.Count - 1);
        redo = l.Redo;
        cleanStateId = l.CleanStateId;
        currentStateId = prev.StateId;
        dirty = currentStateId != cleanStateId;
        hasPendingUndoEdit = false;
        Restore(prev);
        Selection = l.Selection;
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Scales what is in the selection to <paramref name="target"/> (nearest stitch — stitch codes are never blended):
    /// the old area becomes the erase colour, the scaled block is written into the new rectangle (cut at the pattern's
    /// edge), and the new rectangle becomes the selection. One undo step. False without a selection or for an empty
    /// target.
    /// </summary>
    public bool ResizeSelection(SelectionRect target)
    {
        if (Selection is not { } s || target.W < 1 || target.H < 1) return false;
        var src = new byte[s.W * s.H];
        for (int y = 0; y < s.H; y++)
            for (int x = 0; x < s.W; x++) src[y * s.W + x] = Get(s.X + x, s.Y + y);

        PushUndo();
        for (int y = 0; y < s.H; y++)
            for (int x = 0; x < s.W; x++) Set(D.Cells, s.X + x, s.Y + y, EraseCode);
        for (int y = 0; y < target.H; y++)
        {
            int py = target.Y + y;
            if (py < 0 || py >= Height) continue;
            int sy = (int)((long)y * s.H / target.H);
            for (int x = 0; x < target.W; x++)
            {
                int px = target.X + x;
                if (px < 0 || px >= Width) continue;
                D.Cells[py * Width + px] = src[sy * s.W + (int)((long)x * s.W / target.W)];
            }
        }
        // The selection is what landed on the board.
        int x0 = Math.Max(0, target.X), y0 = Math.Max(0, target.Y);
        int x1 = Math.Min(Width, target.X + target.W), y1 = Math.Min(Height, target.Y + target.H);
        Selection = x0 < x1 && y0 < y1 ? new SelectionRect(x0, y0, x1 - x0, y1 - y0) : null;
        NotifyChanged();
        return true;
    }

    public bool Paste(int atX, int atY)
    {
        if (clipboard is not { } c) return false;
        PushUndo();
        for (int y = 0; y < c.Height; y++)
            for (int x = 0; x < c.Width; x++) Set(D.Cells, atX + x, atY + y, c.Cells[y * c.Width + x]);
        Selection = new SelectionRect(atX, atY, c.Width, c.Height);
        NotifyChanged();
        return true;
    }

    /// <summary>Fills the selected block with <paramref name="code"/>, or with <see cref="FillTile"/> when <paramref name="usePattern"/>.</summary>
    public bool FillSelection(byte code, bool usePattern = false)
    {
        if (Selection is not { } s) return false;
        PushUndo();
        Rect(D.Cells, s.X, s.Y, s.X + s.W - 1, s.Y + s.H - 1, code, true, usePattern ? FillTile : null);
        NotifyChanged();
        return true;
    }

    // ---- sample patterns -----------------------------------------------------------------

    public static readonly (string Key, string Label)[] Samples =
    [
        ("jacquard-3c", "ลาย Seamless Jacquard 4 ทิศ (48×36)"),
        ("argyle", "ลาย Seamless Argyle Diamond (64×64)"),
        ("houndstooth", "ลาย Seamless Houndstooth (32×32)"),
        ("letter-l", "ลาย Letter L (Mode 2, 100×60)"),
        ("blank-large", "ตารางว่างขนาดใหญ่ 1,872×1,000"),
    ];

    public void LoadSample(string key)
    {
        int w = 48, h = 36, mode = 1;
        string name = "JACQ3C.MD";
        switch (key)
        {
            case "argyle": w = 64; h = 64; name = "ARGYLE.MD"; break;
            case "houndstooth": w = 32; h = 32; name = "HOUNDS.MD"; break;
            case "letter-l": w = 100; h = 60; mode = 2; name = "LETTERL.MD"; break;
            case "blank-large": w = 1872; h = 1000; name = "LARGE.MD"; break;
        }
        var d = Design.Blank(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                ref byte c = ref d.Cells[y * w + x];
                switch (key)
                {
                    case "jacquard-3c":
                        double v = (Math.Sin(x * 0.26) + Math.Cos(y * 0.35)) * 0.5;
                        c = v > 0.3 ? (byte)1 : v < -0.3 ? (byte)2 : ((x + y) & 2) != 0 ? (byte)3 : Palette.Miss;
                        break;
                    case "argyle":
                        int dist = Math.Abs(x % 32 - 16) + Math.Abs(y % 32 - 16);
                        c = dist <= 4 ? (byte)3 : dist == 16 ? (byte)1 : (byte)2;
                        break;
                    case "houndstooth":
                        int rx = x % 8, ry = y % 8;
                        c = (rx < 4 && ry < 4) || (rx >= 4 && ry >= 4 && ((rx + ry) & 1) != 0) ? (byte)1 : Palette.Miss;
                        break;
                    case "letter-l":
                        c = (x >= 15 && x < 25 && y >= 10 && y < 50) || (x >= 15 && x < 45 && y >= 40 && y < 50) ? (byte)1 : Palette.Miss;
                        break;
                }
            }

        var s = Doc.Settings.CloneForNewDesign();
        s.PatternName = name;
        s.Mode = mode;
        s.WacFormat = false;
        // Samples are drawn for a fixed setup; don't inherit the feeder count of whatever was open before.
        if (mode == 2) s.FeederCount = 2;
        else
        {
            s.FeederCount = 3;
            s.CTable = null;
            s.KnitMasks = new uint[MdSettings.MaxFeeders];
            s.TuckMasks = new uint[MdSettings.MaxFeeders];
            s.KnitMasks[0] = 0b001; s.KnitMasks[1] = 0b010; s.KnitMasks[2] = 0b100;
            s.TuckMasks[0] = 0b010; s.TuckMasks[1] = 0b100; s.TuckMasks[2] = 0b001;
        }
        ReplaceDocument(new PatternDocument { Design = d, Settings = s }, null);
        Dirty = true;
    }
}
