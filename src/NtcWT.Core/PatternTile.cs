using System.Text.Json;

namespace NtcWT.Core;

/// <summary>
/// A small block of stitches saved from the board to fill areas with (like a pattern swatch in a paint program).
/// Cells are stitch codes, row by row, the same as <see cref="Design"/>.
/// </summary>
public sealed record PatternTile(string Name, int Width, int Height, byte[] Cells)
{
    /// <summary>The tile's code at a board position: tiles repeat from the board's origin, so separate fills line up.</summary>
    public byte At(int x, int y) => Cells[Mod(y, Height) * Width + Mod(x, Width)];

    static int Mod(int n, int m) => ((n % m) + m) % m;

    /// <summary>Why this tile can't be used, or null when it is valid.</summary>
    public string? Problem() =>
        Width < 1 || Height < 1 ? "ขนาดลวดลายต้องอย่างน้อย 1×1"
        : Width > PatternTileLibrary.MaxSide || Height > PatternTileLibrary.MaxSide
            ? $"ลวดลายใหญ่ได้ไม่เกิน {PatternTileLibrary.MaxSide}×{PatternTileLibrary.MaxSide} เข็ม"
        : Cells is null || Cells.Length != Width * Height ? "ข้อมูลลวดลายไม่ครบ"
        : Cells.Any(c => c >= Palette.Codes.Length) ? "ลวดลายมีรหัสสีที่ไม่รู้จัก"
        : null;
}

/// <summary>Area fills: a colour or a <see cref="PatternTile"/> into the touching area or every cell of one colour.</summary>
public static class TileFill
{
    /// <summary>
    /// Cell indexes to fill from (x, y): the 4-connected area of the same code (across the edges when
    /// <paramref name="wrap"/>), or every cell of that code when not <paramref name="contiguous"/>.
    /// Empty when the start is outside the board and wrapping is off.
    /// </summary>
    public static int[] Region(byte[] cells, int width, int height, int x, int y, bool contiguous, bool wrap)
    {
        if (wrap) { x = ((x % width) + width) % width; y = ((y % height) + height) % height; }
        if (x < 0 || x >= width || y < 0 || y >= height) return [];
        byte target = cells[y * width + x];
        if (!contiguous)
        {
            var all = new List<int>();
            for (int i = 0; i < cells.Length; i++) if (cells[i] == target) all.Add(i);
            return [.. all];
        }

        var seen = new bool[cells.Length];
        var found = new List<int>();
        var stack = new Stack<int>();
        int start = y * width + x;
        seen[start] = true;
        stack.Push(start);
        while (stack.Count > 0)
        {
            int i = stack.Pop();
            found.Add(i);
            int cx = i % width, cy = i / width;
            for (int k = 0; k < 4; k++)
            {
                int nx = cx + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = cy + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (wrap) { nx = (nx + width) % width; ny = (ny + height) % height; }
                else if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                int n = ny * width + nx;
                if (seen[n] || cells[n] != target) continue;
                seen[n] = true;
                stack.Push(n);
            }
        }
        return [.. found];
    }

    /// <summary>Writes <paramref name="source"/>(x, y) into each region cell; returns how many cells changed.</summary>
    public static int Apply(byte[] cells, int width, int[] region, Func<int, int, byte> source)
    {
        int changed = 0;
        foreach (int i in region)
        {
            byte v = source(i % width, i / width);
            if (cells[i] == v) continue;
            cells[i] = v;
            changed++;
        }
        return changed;
    }

    /// <summary>Whether filling the region would change anything (so an undo step is only made for a real change).</summary>
    public static bool WouldChange(byte[] cells, int width, int[] region, Func<int, int, byte> source) =>
        region.Any(i => cells[i] != source(i % width, i / width));
}

/// <summary>The saved fill patterns, kept between sessions in one JSON file.</summary>
public sealed class PatternTileLibrary
{
    public const int MaxTiles = 60;
    public const int MaxSide = 256;

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NtcWT", "fill-patterns.json");

    readonly string file;
    readonly List<PatternTile> tiles = [];

    public PatternTileLibrary(string file)
    {
        this.file = file;
        Load();
    }

    public IReadOnlyList<PatternTile> Tiles => tiles;

    sealed record Stored(int Version, List<PatternTile> Tiles);

    void Load()
    {
        tiles.Clear();
        try
        {
            if (!File.Exists(file)) return;
            var stored = JsonSerializer.Deserialize<Stored>(File.ReadAllText(file));
            // A damaged entry (hand-edited, cut-off write) is skipped; the rest still load.
            foreach (var t in stored?.Tiles ?? [])
                if (t is not null && t.Problem() == null && tiles.Count < MaxTiles) tiles.Add(t with { Name = t.Name ?? "" });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException) { }
    }

    /// <summary>Writes the file; false if the disk refused it (the tiles stay in memory for this session).</summary>
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            string tmp = file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(new Stored(1, tiles), new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, file, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Adds and saves a tile; returns why it was refused, or null.</summary>
    public string? Add(PatternTile tile)
    {
        if (tile.Problem() is { } problem) return problem;
        if (tiles.Count >= MaxTiles) return $"เก็บลวดลายได้ไม่เกิน {MaxTiles} แบบ — ลบแบบที่ไม่ใช้ก่อน (คลิกขวาที่ลวดลาย)";
        tiles.Add(tile);
        Save();
        return null;
    }

    public void Remove(int index)
    {
        if (index < 0 || index >= tiles.Count) return;
        tiles.RemoveAt(index);
        Save();
    }

    public void Rename(int index, string name)
    {
        if (index < 0 || index >= tiles.Count) return;
        tiles[index] = tiles[index] with { Name = name };
        Save();
    }

    /// <summary>"ลวดลาย N" with the first N not already used.</summary>
    public string NextName()
    {
        for (int n = 1; ; n++)
        {
            string name = $"ลวดลาย {n}";
            if (!tiles.Any(t => t.Name == name)) return name;
        }
    }
}
