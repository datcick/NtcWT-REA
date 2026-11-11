using NtcWT.Core;

// Dependency-free test runner: `dotnet run --project tests/NtcWT.Tests`. Exit code 1 on any failure.
int passed = 0, failed = 0, skipped = 0;

void Test(string name, Action body)
{
    try { body(); passed++; Console.WriteLine($"  ✓ {name}"); }
    catch (Exception e) { failed++; Console.WriteLine($"  ✗ {name}\n      {e.Message}"); }
}

void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

void Same(byte[] expected, byte[] actual, string what)
{
    if (expected.Length != actual.Length) throw new Exception($"{what}: length {actual.Length} != {expected.Length}");
    for (int i = 0; i < expected.Length; i++)
        if (expected[i] != actual[i]) throw new Exception($"{what}: first difference at byte 0x{i:X} ({actual[i]:X2} != {expected[i]:X2})");
}

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine("=== NtcWT.Core tests ===\n");

Test("Color and recolor tables are inverse bijections", () =>
{
    for (int i = 0; i < 16; i++)
        Check(MdCodec.RecolorTable[MdCodec.ColorTable[i]] == i, $"recolor(color({i})) != {i}");
});

Test("Known tokens decode exactly (1B, 1C, 1D, 1E, 1F)", () =>
{
    byte[] payload = [0x1b, 5, 7, 0x1c, 3, 1, 2, 0x1d, 2, 4, 5, 6, 0x1e, 0x01, 0x00, 9, 0x1f, 1, 1, 2, 3, 4, 8];
    var (cells, stats) = MdCodec.DecodePayload(payload, 5 + 6 + 6 + 256 + 4 + 1);
    Check(cells[..5].All(c => c == 7), "1B run");
    Same([1, 2, 1, 2, 1, 2], cells[5..11], "1C block");
    Check(cells[17..273].All(c => c == 9), "1E long run");
    Same([1, 2, 3, 4, 8], cells[273..], "1F block + literal");
    Check(stats.Long1E == 1 && stats.Rle1B == 1 && stats.Literal == 1, "stats");
});

Test("Literal control values 0x1B..0x1F are escaped", () =>
{
    byte[] cells = [0x1b, 1, 0x1f, 2];
    var (payload, _) = MdCodec.EncodePayload(cells, 4);
    Same([0x1b, 1, 0x1b, 1, 0x1b, 1, 0x1f, 2], payload, "escaped payload");
    Same(cells, MdCodec.DecodePayload(payload, 4).Cells, "round-trip");
});

Test("Truncated, overflowing and short payloads are rejected", () =>
{
    foreach (var (bad, n) in new (byte[], int)[] { ([0x1e, 0], 1), ([0x1b, 9, 1], 4), ([1, 2], 3) })
    {
        bool threw = false;
        try { MdCodec.DecodePayload(bad, n); } catch (MdFormatException) { threw = true; }
        Check(threw, $"accepted bad payload {BitConverter.ToString(bad)}");
    }
});

Test("Mode 1 compile expands feeders and loads back to the same design", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 3, Gauge = 24, Needles = 1872 };
    MachinePreset.All[0].ApplyTo(s);
    var d = new Design(4, 2, [1, 2, 3, 9, 3, 2, 1, 9]);
    var c = MdCodec.Compile(d, s);
    Check(c.Width == 256 && c.Height == 6, $"storage {c.Width}x{c.Height}");
    var back = MdCodec.LoadLogicalDesign(MdCodec.DecodeFile(c.FileBytes));
    Same(d.Cells, back.Cells, "logical design");
});

Test("Mode 2 compile keeps one machine row per drawn row and mirrors columns", () =>
{
    var s = new MdSettings { Mode = 2, FeederCount = 2 };
    var d = new Design(6, 3, [1, 2, 3, 4, 5, 6, 1, 1, 2, 2, 3, 3, 9, 9, 9, 9, 9, 1]);
    var c = MdCodec.Compile(d, s);
    Check(c.Width == 256 && c.Height == 3, $"storage {c.Width}x{c.Height}");
    Same([6, 5, 4, 3, 2, 1], c.Cells[0..6], "row 0");
    Same([3, 3, 2, 2, 1, 1], c.Cells[256..262], "row 1");
    Same(d.Cells, MdCodec.LoadLogicalDesign(MdCodec.DecodeFile(c.FileBytes)).Cells, "logical design");
});

Test("Validator flags width beyond needles and orphan colours", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 1, Needles = 10 };
    var r = Validator.Validate(new Design(12, 1, [5, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9]), s);
    Check(!r.IsValid && r.Errors.Any(e => e.Code == "ERR_WIDTH_EXCEEDS_NEEDLES"), "width error");
    Check(r.Warnings.Any(w => w.Code == "WARN_ORPHAN_COLOR"), "orphan colour warning");
    Check(r.Warnings.Any(w => w.Code == "WARN_DEAD_FEEDER"), "dead feeder warning");
});

Test("Validator provides coordinates (X, Y) for invalid pixels and warnings", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 3 };
    var d = new Design(5, 3, [
        1, 1, 1, 1, 1,
        2, 2, 25, 2, 2,
        9, 9, 9, 9, 9,
    ]);
    var r = Validator.Validate(d, s);
    var err = r.Errors.FirstOrDefault(e => e.Code == "ERR_INVALID_PIXEL");
    Check(err != null && err.X == 2 && err.Y == 1, "invalid pixel coordinate (2, 1)");
});

Test("ResizeBgra scales pixel buffers correctly", () =>
{
    byte[] src = [
        10, 20, 30, 255,   40, 50, 60, 255,
        70, 80, 90, 255,  100, 110, 120, 255
    ];
    var scaledNearest = ImageCodecs.ResizeBgra(2, 2, src, 4, 4, smooth: false);
    Check(scaledNearest.Length == 4 * 4 * 4, "nearest length");
    Check(scaledNearest[0] == 10 && scaledNearest[1] == 20, "nearest pixel 0,0");
    var scaledSmooth = ImageCodecs.ResizeBgra(2, 2, src, 4, 4, smooth: true);
    Check(scaledSmooth.Length == 4 * 4 * 4, "smooth length");
});

Test("Autosave snapshot keeps every drawn cell, settings and raw-rows flag (a compiled .MD would not)", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 1, PatternName = "SNAP.MD", RawDate8 = [0x31, 0x30, 0x33, 0x31, 0x32, 0x30, 0xc0, 0x08] };
    s.KnitMasks[0] = 1; // only C1 is knitted: 2, 8 and 0 would compile to MISS
    var doc = new PatternDocument { Design = new Design(4, 2, [1, 2, 8, 0, 9, 1, 2, 15]), Settings = s, RawRows = false };
    var compiledBack = PatternFile.Open(PatternFile.Compile(doc).FileBytes);
    Check(!compiledBack.Design.Cells.SequenceEqual(doc.Design.Cells), "precondition: the compiled file really loses cells");

    var back = PatternSnapshot.FromJson(PatternSnapshot.From(doc, @"C:\x\SNAP.MD").ToJson());
    var restored = back.ToDocument();
    Same(doc.Design.Cells, restored.Design.Cells, "cells");
    Check(restored.Design.Width == 4 && restored.Settings.KnitMasks[0] == 1 && restored.Settings.PatternName == "SNAP.MD", "settings");
    Same(s.RawDate8, restored.Settings.RawDate8!, "raw header bytes");
    Check(back.OriginalFilePath == @"C:\x\SNAP.MD", "original path");

    doc.RawRows = true;
    Check(PatternSnapshot.FromJson(PatternSnapshot.From(doc, null).ToJson()).ToDocument().RawRows, "raw-rows flag");
});

Test("Raw machine rows never drop colours; a Mode 1 logical design does", () =>
{
    var s = new MdSettings { Mode = 1, CTable = new byte[32] }; // all-zero c_table, like USER/12C.MD
    var raw = new PatternDocument { Design = Design.Blank(2, 2), Settings = s, RawRows = true };
    var logical = new PatternDocument { Design = Design.Blank(2, 2), Settings = s, RawRows = false };
    Check(!PatternFile.DropsCodes(raw) && PatternFile.SurvivingCodes(raw).Count == 16, "raw rows keep all 16 codes");
    Check(PatternFile.DropsCodes(logical) && !PatternFile.SurvivingCodes(logical).Contains((byte)1), "logical Mode 1 drops C1 without a c_table bit");
});

Test("BMP8 / PCX round-trip keeps every code", () =>
{
    var d = new Design(5, 3, [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 15]);
    Same(d.Cells, ImageCodecs.DecodePcx(ImageCodecs.EncodePcx(d)).Cells, "PCX");
    var bmp = ImageCodecs.EncodeBmp8(d);
    Check(bmp[0] == 'B' && bmp[28] == 8, "BMP8 header");
});

