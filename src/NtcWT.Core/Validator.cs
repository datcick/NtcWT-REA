namespace NtcWT.Core;

public sealed record ValidationIssue(string Code, string Message, int? X = null, int? Y = null);

public sealed class ValidationResult
{
    public List<ValidationIssue> Errors { get; } = [];
    public List<ValidationIssue> Warnings { get; } = [];
    public int[] ColorUsage { get; } = new int[16];
    public bool IsValid => Errors.Count == 0;
}

/// <summary>Pre-flight safety checks run before writing a file for the machine (port of validatePatternBeforeCompile).</summary>
public static class Validator
{
    /// <summary>
    /// Codes that survive compiling: in Mode 1 only MISS and the yarn codes that have a c_table bit,
    /// in Modes 2/3 all 16 palette codes.
    /// </summary>
    public static IReadOnlyCollection<byte> UsableCodes(MdSettings s)
    {
        if ((s.Mode == 0 ? 1 : s.Mode) != 1) return Palette.Codes.Select(c => c.Code).ToArray();
        var cTable = s.CTable ?? MdCodec.DefaultCTable();
        var codes = new SortedSet<byte> { Palette.Miss };
        foreach (byte b in cTable.Take(32))
            if (b != 0xff && MdCodec.RecolorTable[b] < 16) codes.Add(MdCodec.RecolorTable[b]);
        return codes;
    }

    public static ValidationResult Validate(Design d, MdSettings s, int maxFloat = 16)
    {
        var r = new ValidationResult();
        int mode = s.Mode == 0 ? 1 : s.Mode;
        int feederCount = Math.Max(1, s.FeederCount);

        if (d.Width <= 0 || d.Height <= 0)
            r.Errors.Add(new("ERR_EMPTY_DIM", $"ขนาดลายไม่ถูกต้อง: {d.Width}×{d.Height}"));
        if (s.Needles > 0 && d.Width > s.Needles)
            r.Errors.Add(new("ERR_WIDTH_EXCEEDS_NEEDLES",
                $"ความกว้างลาย ({d.Width}) มากกว่าจำนวนเข็ม ({s.Needles}) เครื่องจะถักผิด"));
        if (s.Needles > 0 && d.Width > 0 && s.Needles % d.Width != 0)
            r.Warnings.Add(new("WARN_SEAM_MISMATCH",
                $"ความกว้างลาย ({d.Width}) หารจำนวนเข็ม ({s.Needles}) ไม่ลงตัว เหลือ {s.Needles % d.Width} เข็ม อาจเห็นรอยต่อ"));

        long storageHeight = mode == 1 ? (long)d.Height * feederCount : d.Height;
        if (storageHeight > MdCodec.MaxHeight)
            r.Errors.Add(new("ERR_HEIGHT_OVERFLOW", $"จำนวนแถวในเครื่อง ({storageHeight:N0}) เกินขีดจำกัด {MdCodec.MaxHeight:N0} แถว"));

        bool invalidFound = false;
        int widthForCoords = Math.Max(1, d.Width);
        for (int i = 0; i < d.Cells.Length; i++)
        {
            byte code = d.Cells[i];
            if (code > 15)
            {
                if (!invalidFound)
                {
                    int ix = i % widthForCoords, iy = i / widthForCoords;
                    r.Errors.Add(new("ERR_INVALID_PIXEL",
                        $"รหัสสีไม่ถูกต้อง ({code}) ที่ตำแหน่ง ({ix}, {iy}) ใช้ได้เฉพาะ 0..15", ix, iy));
                }
                invalidFound = true;
            }
            else r.ColorUsage[code]++;
        }

        if (mode == 1)
        {
            var cTable = s.CTable ?? MdCodec.DefaultCTable();
            for (byte code = 0; code < 16; code++)
            {
                if (r.ColorUsage[code] == 0 || code == Palette.Miss) continue;
                int bitIdx = -1;
                for (int b = 0; b < 32 && b < cTable.Length; b++)
                {
                    if (cTable[b] != 0xff && MdCodec.RecolorTable[cTable[b]] == code) { bitIdx = b; break; }
                }
                int firstOcc = Array.IndexOf(d.Cells, code);
                int? ox = firstOcc >= 0 ? firstOcc % d.Width : null;
                int? oy = firstOcc >= 0 ? firstOcc / d.Width : null;
                if (bitIdx < 0)
                {
                    // The compiler turns any code without a c_table bit into MISS, including TUCK (8) and 0/11..15.
                    r.Warnings.Add(new("WARN_CODE_DROPPED",
                        $"สีรหัส {code} ({Palette.Codes[code].Name}, {r.ColorUsage[code]:N0} จุด) ใช้ใน Mode 1 ไม่ได้ จะกลายเป็น MISS ทั้งหมด" +
                        (code == Palette.Tuck ? " — ใน Mode 1 การคล้องกำหนดที่ตาราง Feeder (T)" : ""), ox, oy));
                    continue;
                }
                uint bit = 1u << bitIdx;
                bool active = false;
                for (int f = 0; f < feederCount && f < MdSettings.MaxFeeders; f++)
                    if (((s.KnitMasks[f] | s.TuckMasks[f]) & bit) != 0) { active = true; break; }
                if (!active)
                    r.Warnings.Add(new("WARN_ORPHAN_COLOR",
                        $"สี {code} ({r.ColorUsage[code]} จุด) ไม่ได้เปิด KNIT/TUCK ในฟีดเดอร์ใดเลย จะกลายเป็น MISS ทั้งหมด", ox, oy));
            }
            for (int f = 0; f < feederCount && f < MdSettings.MaxFeeders; f++)
                if (s.KnitMasks[f] == 0 && s.TuckMasks[f] == 0)
                    r.Warnings.Add(new("WARN_DEAD_FEEDER", $"ฟีดเดอร์ F{f + 1} ไม่มี KNIT และ TUCK เลย จะเป็น MISS ทั้งแถว"));
        }

        if (d.Width > 0) CheckFloats(d, s, mode, feederCount, maxFloat, r);
        return r;
    }

