namespace NtcWT.Core;

/// <summary>An opened or new pattern as the editor holds it.</summary>
public sealed class PatternDocument
{
    public required Design Design { get; set; }
    public required MdSettings Settings { get; set; }

    /// <summary>
    /// True when the design holds the machine's storage rows directly (one drawn row = one machine row, full
    /// storage width) instead of a logical design that is expanded through the feeder masks. Used for files the
    /// logical view cannot reproduce exactly, e.g. Mode 3 files with stitches past the declared width or
    /// Mode 1 files saved without feeder masks.
    /// </summary>
    public bool RawRows { get; set; }
}

public static class PatternFile
{
    /// <summary>
    /// Opens .MD/.WAC bytes. Uses the logical design when compiling it again reproduces the file exactly,
    /// otherwise falls back to raw machine rows so no stitch is lost.
    /// </summary>
    public static PatternDocument Open(byte[] bytes)
    {
        var raster = MdCodec.DecodeFile(bytes);
        var settings = raster.Settings ?? MdCodec.ParseHeaderSettings(raster.Header);

        try
        {
            var logical = MdCodec.LoadLogicalDesign(raster);
            var again = MdCodec.Compile(logical, settings);
            if (again.Width == raster.Width && again.Cells.AsSpan().SequenceEqual(raster.Cells))
                return new PatternDocument { Design = logical, Settings = settings };
        }
        catch (Exception e) when (e is MdFormatException or ArgumentException) { }

        var rows = Design.Blank(raster.Width, raster.Height);
        for (int y = 0; y < raster.Height; y++)
            for (int x = 0; x < raster.Width; x++)
                rows.Cells[y * raster.Width + (raster.Width - 1 - x)] = raster.Cells[y * raster.Width + x];
        return new PatternDocument { Design = rows, Settings = settings, RawRows = true };
    }

    public static CompiledPattern Compile(PatternDocument doc) =>
        doc.RawRows ? CompileRawRows(doc.Design, doc.Settings) : MdCodec.Compile(doc.Design, doc.Settings);

    /// <summary>True when <paramref name="fileName"/> fits the knitting machine's 8.3 ASCII limits (≤ 11 chars, non-space printable ASCII).</summary>
    public static bool IsMachineFriendlyFileName(string fileName) =>
        fileName.Length is > 0 and <= 11 && fileName.All(c => c is > ' ' and <= '~');

    /// <summary>
    /// Compiles <paramref name="doc"/> for <paramref name="path"/> (applying <paramref name="headerName"/> and today's
    /// date when edited or new) and writes it via <see cref="SafeFile.WriteVerified"/>.
    /// </summary>
    public static CompiledPattern SaveToFile(PatternDocument doc, string path, string headerName, bool dirty)
    {
        var s = doc.Settings.Clone();
        s.WacFormat = path.EndsWith(".wac", StringComparison.OrdinalIgnoreCase);
        s.PatternName = headerName;
        if (s.NeedsDateStamp(dirty)) s.StampToday();
        var result = Compile(new PatternDocument { Design = doc.Design, Settings = s, RawRows = doc.RawRows });
        SafeFile.WriteVerified(path, result.FileBytes);
        return result;
    }

    /// <summary>
    /// True when compiling turns some colour codes into MISS: only a Mode 1 logical design does that.
    /// Raw machine rows are written exactly as drawn, whatever their mode.
    /// </summary>
    public static bool DropsCodes(PatternDocument doc) => !doc.RawRows && (doc.Settings.Mode == 0 ? 1 : doc.Settings.Mode) == 1;

    /// <summary>Codes that reach the machine file unchanged for this document.</summary>
    public static IReadOnlyCollection<byte> SurvivingCodes(PatternDocument doc) =>
        DropsCodes(doc) ? Validator.UsableCodes(doc.Settings) : Palette.Codes.Select(c => c.Code).ToArray();

    /// <summary>Writes storage rows as drawn (mirrored back), keeping the opened file's header fields.</summary>
    static CompiledPattern CompileRawRows(Design d, MdSettings settings)
    {
        if (d.Width <= 0 || d.Height <= 0 || d.Width > MdCodec.MaxWidth || d.Height > MdCodec.MaxHeight)
            throw new MdFormatException($"Storage size {d.Width}×{d.Height} exceeds the {MdCodec.MaxWidth}×{MdCodec.MaxHeight} limit");
        int mode = settings.Mode == 0 ? 1 : settings.Mode;
        int feeders = Math.Max(1, settings.FeederCount);
        int storageWidth = MdCodec.CalcStorageWidth(d.Width);
        if (storageWidth > MdCodec.MaxWidth)
            throw new MdFormatException($"Storage width {storageWidth} exceeds the {MdCodec.MaxWidth}-stitch limit");

        var cells = new byte[storageWidth * d.Height];
        Array.Fill(cells, Palette.Miss);
        for (int y = 0; y < d.Height; y++)
            for (int x = 0; x < d.Width; x++)
                cells[y * storageWidth + (d.Width - 1 - x)] = d.Cells[y * d.Width + x];

        var s = settings.Clone();
        bool sameSize = s.StorageWidth == storageWidth && s.StorageHeight == d.Height;
        if (!sameSize)
        {
            s.LogicalWidth = Math.Min(s.LogicalWidth == 0 ? d.Width : s.LogicalWidth, d.Width);
            s.LogicalHeight = mode == 1 ? d.Height / feeders : d.Height;
            s.LogicalHeight2 = s.LogicalHeight;
            s.WidthFfe6 = 0;
        }
        s.StorageWidth = storageWidth;
        s.StorageHeight = d.Height;

        var header = MdCodec.BuildHeader(s);
        var (payload, stats) = MdCodec.EncodePayload(cells, storageWidth);
        var file = new byte[MdCodec.HeaderSize + payload.Length];
        header.CopyTo(file, 0);
        payload.CopyTo(file, MdCodec.HeaderSize);
        return new CompiledPattern
        {
            Header = header, Width = storageWidth, Height = d.Height, Cells = cells,
            Payload = payload, FileBytes = file, Stats = stats, Settings = s,
        };
    }
}