Test("EncodePng produces valid 24-bit PNG (1x and 3x repeat) with exact RGB scanlines", () =>
{
    var d = new Design(2, 2, [1, 2, 3, 9]);
    byte[] png = ImageCodecs.EncodePng(d, repeat: 3);
    Same([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0d, 0x0a, 0x1a, 0x0a], png[..8], "PNG signature");
    int pos = 8;
    byte[]? ihdr = null;
    using var idat = new MemoryStream();
    bool sawIend = false;
    while (pos < png.Length)
    {
        int len = (png[pos] << 24) | (png[pos + 1] << 16) | (png[pos + 2] << 8) | png[pos + 3];
        string type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
        byte[] data = png[(pos + 8)..(pos + 8 + len)];
        uint crc = (uint)((png[pos + 8 + len] << 24) | (png[pos + 9 + len] << 16) | (png[pos + 10 + len] << 8) | png[pos + 11 + len]);
        uint expectCrc = 0xffffffffu;
        foreach (byte b in png[(pos + 4)..(pos + 8 + len)])
        {
            expectCrc ^= b;
            for (int k = 0; k < 8; k++) expectCrc = (expectCrc & 1) != 0 ? (expectCrc >> 1) ^ 0xedb88320u : expectCrc >> 1;
        }
        Check(crc == ~expectCrc, $"CRC mismatch on {type}");
        if (type == "IHDR") ihdr = data;
        else if (type == "IDAT") idat.Write(data);
        else if (type == "IEND") sawIend = true;
        pos += 12 + len;
    }
    Check(ihdr != null && sawIend, "IHDR and IEND present");
    int w = (ihdr![0] << 24) | (ihdr[1] << 16) | (ihdr[2] << 8) | ihdr[3];
    int h = (ihdr[4] << 24) | (ihdr[5] << 16) | (ihdr[6] << 8) | ihdr[7];
    Check(w == 6 && h == 6 && ihdr[8] == 8 && ihdr[9] == 2, $"IHDR {w}x{h}");
    idat.Position = 0;
    using var z = new System.IO.Compression.ZLibStream(idat, System.IO.Compression.CompressionMode.Decompress);
    using var raw = new MemoryStream();
    z.CopyTo(raw);
    byte[] pixels = raw.ToArray();
    Check(pixels.Length == 6 * (1 + 6 * 3), $"scanline bytes {pixels.Length}");
    var (r3, g3, b3) = Palette.Rgb(3);
    // Row 3 (second repeat of y=1), col 2 (x=0 of second repeat): code 3
    int off = 3 * (1 + 6 * 3) + 1 + 2 * 3;
    Check(pixels[off] == r3 && pixels[off + 1] == g3 && pixels[off + 2] == b3, "tiled pixel (2,3)");
});

Test("ImageCodecs rejects huge export/resize buffers cleanly instead of overflowing int", () =>
{
    var huge = new Design(16384, 65535, []);
    foreach (var act in new Action[]
    {
        () => ImageCodecs.EncodePng(huge, 1),
        () => ImageCodecs.EncodeBmp24(huge),
        () => ImageCodecs.EncodeBmp8(huge),
        () => ImageCodecs.EncodePcx(huge),
        () => ImageCodecs.ResizeBgra(1, 1, [0, 0, 0, 255], 16384, 65535, false),
        () => ImageCodecs.FromBgra(16384, 65535, []),
    })
    {
        Exception? caught = null;
        try { act(); } catch (Exception e) { caught = e; }
        Check(caught is MdFormatException, $"expected MdFormatException, got {caught?.GetType().Name}: {caught?.Message}");
    }
    // 3x3 PNG on a pattern within 1x limit that exceeds MaxExportPixels when tripled
    var bigFor3x = new Design(10000, 3000, []); // 30M * 9 = 270M > 200M
    Exception? png3 = null;
    try { ImageCodecs.EncodePng(bigFor3x, 3); } catch (Exception e) { png3 = e; }
    Check(png3 is MdFormatException, $"PNG 3x3 huge: {png3?.GetType().Name}");
});

Test("Validator and Compile share the same MaxWidth/MaxHeight limits (65535)", () =>
{
    var s = new MdSettings { Mode = 2, FeederCount = 1 };
    var ok = new Design(1, MdCodec.MaxHeight, new byte[MdCodec.MaxHeight]);
    Array.Fill(ok.Cells, (byte)1);
    Check(!Validator.Validate(ok, s).Errors.Any(e => e.Code == "ERR_HEIGHT_OVERFLOW"), "65535 fits");

    var tooTall = new Design(1, MdCodec.MaxHeight + 1, new byte[MdCodec.MaxHeight + 1]);
    Check(Validator.Validate(tooTall, s).Errors.Any(e => e.Code == "ERR_HEIGHT_OVERFLOW"), "Validator rejects 65536");
    bool compileThrew = false;
    try { MdCodec.Compile(tooTall, s); } catch (MdFormatException) { compileThrew = true; }
    Check(compileThrew, "Compile rejects 65536 too");
});

Test("Header names are ASCII, upper case and fit 11 bytes with the extension", () =>
{
    Check(MdSettings.ToHeaderName("ลายดอกไม้.md") == "PATTERN.MD", MdSettings.ToHeaderName("ลายดอกไม้.md"));
    Check(MdSettings.ToHeaderName("ลายA1.md") == "A1.MD", MdSettings.ToHeaderName("ลายA1.md"));
    Check(MdSettings.ToHeaderName("mypattern01.md") == "MYPATTER.MD", MdSettings.ToHeaderName("mypattern01.md"));
    Check(MdSettings.ToHeaderName("2C") == "2C", "plain names pass through");
    var header = MdCodec.BuildHeader(new MdSettings { PatternName = "ผ้าไหม.MD", LogicalWidth = 10, LogicalHeight = 2 });
    Check(header.Skip(0x0a).Take(11).All(b => b >= 0x20 && b <= 0x7e), "header name bytes must be printable ASCII");
});

Test("StampToday writes the NtcMach date form 1yyMMd + C0 08", () =>
{
    var s = new MdSettings { RawDate8 = [0x31, 0x30, 0x33, 0x31, 0x32, 0x30, 0xc0, 0x08], LogicalWidth = 10, LogicalHeight = 2 };
    s.StampToday();
    var h = MdCodec.BuildHeader(s);
    // Gregorian digits whatever the PC's culture: on th-TH "yy" would give the Buddhist year (2569 → "69").
    var inv = System.Globalization.CultureInfo.InvariantCulture;
    string expect = "1" + DateTime.Today.ToString("yyMM", inv) + DateTime.Today.ToString("dd", inv)[0];
    Check(System.Text.Encoding.ASCII.GetString(h, 0x16, 6) == expect && h[0x1c] == 0xc0 && h[0x1d] == 0x08,
        System.Text.Encoding.ASCII.GetString(h, 0x16, 6));
});

Test("Mode 1 warns when TUCK / control / reserve codes would become MISS", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 1 };
    s.KnitMasks[0] = 1;
    var r = Validator.Validate(new Design(4, 1, [1, 8, 0, 12]), s);
    var dropped = r.Warnings.Where(w => w.Code == "WARN_CODE_DROPPED").Select(w => w.Message).ToList();
    Check(dropped.Count == 3, $"expected 3 dropped-code warnings, got {dropped.Count}");
    Check(!Validator.UsableCodes(s).Contains((byte)8) && Validator.UsableCodes(s).Contains((byte)1), "usable codes");
    Check(ImageCodecs.FromBgra(1, 1, [139, 116, 100, 255], Validator.UsableCodes(s)).Cells[0] != 8, "TUCK-grey pixel maps to a usable code");
});

Test("Mode1FeederMap gives exactly the cells Compile writes for every feeder", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 3 };
    s.KnitMasks[0] = 0b001; s.KnitMasks[1] = 0b010; s.KnitMasks[2] = 0b100;
    s.TuckMasks[0] = 0b010; s.TuckMasks[1] = 0b100; s.TuckMasks[2] = 0b001;
    var rnd = new Random(1);
    var d = new Design(37, 5, Enumerable.Range(0, 37 * 5).Select(_ => (byte)rnd.Next(16)).ToArray());
    var c = MdCodec.Compile(d, s);
    for (int f = 0; f < 3; f++)
    {
        var map = MdCodec.Mode1FeederMap(s, f);
        for (int y = 0; y < d.Height; y++)
            for (int x = 0; x < d.Width; x++)
                Check(c.Cells[(y * 3 + f) * c.Width + d.Width - 1 - x] == map[d.Cells[y * d.Width + x]],
                    $"feeder {f}, row {y}, x {x}");
    }
});

Test("LongestFloat wraps around the circular row", () =>
{
    Check(Validator.LongestFloat([9, 9, 1, 9, 9, 9]) == (5, 3), $"{Validator.LongestFloat([9, 9, 1, 9, 9, 9])}");
    Check(Validator.LongestFloat([9, 9, 9]) == (3, 0), "all MISS floats the full row");
    Check(Validator.LongestFloat([1, 2, 8]).Length == 0, "no MISS, no float");
});