    /// <summary>At most this many long-float rows are listed one by one; the rest go into one summary line.</summary>
    public const int MaxFloatWarnings = 20;

    /// <summary>
    /// Long floats on the machine rows, not the drawn ones: in Mode 1 every feeder misses (floats) wherever it
    /// neither knits nor tucks the drawn colour, so a design with no MISS at all can still float a long way.
    /// The machine is circular and the pattern repeats around it, so a float can run from the end of a row
    /// into its start.
    /// </summary>
    static void CheckFloats(Design d, MdSettings s, int mode, int feederCount, int maxFloat, ValidationResult r)
    {
        int passes = mode == 1 ? Math.Min(feederCount, MdSettings.MaxFeeders) : 1;
        var maps = new byte[passes][];
        if (mode == 1) for (int f = 0; f < passes; f++) maps[f] = MdCodec.Mode1FeederMap(s, f);

        var row = new byte[d.Width];
        int listed = 0, more = 0, longest = 0, longestX = 0, longestY = 0, longestFeeder = 0;
        for (int y = 0; y < d.Height; y++)
        {
            var src = d.Cells.AsSpan(y * d.Width, d.Width);
            for (int f = 0; f < passes; f++)
            {
                // A feeder with no KNIT and no TUCK at all already has its own WARN_DEAD_FEEDER.
                if (mode == 1 && s.KnitMasks[f] == 0 && s.TuckMasks[f] == 0) continue;
                if (mode == 1) for (int x = 0; x < row.Length; x++) row[x] = maps[f][src[x]];
                else src.CopyTo(row);

                var (run, start) = LongestFloat(row);
                if (run <= maxFloat) continue;
                if (run > longest) (longest, longestX, longestY, longestFeeder) = (run, start, y, f);
                if (listed == MaxFloatWarnings) { more++; continue; }
                listed++;
                string where = mode == 1 ? $"แถว {y} Feeder F{f + 1}" : $"แถว {y}";
                string extent = run >= d.Width ? "ทั้งแถว" : $"x={start}..{(start + run - 1) % d.Width}";
                r.Warnings.Add(new("WARN_LONG_FLOAT",
                    $"ด้ายลอยยาว {run} เข็มติดกันที่{where} ({extent}) ควรแทรก TUCK กันด้ายเกี่ยว", start, y));
            }
        }
        if (more > 0)
        {
            string where = mode == 1 ? $"แถว {longestY} Feeder F{longestFeeder + 1}" : $"แถว {longestY}";
            r.Warnings.Add(new("WARN_LONG_FLOAT",
                $"ด้ายลอยยาวอีก {more:N0} จุดที่ไม่ได้แสดง — ยาวที่สุด {longest} เข็มที่{where}", longestX, longestY));
        }
    }

    /// <summary>Longest run of MISS in a circular row and where it starts; a row of nothing but MISS floats its full width.</summary>
    public static (int Length, int Start) LongestFloat(ReadOnlySpan<byte> row)
    {
        int w = row.Length;
        int anchor = row.IndexOfAnyExcept(Palette.Miss);
        if (anchor < 0) return (w, 0);
        // Walking once around from a stitch that isn't MISS means a run never has to be split at the row end.
        int best = 0, bestStart = 0, run = 0, start = 0;
        for (int k = 1; k <= w; k++)
        {
            int x = (anchor + k) % w;
            if (row[x] != Palette.Miss) { run = 0; continue; }
            if (run++ == 0) start = x;
            if (run > best) (best, bestStart) = (run, start);
        }
        return (best, bestStart);
    }
}
