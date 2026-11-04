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
    string expect = "1" + DateTime.Today.ToString("yyMM") + DateTime.Today.ToString("dd")[0];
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

// ---- real sample files from the original PaiLung NtcWT installation -----------------------------
string? legacy = new[]
{
    Environment.GetEnvironmentVariable("NTC_LEGACY_DIR"),
    // tests/NtcWT.Tests/bin/Debug/net8.0 -> repo root is five levels up; the (git-ignored) sample folder sits inside it.
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "PaiLung NtcWT"),
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "PaiLung NtcWT"),
}.Where(p => p != null).Select(p => Path.GetFullPath(p!)).FirstOrDefault(Directory.Exists);

if (legacy == null)
{
    Console.WriteLine("\n(Sample folder 'PaiLung NtcWT' not found; set NTC_LEGACY_DIR to run byte-for-byte tests)");
    skipped++;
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
        if (!File.Exists(path)) { skipped++; Console.WriteLine($"  - {file} missing, skipped"); continue; }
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
        if (!File.Exists(path)) { skipped++; continue; }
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
        if (!File.Exists(path)) { skipped++; continue; }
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