Test("Mode 1 long floats come from each feeder's pass, even with no MISS drawn", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 3 };
    s.KnitMasks[0] = 0b001; s.KnitMasks[1] = 0b010; s.KnitMasks[2] = 0b100;
    // One row: 20 × C1 then 20 × C2. F1 floats over the C2 half, F2 over the C1 half, F3 (C3) around the whole row.
    var d = new Design(40, 1, [.. Enumerable.Repeat((byte)1, 20), .. Enumerable.Repeat((byte)2, 20)]);
    var floats = Validator.Validate(d, s).Warnings.Where(w => w.Code == "WARN_LONG_FLOAT").ToList();
    Check(floats.Count == 3, $"expected 3 float warnings, got {floats.Count}");
    Check(floats[0].Message.Contains("F1") && floats[0].X == 20, $"F1: {floats[0].Message} at {floats[0].X}");
    Check(floats[1].Message.Contains("F2") && floats[1].X == 0, $"F2: {floats[1].Message} at {floats[1].X}");
    Check(floats[2].Message.Contains("F3") && floats[2].Message.Contains("ทั้งแถว"), floats[2].Message);
});

Test("Mode 2 long floats wrap across the row end and are all listed up to the cap", () =>
{
    var s = new MdSettings { Mode = 2, FeederCount = 2 };
    // 10 MISS + 10 C1 + 10 MISS: only 10 in a straight line, but 20 once the row closes into a circle.
    var d = new Design(30, 1, [.. Enumerable.Repeat((byte)9, 10), .. Enumerable.Repeat((byte)1, 10), .. Enumerable.Repeat((byte)9, 10)]);
    var w = Validator.Validate(d, s).Warnings.Single(x => x.Code == "WARN_LONG_FLOAT");
    Check(w.X == 20 && w.Message.Contains("20 เข็ม"), $"{w.Message} at {w.X}");

    var empty = Validator.Validate(Design.Blank(20, 30), s).Warnings.Where(x => x.Code == "WARN_LONG_FLOAT").ToList();
    Check(empty.Count == Validator.MaxFloatWarnings + 1, $"expected {Validator.MaxFloatWarnings} rows + 1 summary, got {empty.Count}");
    Check(empty[^1].Message.Contains("อีก 10"), empty[^1].Message);
});

Test("A feeder with no KNIT/TUCK gets the dead-feeder warning, not a float on every row", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 2 };
    s.KnitMasks[0] = 0b001; // F2 does nothing
    var r = Validator.Validate(new Design(20, 3, Enumerable.Repeat((byte)1, 60).ToArray()), s);
    Check(r.Warnings.Any(w => w.Code == "WARN_DEAD_FEEDER"), "dead feeder warning");
    Check(!r.Warnings.Any(w => w.Code == "WARN_LONG_FLOAT"), "no float warnings for the dead feeder");
});

Test("Autosave: each running copy has its own backup; only copies no longer running leave orphans", () =>
{
    string dir = Path.Combine(Path.GetTempPath(), "ntcwt-autosave-test-" + Guid.NewGuid().ToString("N"));
    try
    {
        var running = new HashSet<int> { 1, 2 };
        var a = new AutoSaveStore(dir, 1, running.Contains);
        var b = new AutoSaveStore(dir, 2, running.Contains);
        var doc = new PatternDocument { Design = new Design(3, 1, [1, 2, 3]), Settings = new MdSettings() };

        Check(a.Save(doc, null) && b.Save(doc, @"C:\x\B.MD"), "save");
        Check(a.FindOrphans().Count == 0 && b.FindOrphans().Count == 0, "a running copy's backup is not an orphan");

        a.Clear();
        Check(!File.Exists(a.OwnFile) && File.Exists(b.OwnFile), "clearing one copy leaves the other's backup");

        running.Remove(2); // copy 2 crashed
        var c = new AutoSaveStore(dir, 3, running.Contains);
        running.Add(3);
        var orphans = c.FindOrphans();
        Check(orphans.Count == 1 && orphans[0].File == b.OwnFile && orphans[0].Snapshot.OriginalFilePath == @"C:\x\B.MD", "orphan found");
        c.Adopt(orphans[0].File);
        Check(File.Exists(c.OwnFile) && !File.Exists(b.OwnFile), "adopted backup now belongs to copy 3");
        Check(new AutoSaveStore(dir, 4, running.Contains).FindOrphans().Count == 0, "copy 3 is running: its adopted backup is not offered");

        // The older single shared autosave.json is recovered too; damaged backups are removed.
        File.Copy(c.OwnFile, Path.Combine(dir, "autosave.json"));
        File.WriteAllText(Path.Combine(dir, "autosave-99.json"), "{ not json");
        var d = new AutoSaveStore(dir, 5, running.Contains);
        var found = d.FindOrphans();
        Check(found.Count == 1 && found[0].File.EndsWith("autosave.json"), $"orphans: {string.Join(", ", found.Select(o => Path.GetFileName(o.File)))}");
        Check(!File.Exists(Path.Combine(dir, "autosave-99.json")), "damaged backup removed");
        d.Discard(found[0].File);
        Check(!File.Exists(found[0].File), "discarded");
    }
    finally
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
});

Test("Thumbnails keep proportions, enlarge by whole stitches and shrink by nearest stitch", () =>
{
    var d = new Design(4, 2, [1, 2, 3, 9, 9, 3, 2, 1]);
    var big = PatternThumbnail.Render(d, 30, 30); // 7.5× → 7× whole stitches
    Check(big.Width == 28 && big.Height == 14, $"{big.Width}x{big.Height}");
    var (r, g, b) = Palette.Rgb(2);
    Check(big.Pixels[0 * 28 + 7] == (unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b), "stitch (1,0) is C2");
    Check(big.Pixels[13 * 28 + 27] == big.Pixels[0], "stitch (3,1) is C1 like (0,0)");

    var wide = PatternThumbnail.Render(Design.Blank(2048, 100), 100, 100);
    Check(wide.Width == 100 && wide.Height == 4, $"{wide.Width}x{wide.Height}");
    Check(PatternThumbnail.Render(Design.Blank(5000, 1), 50, 50).Height == 1, "never zero rows");
});

Test("LooksLikePattern checks content, not the file name", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 1 };
    s.KnitMasks[0] = 1;
    byte[] md = MdCodec.Compile(new Design(3, 2, [1, 9, 1, 9, 1, 9]), s).FileBytes;
    Check(PatternThumbnail.LooksLikePattern(md.AsSpan(0, MdCodec.HeaderSize)), "compiled .MD header");
    s.WacFormat = true;
    Check(PatternThumbnail.LooksLikePattern(MdCodec.Compile(new Design(3, 2, [1, 9, 1, 9, 1, 9]), s).FileBytes), ".WAC header");
    Check(!PatternThumbnail.LooksLikePattern(md.AsSpan(0, 1000)), "shorter than the header");
    Check(!PatternThumbnail.LooksLikePattern(ImageCodecs.EncodeBmp24(new Design(40, 40, new byte[1600]))), "a BMP is not a pattern");
});

Test("Contiguous fill with a pattern tile: same region as a colour fill, tile anchored at the pattern's origin", () =>
{
    // 4×3, a 9-region on the left, a 1-wall in column 2, a separate 9 at column 3
    byte[] cells = [9, 9, 1, 9,
                    9, 9, 1, 9,
                    9, 9, 1, 9];
    var tile = new PatternTile("t", 2, 2, [2, 3, 4, 5]);
    var region = TileFill.Region(cells, 4, 3, 0, 0, contiguous: true, wrap: false);
    Check(region.Length == 6, $"region {region.Length}");
    int changed = TileFill.Apply(cells, 4, region, tile.At);
    Check(changed == 6, $"changed {changed}");
    Same([2, 3, 1, 9,
          4, 5, 1, 9,
          2, 3, 1, 9], cells, "tile by absolute position, wall and other region untouched");
});

Test("Fill with wrap reaches across the edge; whole-pattern mode takes every cell of that colour", () =>
{
    byte[] cells = [9, 1, 9,
                    1, 1, 1];
    Check(TileFill.Region(cells, 3, 2, 0, 0, contiguous: true, wrap: false).Length == 1, "no wrap: one cell");
    Check(TileFill.Region(cells, 3, 2, 0, 0, contiguous: true, wrap: true).Length == 2, "wrap: joins the 9 at x=2");
    Check(TileFill.Region(cells, 3, 2, 1, 0, contiguous: false, wrap: false).Length == 4, "all four 1s");
    Check(TileFill.Region(cells, 3, 2, 5, 0, contiguous: true, wrap: false).Length == 0, "outside without wrap");
});

Test("A tile that contains the colour being filled fills once and reports no change when nothing differs", () =>
{
    byte[] cells = [9, 9, 9, 9];
    var tile = new PatternTile("t", 2, 1, [9, 1]);
    var region = TileFill.Region(cells, 4, 1, 0, 0, true, false);
    Check(TileFill.Apply(cells, 4, region, tile.At) == 2, "only the cells that change are counted");
    Same([9, 1, 9, 1], cells, "result");
    Check(TileFill.Apply(cells, 4, TileFill.Region(cells, 4, 1, 1, 0, false, false), tile.At) == 0, "filling again changes nothing");
});

Test("Pattern library: saves, reloads, drops damaged tiles and limits size and count", () =>
{
    string dir = Path.Combine(Path.GetTempPath(), "ntcwt-tiles-test-" + Guid.NewGuid().ToString("N"));
    string file = Path.Combine(dir, "fill-patterns.json");
    try
    {
        var lib = new PatternTileLibrary(file);
        Check(lib.Tiles.Count == 0, "no file yet = empty");
        Check(lib.Add(new PatternTile(lib.NextName(), 2, 1, [1, 9])) == null, "add");
        Check(lib.Add(new PatternTile(lib.NextName(), 1, 1, [3])) == null, "add 2");
        Check(lib.Tiles[1].Name == "ลวดลาย 2", lib.Tiles[1].Name);
        Check(lib.Add(new PatternTile("big", PatternTileLibrary.MaxSide + 1, 1, new byte[PatternTileLibrary.MaxSide + 1])) != null, "too wide refused");
        Check(lib.Add(new PatternTile("bad", 1, 1, [16])) != null, "code 16 refused");

        var again = new PatternTileLibrary(file);
        Check(again.Tiles.Count == 2 && again.Tiles[0].Cells.SequenceEqual(new byte[] { 1, 9 }), "reloaded");

        // A hand-damaged entry is dropped, the good one kept
        File.WriteAllText(file, File.ReadAllText(file).Replace("\"Width\": 1", "\"Width\": 5"));
        Check(new PatternTileLibrary(file).Tiles.Count == 1, "tile with wrong cell count dropped");
        File.WriteAllText(file, "{ not json");
        Check(new PatternTileLibrary(file).Tiles.Count == 0, "unreadable file = empty, no error");

        var full = new PatternTileLibrary(Path.Combine(dir, "full.json"));
        for (int i = 0; i < PatternTileLibrary.MaxTiles; i++) full.Add(new PatternTile($"p{i}", 1, 1, [1]));
        Check(full.Add(new PatternTile("one more", 1, 1, [1])) != null, "count limit");
        full.Remove(0);
        Check(full.Tiles.Count == PatternTileLibrary.MaxTiles - 1 && full.Tiles[0].Name == "p1", "remove");
    }
    finally
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
});

// ---- Editor (board operations; moved out of the app so they can be tested) ----------------------
Editor NewEditor(int w, int h, params byte[] cells)
{
    var e = new Editor();
    e.ReplaceDocument(new PatternDocument { Design = new Design(w, h, cells.Length > 0 ? cells : Design.Blank(w, h).Cells), Settings = new MdSettings { Mode = 1, FeederCount = 3 } }, null);
    return e;
}

Test("Editor: fill makes one undo step, only when something changes; undo/redo restore the stitches", () =>
{
    var e = NewEditor(3, 1, 9, 9, 1);
    e.ActiveCode = 2;
    Check(e.FillAt(0, 0, contiguous: true) == 2 && e.CanUndo, "filled");
    Same([2, 2, 1], e.D.Cells, "after fill");
    Check(e.FillAt(0, 0, contiguous: true) == 0, "same colour again changes nothing");
    e.Undo();
    Same([9, 9, 1], e.D.Cells, "undo");
    Check(!e.CanUndo, "the no-change fill made no undo step");
    e.Redo();
    Same([2, 2, 1], e.D.Cells, "redo");
});

Test("Editor: whole-board fill and pattern fill", () =>
{
    var e = NewEditor(4, 1, 1, 9, 1, 9);
    e.ActiveCode = 3;
    e.FillAt(0, 0, contiguous: false);
    Same([3, 9, 3, 9], e.D.Cells, "every 1 replaced");
    e.FillTile = new PatternTile("t", 2, 1, [5, 6]);
    e.FillAt(1, 0, contiguous: false);
    Same([3, 6, 3, 6], e.D.Cells, "pattern by board position (x=1 and x=3 take the tile's second cell)");
});

Test("Editor: filled rectangle and selection fill take the pattern; outlines keep the drawing colour", () =>
{
    var tile = new PatternTile("t", 2, 1, [5, 6]);
    var e = NewEditor(4, 2);
    e.Rect(e.D.Cells, 0, 0, 3, 0, 1, filled: true, tile);
    Same([5, 6, 5, 6, 9, 9, 9, 9], e.D.Cells, "filled rect row 0 = pattern by board position");
    e.Rect(e.D.Cells, 0, 1, 3, 1, 2, filled: false, tile);
    Same([5, 6, 5, 6, 2, 2, 2, 2], e.D.Cells, "outline ignores the pattern");
    e.FillTile = tile;
    e.Selection = new SelectionRect(1, 1, 2, 1);
    Check(e.FillSelection(3, usePattern: true), "selection fill");
    Same([5, 6, 5, 6, 2, 6, 5, 2], e.D.Cells, "selection filled with the pattern");
    e.Selection = null;
    Check(!e.FillSelection(3), "no selection: nothing to fill");
});

Test("Editor: machine settings and size change undo as one step", () =>
{
    var e = NewEditor(2, 2, 1, 2, 3, 4);
    e.ChangeSettings(s => { s.Mode = 2; s.KnitMasks[0] = 7; }, width: 3, height: 1);
    Check(e.Doc.Settings.Mode == 2 && e.Width == 3 && e.Height == 1, "applied");
    e.Undo();
    Check(e.Doc.Settings.Mode == 1 && e.Doc.Settings.KnitMasks[0] == 0, $"settings back (mode {e.Doc.Settings.Mode})");
    Check(e.Width == 2 && e.Height == 2, "size back");
    Same([1, 2, 3, 4], e.D.Cells, "stitches back");
    e.Redo();
    Check(e.Doc.Settings.Mode == 2 && e.Doc.Settings.KnitMasks[0] == 7 && e.Width == 3, "redo");
});

Test("Editor: an N-size brush paints exactly N×N, odd sizes centred", () =>
{
    for (int size = 1; size <= 6; size++)
    {
        var e = NewEditor(10, 10);
        e.WrapAround = false;
        e.BrushSize = size;
        e.Brush(e.D.Cells, 5, 5, 1, dither: false);
        int count = e.D.Cells.Count(c => c == 1);
        Check(count == size * size, $"size {size}: {count} stitches");
        if (size % 2 == 1)
        {
            int half = size / 2;
            Check(e.Get(5 - half, 5 - half) == 1 && e.Get(5 + half, 5 + half) == 1, $"size {size} centred");
        }
    }
});

Test("Editor: drawing past the edge wraps when 'วาดทะลุขอบ' is on, and is clipped when off", () =>
{
    var e = NewEditor(4, 1);
    e.BrushSize = 3;
    e.WrapAround = true;
    e.Brush(e.D.Cells, 0, 0, 1, false);
    Same([1, 1, 9, 1], e.D.Cells, "wrapped to the far edge");
    e = NewEditor(4, 1);
    e.BrushSize = 3;
    e.WrapAround = false;
    e.Brush(e.D.Cells, 0, 0, 1, false);
    Same([1, 1, 9, 9], e.D.Cells, "clipped");
});

Test("Editor: selection to pattern and copy/paste keep the stitches, across the edge too", () =>
{
    var e = NewEditor(3, 2, 1, 2, 3,
                            4, 5, 6);
    e.Selection = new SelectionRect(2, 0, 2, 2); // columns 2 and 0 (wraps)
    var tile = e.SelectionAsTile("p")!;
    Check(tile.Width == 2 && tile.Height == 2, "size");
    Same([3, 1, 6, 4], tile.Cells, "tile cells");
    Check(e.Copy(), "copy");
    Check(e.Paste(0, 0), "paste");
    Same([3, 1, 3, 6, 4, 6], e.D.Cells, "pasted at 0,0");
    e.Undo();
    Same([1, 2, 3, 4, 5, 6], e.D.Cells, "paste undone");
    e.Selection = null;
    Check(e.SelectionAsTile("none") == null, "no selection, no tile");
});

Test("Editor: opening another document clears undo (no undoing into the previous file)", () =>
{
    var e = NewEditor(2, 1, 9, 9);
    e.ActiveCode = 1;
    e.FillAt(0, 0, true);
    Check(e.CanUndo, "has undo");
    e.ReplaceDocument(new PatternDocument { Design = new Design(1, 1, [3]), Settings = new MdSettings() }, @"C:\x\Y.MD");
    Check(!e.CanUndo && !e.CanRedo && e.Selection == null, "history cleared");
});

Test("Editor: a picture is stamped at its own size; the board keeps its size, the overflow is cut, transparent cells stay", () =>
{
    var e = NewEditor(4, 3);
    e.WrapAround = true; // even with wrap on, an imported picture must not wrap round
    var pic = new Design(3, 2, [1, 2, 3,
                                4, 5, 6]);
    bool[] keep = [true, false, true, true, true, true]; // the 2 is transparent
    int n = e.Stamp(pic, keep, 2, 1);
    Check(e.Width == 4 && e.Height == 3, "board size unchanged");
    Check(n == 3, $"written {n}");
    Same([9, 9, 9, 9,
          9, 9, 1, 9,
          9, 9, 4, 5], e.D.Cells, "placed at (2,1), cut at the right edge, transparent cell left alone");
    Check(e.Selection == new SelectionRect(2, 1, 2, 2), $"selection {e.Selection}");
    e.Undo();
    Check(e.D.Cells.All(c => c == 9), "one undo step");
    Check(e.Paste(0, 0), "the picture is on the clipboard for Ctrl+V");
    Check(e.Stamp(pic, null, 10, 10) == 0, "fully outside: nothing written");
});

Test("Editor: resizing the selection scales its stitches (nearest), clears the old area, one undo step", () =>
{
    var e = NewEditor(6, 2, 1, 2, 9, 9, 9, 9,
                            3, 4, 9, 9, 9, 9);
    e.EraseCode = Palette.Miss;
    e.Selection = new SelectionRect(0, 0, 2, 2);
    Check(e.ResizeSelection(new SelectionRect(2, 0, 4, 2)), "grow 2×2 → 4×2 to the right");
    Same([9, 9, 1, 1, 2, 2,
          9, 9, 3, 3, 4, 4], e.D.Cells, "each stitch doubled across, old place cleared");
    Check(e.Selection == new SelectionRect(2, 0, 4, 2), $"selection {e.Selection}");
    Check(e.ResizeSelection(new SelectionRect(2, 0, 2, 1)), "shrink 4×2 → 2×1");
    Same([9, 9, 1, 2, 9, 9,
          9, 9, 9, 9, 9, 9], e.D.Cells, "nearest stitch kept, no blending");
    e.Undo();
    Same([9, 9, 1, 1, 2, 2,
          9, 9, 3, 3, 4, 4], e.D.Cells, "undo = back to the previous size");
    e.Selection = new SelectionRect(2, 0, 4, 2); // undo drops the selection; pick it again
    Check(e.ResizeSelection(new SelectionRect(4, 0, 4, 2)), "grow past the right edge");
    Check(e.Width == 6 && e.Selection == new SelectionRect(4, 0, 2, 2), "board size unchanged, cut at the edge");
    e.Selection = null;
    Check(!e.ResizeSelection(new SelectionRect(0, 0, 2, 2)), "no selection");
});

Test("Editor: moving the selection (lift + place) is one undo step and leaves the selection on the moved block", () =>
{
    var e = NewEditor(5, 1, 1, 2, 9, 9, 9);
    e.Selection = new SelectionRect(0, 0, 2, 1);
    var block = e.LiftSelection()!;
    Same([9, 9, 9, 9, 9], e.D.Cells, "lifted: old place cleared");
    e.Stamp(block, null, 3, 0, undoStep: false);
    Same([9, 9, 9, 1, 2], e.D.Cells, "placed further right");
    Check(e.Selection == new SelectionRect(3, 0, 2, 1), $"selection follows: {e.Selection}");
    e.Undo();
    Same([1, 2, 9, 9, 9], e.D.Cells, "one undo puts it back where it was");
    Check(!e.CanUndo, "no extra undo step");
    e.Selection = new SelectionRect(0, 0, 2, 1);
    Check(e.Copy() && e.Clipboard is { Width: 2 }, "copy fills the clipboard");
});

Test("Editor: a move keeps the clipboard, has no selection while lifted, and Esc (CancelLift) leaves no trace", () =>
{
    var e = NewEditor(5, 1, 1, 2, 9, 7, 9);
    e.Selection = new SelectionRect(3, 0, 1, 1);
    e.Copy();                                           // clipboard: [7]
    e.ActiveCode = 4;
    e.FillAt(4, 0, true);                               // [1,2,9,7,4], one undo step
    e.Undo();                                           // back to [1,2,9,7,9], one redo step
    e.Dirty = false;

    e.Selection = new SelectionRect(0, 0, 2, 1);
    var block = e.LiftSelection()!;
    Check(e.Selection == null, "no selection while lifted (Delete has nothing to wipe)");
    Check(!e.FillSelection(e.EraseCode), "fill/delete do nothing mid-move");
    Check(e.CancelLift(), "cancel");
    Same([1, 2, 9, 7, 9], e.D.Cells, "back as it was");
    Check(e.Selection == new SelectionRect(0, 0, 2, 1), $"selection back: {e.Selection}");
    Check(!e.Dirty, "not marked unsaved");
    Check(e.CanRedo, "the earlier redo step is still there");
    e.Redo();
    Same([1, 2, 9, 7, 4], e.D.Cells, "and it is the real one, not the lifted hole");
    e.Undo();
    Check(!e.CancelLift(), "nothing lifted any more");

    e.Selection = new SelectionRect(0, 0, 2, 1);
    block = e.LiftSelection()!;
    e.Stamp(block, null, 2, 0, undoStep: false, setClipboard: false);
    Same([9, 9, 1, 2, 9], e.D.Cells, "moved");
    Check(e.Clipboard is { Width: 1 } c && c.Cells[0] == 7, "clipboard still holds what was copied before the move");
    Check(!e.CancelLift(), "a finished move can't be cancelled, only undone");
    e.Undo();
    Same([1, 2, 9, 7, 9], e.D.Cells, "one undo step for the whole move");
});

Test("Editor: switching documents keeps each one's stitches, file, unsaved state and undo history", () =>
{
    var e = NewEditor(2, 1, 1, 1);
    e.ActiveCode = 2;
    e.FillAt(0, 0, true); // doc A: [2,2], dirty, one undo step
    var b = Editor.NewDocument(new PatternDocument { Design = new Design(1, 1, [7]), Settings = new MdSettings { Mode = 2 } }, @"C:\x\B.MD");
    var a = e.SwitchTo(b);
    Check(e.FilePath == @"C:\x\B.MD" && !e.Dirty && !e.CanUndo && e.Doc.Settings.Mode == 2, "B on the board, its own (empty) history");
    Check(a.IsDirty && a.Path == null && a.Document.Design.Cells.SequenceEqual(new byte[] { 2, 2 }), "A kept as it was");
    e.SwitchTo(a);
    Check(e.Dirty && e.CanUndo, "A back with its history");
    e.Undo();
    Same([1, 1], e.D.Cells, "undo in A undoes A's fill");
});

Test("Session: tabs with unsaved work come back after the program is gone; a running copy's session is left alone", () =>
{
    string dir = Path.Combine(Path.GetTempPath(), "ntcwt-session-test-" + Guid.NewGuid().ToString("N"));
    try
    {
        var running = new HashSet<int> { 1, 2 };
        var a = new SessionStore(dir, 1, running.Contains);
        var doc = new PatternDocument { Design = new Design(2, 1, [3, 9]), Settings = new MdSettings() };
        var tabs = new List<SessionTab>
        {
            new() { FilePath = @"C:\x\A.MD", Dirty = false, CamX = 4, Zoom = 9 },                       // reopen from file
            new() { FilePath = @"C:\x\B.MD", Dirty = true, Content = PatternSnapshot.From(doc, @"C:\x\B.MD"), Version = 1 },
            new() { FilePath = null, Dirty = true, Content = PatternSnapshot.From(doc, null), Version = 1 },
        };
        Check(a.Save(tabs, active: 1), "save");
        Check(new SessionStore(dir, 2, running.Contains).FindOrphans().Count == 0, "copy 1 still running: not offered");

        running.Remove(1); // program closed / crashed / power cut
        var next = new SessionStore(dir, 3, running.Contains);
        var found = next.FindOrphans();
        Check(found.Count == 1 && found[0].Active == 1 && found[0].Tabs.Count == 3, $"restored {found.Count} sessions");
        var t = found[0].Tabs;
        Check(t[0].Content == null && t[0].FilePath == @"C:\x\A.MD" && t[0].CamX == 4 && t[0].Zoom == 9, "clean tab reopens its file, view kept");
        Check(t[1].Dirty && t[1].Content!.Cells.SequenceEqual(new byte[] { 3, 9 }) && t[1].FilePath == @"C:\x\B.MD", "unsaved work kept with its file");
        Check(t[2].Content != null && t[2].FilePath == null, "untitled work kept");
        next.Discard(found[0]);
        Check(next.FindOrphans().Count == 0, "discarded after restore");
    }
    finally
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
});

Test("Session: unchanged content isn't rewritten, saved/closed tabs leave no content behind, damaged tabs are skipped", () =>
{
    string dir = Path.Combine(Path.GetTempPath(), "ntcwt-session-test-" + Guid.NewGuid().ToString("N"));
    try
    {
        var s = new SessionStore(dir, 1, _ => false);
        var doc = new PatternDocument { Design = new Design(1, 1, [1]), Settings = new MdSettings() };
        var tab = new SessionTab { Dirty = true, Content = PatternSnapshot.From(doc, null), Version = 5 };
        s.Save([tab], 0);
        string file = Path.Combine(s.OwnFolder, $"tab-{tab.Id}.json");
        var first = File.GetLastWriteTimeUtc(file);
        Thread.Sleep(30);
        s.Save([tab], 0);
        Check(File.GetLastWriteTimeUtc(file) == first, "same version: content file not rewritten");

        tab.Content = null; tab.Dirty = false; tab.FilePath = @"C:\x\Saved.MD"; // saved to its file
        s.Save([tab], 0);
        Check(!File.Exists(file), "content removed once the tab is saved");

        // KeepExistingContent preserves on-disk content without re-cloning a snapshot when version is unchanged
        var big = new SessionTab { Id = "keepme", Dirty = true, Content = PatternSnapshot.From(doc, null), Version = 3 };
        s.Save([big], 0);
        string keepFile = Path.Combine(s.OwnFolder, $"tab-{big.Id}.json");
        var keepTime = File.GetLastWriteTimeUtc(keepFile);
        Check(s.HasWrittenContent(big.Id, 3), "HasWrittenContent matches version 3");
        Thread.Sleep(30);
        var reuse = new SessionTab { Id = big.Id, Dirty = true, KeepExistingContent = true, Version = 3 };
        Check(s.Save([reuse], 0) && File.Exists(keepFile) && File.GetLastWriteTimeUtc(keepFile) == keepTime,
            "KeepExistingContent keeps tab file intact without rewriting");

        var other = new SessionTab { Dirty = true, Content = PatternSnapshot.From(doc, null), Version = 1 };
        s.Save([tab, other], 1);
        File.WriteAllText(Path.Combine(s.OwnFolder, $"tab-{other.Id}.json"), "{ broken");
        var found = new SessionStore(dir, 2, _ => false).FindOrphans();
        Check(found.Count == 1 && found[0].Tabs.Count == 1 && found[0].Tabs[0].FilePath == @"C:\x\Saved.MD", "damaged tab skipped, the rest restored");
        Check(found[0].Active == 0, "active index stays within the restored tabs");
    }
    finally
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
});

// A damaged or hostile file must give MdFormatException ("can't open this file"), never an unexpected crash.
Test("Damaged .MD headers are rejected as format errors (oversized size, width past the stored row)", () =>
{
    var s = new MdSettings { Mode = 1, FeederCount = 3 };
    MachinePreset.All[0].ApplyTo(s);
    var good = MdCodec.Compile(new Design(4, 2, [1, 2, 3, 9, 3, 2, 1, 9]), s).FileBytes;

    var huge = (byte[])good.Clone();
    huge[0x34] = 0xff; huge[0x35] = 0xff; huge[0x36] = 0xff; huge[0x37] = 0xff; // 65535 × 65536 cells
    var wide = (byte[])good.Clone();
    wide[0x1b2] = 0x2c; wide[0x1b3] = 0x01; // logical width 300 > stored row 256
    var hugeLogical = (byte[])good.Clone();
    hugeLogical[0x1b2] = 0xff; hugeLogical[0x1b3] = 0xff; // logical 65535 × 65535 (int overflow in Design.Blank)
    hugeLogical[0x1b4] = 0xff; hugeLogical[0x1b5] = 0xff;
    var hugeCField = (byte[])good.Clone();
    for (int f = 0; f < MdSettings.MaxFeeders; f++) Array.Clear(hugeCField, 0x40 + f * 8, 8);
    System.Text.Encoding.ASCII.GetBytes("  1000000C  ").CopyTo(hugeCField, 0x26); // overflows lh * fCnt / Compile height
    foreach (var (bad, what) in new[] { (huge, "oversized"), (wide, "width past row"), (hugeLogical, "logical 65535x65535"), (hugeCField, "huge C-field") })
    {
        Exception? caught = null;
        try { PatternFile.Open(bad); } catch (Exception e) { caught = e; }
        Check(caught is null or MdFormatException, $"{what}: {caught?.GetType().Name}: {caught?.Message}");
    }
});

Test("Seeded fuzzing of .MD bytes never leaks unexpected exceptions across Open/Thumbnail/Validate/Compile", () =>
{
    var s1 = new MdSettings { Mode = 1, FeederCount = 3, Needles = 1872, Gauge = 24 };
    MachinePreset.All[0].ApplyTo(s1);
    var s2 = new MdSettings { Mode = 2, FeederCount = 2, Needles = 1656, Gauge = 20 };
    var s3 = new MdSettings { Mode = 3, FeederCount = 1, Needles = 1920, Gauge = 20, SlvEnabled = true, SlvValue = 70 };
    byte[][] seeds =
    [
        MdCodec.Compile(new Design(12, 6, Enumerable.Range(0, 72).Select(i => (byte)(i % 4 == 0 ? 9 : i % 3 + 1)).ToArray()), s1).FileBytes,
        MdCodec.Compile(new Design(16, 8, Enumerable.Range(0, 128).Select(i => (byte)(i % 16)).ToArray()), s2).FileBytes,
        MdCodec.Compile(new Design(10, 5, Enumerable.Range(0, 50).Select(i => (byte)(i % 8 + 1)).ToArray()), s3).FileBytes,
    ];
    int[] hotOffsets = [0x08, 0x09, 0x26, 0x27, 0x28, 0x29, 0x34, 0x35, 0x36, 0x37, 0x1b1, 0x1b2, 0x1b3, 0x1b4, 0x1b5, 0x1ba, 0x1bb, 0x200, 0x201, 0x206, 0x207];
    var rng = new Random(12345);
    int opened = 0;
    for (int round = 0; round < 2000; round++)
    {
        byte[] src = seeds[round % seeds.Length];
        byte[] mutated = (byte[])src.Clone();
        int edits = rng.Next(1, 4);
        for (int e = 0; e < edits; e++)
        {
            int pos = rng.Next(3) == 0 ? rng.Next(mutated.Length) : hotOffsets[rng.Next(hotOffsets.Length)];
            mutated[pos] = rng.Next(3) == 0 ? (byte)0xff : (byte)rng.Next(256);
        }
        if (rng.Next(10) == 0 && mutated.Length > MdCodec.HeaderSize + 1)
            mutated = mutated[..rng.Next(MdCodec.HeaderSize, mutated.Length)];

        PatternDocument doc;
        try { doc = PatternFile.Open(mutated); }
        catch (Exception e) when (e is MdFormatException or ArgumentException) { continue; }
        catch (Exception e) { throw new Exception($"round {round} Open threw {e.GetType().Name}: {e.Message}"); }

        opened++;
        try
        {
            PatternThumbnail.Render(doc.Design, 112, 112);
            Validator.Validate(doc.Design, doc.Settings);
            PatternFile.Compile(doc);
        }
        catch (Exception e) when (e is MdFormatException or ArgumentException) { }
        catch (Exception e) { throw new Exception($"round {round} post-Open threw {e.GetType().Name}: {e.Message}"); }
    }
    Check(opened > 100, $"expected many fuzzed files to open, got {opened}");
});

Test("Damaged snapshot dimensions (including 65536x65536 int overflow) are rejected as MdFormatException", () =>
{
    var snap = new PatternSnapshot { Width = 65536, Height = 65536, Cells = [] };
    bool threw = false;
    try { snap.ToDocument(); } catch (MdFormatException) { threw = true; }
    Check(threw, "65536x65536 empty snapshot must fail with MdFormatException");
});

Test("Damaged PCX sizes are rejected as format errors", () =>
{
    var pcx = ImageCodecs.EncodePcx(new Design(2, 2, [1, 2, 3, 4]));
    pcx[8] = 0; pcx[9] = 0; pcx[4] = 5; // Xmax 0 < Xmin 5
    Exception? caught = null;
    try { ImageCodecs.DecodePcx(pcx); } catch (Exception e) { caught = e; }
    Check(caught is MdFormatException, $"{caught?.GetType().Name}: {caught?.Message}");
});

Test("A new design gets today's date when it is first saved (not the previous file's or a fixed one)", () =>
{
    var opened = new MdSettings { RawDate8 = [0x31, 0x30, 0x33, 0x31, 0x32, 0x30, 0xc0, 0x08], DateCode = "20031201" };
    var fresh = opened.CloneForNewDesign();
    Check(fresh.NeedsDateStamp(dirty: false), "new design must be stamped");
    Check(!opened.NeedsDateStamp(dirty: false), "unchanged opened file keeps its date");
    Check(opened.NeedsDateStamp(dirty: true), "edited opened file is stamped");
});

Test("SafeFile.WriteVerified writes valid .MD cleanly and leaves existing file untouched on corrupt bytes", () =>
{
    string dir = Path.Combine(Path.GetTempPath(), "ntcwt-safefile-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try
    {
        string target = Path.Combine(dir, "GOOD.MD");
        var s = new MdSettings { Mode = 1, FeederCount = 3 };
        MachinePreset.All[0].ApplyTo(s);
        var compiled = MdCodec.Compile(new Design(4, 2, [1, 2, 3, 9, 3, 2, 1, 9]), s);

        SafeFile.WriteVerified(target, compiled.FileBytes);
        Same(compiled.FileBytes, File.ReadAllBytes(target), "valid write");
        Check(!File.Exists(target + ".tmp"), "no .tmp left after valid write");

        var corrupt = (byte[])compiled.FileBytes.Clone();
        corrupt[0x34] = 0xFF; corrupt[0x35] = 0xFF; corrupt[0x36] = 0xFF; corrupt[0x37] = 0xFF;
        bool threw = false;
        try { SafeFile.WriteVerified(target, corrupt); } catch (MdFormatException) { threw = true; }
        Check(threw, "corrupt bytes must throw MdFormatException");
        Same(compiled.FileBytes, File.ReadAllBytes(target), "existing target untouched on error");
        Check(!File.Exists(target + ".tmp"), "no .tmp left after error");
    }
    finally
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
});

Test("PatternFile.SaveToFile & IsMachineFriendlyFileName enforce 8.3 ASCII rules without mutating caller doc", () =>
{
    Check(PatternFile.IsMachineFriendlyFileName("ARGYLE01.MD"), "11-char ASCII valid");
    Check(PatternFile.IsMachineFriendlyFileName("A.MD"), "short valid");
    Check(!PatternFile.IsMachineFriendlyFileName(""), "empty invalid");
    Check(!PatternFile.IsMachineFriendlyFileName("TOOLONG12.MD"), ">11 invalid");
    Check(!PatternFile.IsMachineFriendlyFileName("MY FILE.MD"), "space invalid");
    Check(!PatternFile.IsMachineFriendlyFileName("ลาย1.MD"), "non-ASCII invalid");

    string dir = Path.Combine(Path.GetTempPath(), "ntcwt-savefile-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try
    {
        var s = new MdSettings { Mode = 1, FeederCount = 3, RawDate8 = [0x31, 0x30, 0x33, 0x31, 0x32, 0x30, 0xc0, 0x08], DateCode = "20031201" };
        MachinePreset.All[0].ApplyTo(s);
        var doc = new PatternDocument { Design = new Design(4, 2, [1, 2, 3, 9, 3, 2, 1, 9]), Settings = s };
        string wacPath = Path.Combine(dir, "EXPORT.WAC");
        var res = PatternFile.SaveToFile(doc, wacPath, "EXPORT.WAC", dirty: false);
        Check(res.Settings.WacFormat && res.Settings.PatternName == "EXPORT.WAC", "saved settings updated");
        Check(!doc.Settings.WacFormat && doc.Settings.PatternName == "PATTERN.MD", "caller doc.Settings not mutated");
        Same(res.FileBytes, File.ReadAllBytes(wacPath), "file written matches CompiledPattern");
    }
    finally
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
});

Test("AppSettings loads legacy JSON with removed AutoSave properties and deduplicates recent files per OS", () =>
{
    string dir = Path.Combine(Path.GetTempPath(), "ntcwt-settings-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try
    {
        string file = Path.Combine(dir, "settings.json");
        File.WriteAllText(file, """
        {
          "RecentFiles": ["C:\\tmp\\a.md"],
          "AutoSaveEnabled": true,
          "AutoSaveIntervalSeconds": 45,
          "ShowRulers": false
        }
        """);
        var loaded = AppSettings.Load(file);
        Check(!loaded.ShowRulers && loaded.RecentFiles.Count == 1, "legacy JSON loads cleanly");

        string p1 = Path.Combine(dir, "Demo.MD");
        string p2 = Path.Combine(dir, "demo.md");
        loaded.ClearRecentFiles(file);
        loaded.AddRecentFile(p1, file);
        loaded.AddRecentFile(p2, file);
        if (OperatingSystem.IsWindows())
            Check(loaded.RecentFiles.Count == 1 && loaded.RecentFiles[0] == Path.GetFullPath(p2), "Windows deduplicates ignoring case");
        else
            Check(loaded.RecentFiles.Count == 2, "Linux treats different case as distinct paths");

        for (int i = 0; i < 12; i++) loaded.AddRecentFile(Path.Combine(dir, $"F{i}.MD"), file);
        Check(loaded.RecentFiles.Count == 10, $"caps at 10, got {loaded.RecentFiles.Count}");
        Check(File.Exists(file) && !File.Exists(file + ".tmp"), "saved durably without leftover .tmp");
    }
    finally
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
});

Test("SessionStore.RestoreOrphans skips corrupted .MD files and still recovers other tabs and legacy autosaves", () =>
{
    string dir = Path.Combine(Path.GetTempPath(), "ntcwt-restore-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try
    {
        var s = new MdSettings { Mode = 1, FeederCount = 3 };
        MachinePreset.All[0].ApplyTo(s);
        var validDoc = new PatternDocument { Design = new Design(4, 2, [1, 2, 3, 9, 3, 2, 1, 9]), Settings = s };
        string goodMd = Path.Combine(dir, "GOOD.MD");
        string badMd = Path.Combine(dir, "BAD.MD");
        File.WriteAllBytes(goodMd, MdCodec.Compile(validDoc.Design, validDoc.Settings).FileBytes);
        var corrupt = (byte[])File.ReadAllBytes(goodMd).Clone();
        corrupt[0x34] = 0xFF; corrupt[0x35] = 0xFF; corrupt[0x36] = 0xFF; corrupt[0x37] = 0xFF;
        corrupt[0x1B2] = 0xFF; corrupt[0x1B3] = 0xFF; corrupt[0x1B4] = 0xFF; corrupt[0x1B5] = 0xFF;
        File.WriteAllBytes(badMd, corrupt);

        string sessRoot = Path.Combine(dir, "sessions");
        var storeA = new SessionStore(sessRoot, 1001, _ => false);
        var dirtyDoc = new PatternDocument { Design = new Design(2, 2, [1, 1, 2, 2]), Settings = s.CloneForNewDesign() };
        Check(storeA.Save([
            new() { FilePath = badMd, Dirty = false },
            new() { FilePath = goodMd, Dirty = false, CamX = 5, Zoom = 8 },
            new() { FilePath = null, Dirty = true, Content = PatternSnapshot.From(dirtyDoc, null), Version = 2 },
        ], active: 1), "saved orphan session");

        var legacyWriter = new AutoSaveStore(Path.Combine(dir, "legacy"), 999, _ => false);
        Check(legacyWriter.Save(dirtyDoc, null), "saved legacy autosave");

        var storeB = new SessionStore(sessRoot, 1002, _ => false);
        var legacyReader = new AutoSaveStore(Path.Combine(dir, "legacy"), 1002, _ => false);
        var restored = storeB.RestoreOrphans(legacyReader);
        Check(restored.Tabs.Count == 3, $"expected 3 restored tabs (good + dirty + legacy), got {restored.Tabs.Count}");
        Check(restored.MissingCount == 1, $"expected 1 skipped damaged file, got {restored.MissingCount}");
        Check(restored.UnsavedCount == 2, $"expected 2 unsaved tabs, got {restored.UnsavedCount}");
        Check(restored.ActiveIndex == 0, $"active was tab 1 (goodMd), which became index 0, got {restored.ActiveIndex}");
        Check(restored.Tabs[0].State.Path == goodMd && restored.Tabs[0].Info.Zoom == 8, "clean tab reopened");
    }
    finally
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
});

Test("CrashLog, PathComparer and SystemRemovableDrives behave safely across platforms", () =>
{
    string dir = Path.Combine(Path.GetTempPath(), "ntcwt-misc-" + Guid.NewGuid().ToString("N"));
    try
    {
        string? written = CrashLog.Write(new InvalidOperationException("boom"), "UnitTest", dir);
        Check(written != null && File.Exists(written) && File.ReadAllText(written).Contains("UnitTest") && File.ReadAllText(written).Contains("boom"),
            "CrashLog wrote entry");
        Check(PathComparer.Equals("abc", OperatingSystem.IsWindows() ? "ABC" : "abc"), "PathComparer matches OS");
        if (!OperatingSystem.IsWindows()) Check(!PathComparer.Equals("abc", "ABC"), "Linux PathComparer is case-sensitive");
        _ = SystemRemovableDrives.Instance.ListDrives();
        Check(!SystemRemovableDrives.Instance.IsRemovablePath(""), "empty path is not removable and does not throw");
    }
    finally
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
});

Test("Linux /proc/mounts: /media/<user> counts as USB, /mnt only when the block device is removable", () =>
{
    const string mounts =
        "/dev/nvme0n1p2 / ext4 rw,relatime 0 0\n" +
        "tmpfs /run tmpfs rw,nosuid 0 0\n" +
        "/dev/sdc1 /media/aran/USB\\040STICK vfat rw,nosuid 0 0\n" +
        "/dev/sdd1 /run/media/aran/BIGDISK exfat rw 0 0\n" +
        "/dev/sda1 /mnt/data ext4 rw 0 0\n" +
        "/dev/sdb1 /mnt/usb vfat rw 0 0\n" +
        "//nas/share /mnt/nas cifs rw 0 0\n" +
        "C:\\134 /mnt/c 9p rw 0 0\n" +
        "/dev/mmcblk0p1 /mnt/sd vfat rw 0 0\r\n" +
        "/dev/sde1 /media/other/STICK vfat rw 0 0\n" +
        "/dev/sdf1 /media/aran/GONE vfat rw 0 0\n";
    var removable = new HashSet<string> { "/dev/sdb1", "/dev/mmcblk0p1" };
    var found = SystemRemovableDrives.ParseRemovableMounts(mounts, "aran", removable.Contains, p => !p.EndsWith("/GONE"));
    var points = found.Select(f => f.MountPoint).ToList();
    Check(points.SequenceEqual(new[] { "/media/aran/USB STICK", "/run/media/aran/BIGDISK", "/mnt/usb", "/mnt/sd" }),
        "removable mounts: " + string.Join(", ", points));
    Check(found[0].Label == "USB STICK", $"label unescapes \\040, got '{found[0].Label}'");
    Check(SystemRemovableDrives.ParseRemovableMounts(mounts, "", _ => false, _ => true).Count == 0, "no user and nothing removable -> empty");

    Check(SystemRemovableDrives.BlockDeviceName("/dev/sdb1") == "sdb", "sdb1");
    Check(SystemRemovableDrives.BlockDeviceName("/dev/sdb") == "sdb", "sdb");
    Check(SystemRemovableDrives.BlockDeviceName("/dev/mmcblk0p1") == "mmcblk0", "mmcblk0p1");
    Check(SystemRemovableDrives.BlockDeviceName("/dev/nvme0n1p1") == "nvme0n1", "nvme0n1p1");
    Check(SystemRemovableDrives.BlockDeviceName("/dev/nvme0n1") == "nvme0n1", "nvme0n1");
    Check(SystemRemovableDrives.BlockDeviceName("//nas/share") == null && SystemRemovableDrives.BlockDeviceName("tmpfs") == null, "non-/dev sources");
});

Test("Editor: Undo/Redo back to the last saved state clears Dirty; un-tracked edits or evicted history stay Dirty", () =>
{
    // 1. Clean saved document -> edit -> undo back -> Dirty is false -> redo -> Dirty is true
    var e = NewEditor(4, 2, 1, 1, 1, 1, 9, 9, 9, 9);
    e.Dirty = false;
    Check(!e.Dirty, "initially clean");
    e.ActiveCode = 2;
    e.FillAt(0, 0, true);
    Check(e.Dirty, "dirty after edit");
    e.Undo();
    Check(!e.Dirty, "undo back to saved state clears Dirty");
    e.Redo();
    Check(e.Dirty, "redo moves away from saved state -> Dirty is true");

    // 2. Edit -> Save -> Undo (dirty again) -> Redo back to saved state -> Dirty is false
    e.Dirty = false; // saved at edited state
    e.Undo();
    Check(e.Dirty, "undoing past saved point is Dirty");
    e.Redo();
    Check(!e.Dirty, "redoing back to saved point clears Dirty");

    // 3. Branching edit from past the saved state can never become clean again without saving
    e.Undo();
    Check(e.Dirty, "before saved point");
    e.ActiveCode = 3;
    e.FillAt(0, 1, true);
    Check(e.Dirty, "branched edit");
    e.Undo();
    Check(e.Dirty, "undoing branch back to pre-save point is still Dirty (saved state is gone)");

    // 4. Settings/resize (F2/F3 single-notify path) and CancelLift + SwitchTo preserve clean-state tracking
    e = NewEditor(2, 2, 1, 1, 9, 9);
    e.Dirty = false;
    e.ChangeSettings(s => s.Mode = 2, width: 3, height: 2);
    Check(e.Dirty, "dirty after settings+resize");
    e.Undo();
    Check(!e.Dirty, "undo settings+resize restores clean state");

    e.Selection = new SelectionRect(0, 0, 1, 1);
    var lifted = e.LiftSelection()!;
    Check(e.CancelLift() && !e.Dirty, "CancelLift restores clean state");
    e.ActiveCode = 4;
    e.FillAt(0, 1, true); // edit -> dirty
    var tabB = Editor.NewDocument(new PatternDocument { Design = new Design(1, 1, [1]), Settings = new MdSettings() }, @"C:\x\B.MD");
    var tabA = e.SwitchTo(tabB);
    Check(!e.Dirty, "tab B is clean");
    e.SwitchTo(tabA);
    Check(e.Dirty, "tab A still dirty after switch");
    e.Undo();
    Check(!e.Dirty, "tab A undo back to clean after SwitchTo");

    // 5. History eviction past cap (40 steps) keeps Dirty true even after undoing everything remaining
    e = NewEditor(4, 1, 1, 1, 1, 1);
    e.Dirty = false;
    for (int i = 0; i < 45; i++)
    {
        e.PushUndo();
        e.D.Cells[0] = (byte)(i % 5 + 1);
        e.NotifyChanged();
    }
    while (e.CanUndo) e.Undo();
    Check(e.Dirty, "clean state was evicted from undo history -> remains Dirty");

    // 6. Un-tracked NotifyChanged() (no PushUndo, e.g. header name change) invalidates clean state
    e = NewEditor(2, 1, 1, 1);
    e.Dirty = false;
    e.ActiveCode = 2;
    e.FillAt(0, 0, true);
    e.Doc.Settings.PatternName = "RENAMED.MD";
    e.NotifyChanged();
    e.Undo();
    Check(e.Dirty, "un-tracked edit invalidates prior clean state");
});

// ---- real sample files from the original PaiLung NtcWT installation -----------------------------
string? legacy = new[]
{
    Environment.GetEnvironmentVariable("NTC_LEGACY_DIR"),
    // tests/NtcWT.Tests/bin/Debug/net8.0 -> repo root is five levels up; the (git-ignored) sample folder sits inside it.
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "PaiLung NtcWT"),
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "PaiLung NtcWT"),
}.Where(p => p != null).Select(p => Path.GetFullPath(p!)).FirstOrDefault(Directory.Exists);

// NTC_REQUIRE_SAMPLES=1 turns missing samples into failures, so a run that never checked the real files byte for
// byte can't pass (do this before trusting any codec change).
bool requireSamples = Environment.GetEnvironmentVariable("NTC_REQUIRE_SAMPLES") == "1";

void Missing(string what)
{
    if (requireSamples) { failed++; Console.WriteLine($"  ✗ {what} (NTC_REQUIRE_SAMPLES=1)"); }
    else { skipped++; Console.WriteLine($"  - {what}, skipped"); }
}

if (legacy == null)
{
    Console.WriteLine("\n(Sample folder 'PaiLung NtcWT' not found; set NTC_LEGACY_DIR to run byte-for-byte tests)");
    Missing("sample folder missing");
}
else
{
    Console.WriteLine($"\nSample folder: {legacy}");
    var samples = new (string File, int W, int H)[]
    {
        ("USER/12C.MD", 256, 21), ("USER/13C.MD", 256, 21), ("USER/2C.MD", 256, 21), ("USER/BC.MD", 256, 21),
        ("USER/A.MD", 256, 34), ("USER/H-13A.MD", 256, 120), ("USER/1C.MD", 256, 441), ("USER/0.MD", 256, 562),
        ("WAC/A.MD", 512, 1038), ("WAC/Test00.md", 2048, 2462),
    };
    foreach (var (file, w, h) in samples)
    {
        string path = Path.Combine(legacy, file);
        if (!File.Exists(path)) { Missing($"{file} missing"); continue; }
        Test($"{file}: decode {w}x{h}, re-encode and rebuild header byte-for-byte", () =>
        {
            byte[] original = File.ReadAllBytes(path);
            var raster = MdCodec.DecodeFile(original);
            Check(raster.Width == w && raster.Height == h, $"size {raster.Width}x{raster.Height}");
            Same(original, MdCodec.EncodeFile(raster), "re-encoded file");
            Same(original[..MdCodec.HeaderSize], MdCodec.BuildHeader(MdCodec.ParseHeaderSettings(raster.Header)), "rebuilt header");
        });
    }

    // A resized logical design must not keep the old width in the 0x200 table's FFE6 record.
    foreach (var file in new[] { "USER/0.MD", "USER/H-13A.MD" })
    {
        string path = Path.Combine(legacy, file);
        if (!File.Exists(path)) { Missing($"{file} missing (widen test)"); continue; }
        Test($"{file}: widen by 10 and compile — FFE6 width follows the new width", () =>
        {
            var doc = PatternFile.Open(File.ReadAllBytes(path));
            Check(!doc.RawRows, "expected a logical design");
            var d = doc.Design;
            var wider = Design.Blank(d.Width + 10, d.Height);
            for (int y = 0; y < d.Height; y++) Array.Copy(d.Cells, y * d.Width, wider.Cells, y * wider.Width, d.Width);
            var s = MdCodec.ParseHeaderSettings(MdCodec.Compile(wider, doc.Settings).Header);
            Check(s.LogicalWidth == wider.Width && s.WidthFfe6 == wider.Width, $"logical {s.LogicalWidth}, FFE6 {s.WidthFfe6}");
        });
    }

    // Opening in the editor and saving again must give the machine the identical file.
    foreach (var file in samples.Select(x => x.File))
    {
        string path = Path.Combine(legacy, file);
        if (!File.Exists(path)) { Missing($"{file} missing (open/save test)"); continue; }
        Test($"{file}: open in editor and save again gives the identical file", () =>
        {
            byte[] original = File.ReadAllBytes(path);
            var doc = PatternFile.Open(original);
            Same(original, PatternFile.Compile(doc).FileBytes, $"saved file ({(doc.RawRows ? "machine rows" : "logical design")})");
        });
    }
}

Console.WriteLine($"\n=== {passed} passed, {failed} failed, {skipped} skipped ===");
return failed == 0 ? 0 : 1;
