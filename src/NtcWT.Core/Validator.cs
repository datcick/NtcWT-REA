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

        int storageHeight = mode == 1 ? d.Height * feederCount : d.Height;
        if (storageHeight > 65535)
            r.Errors.Add(new("ERR_HEIGHT_OVERFLOW", $"จำนวนแถวในเครื่อง ({storageHeight}) เกินขีดจำกัด 65,535 แถว"));

        bool invalidFound = false;
        for (int i = 0; i < d.Cells.Length; i++)
        {
            byte code = d.Cells[i];
            if (code > 15)
            {
                if (!invalidFound)
                {
                    int ix = i % d.Width, iy = i / d.Width;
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

        for (int y = 0; y < d.Height; y++)
        {
            int run = 0;
            for (int x = 0; x < d.Width; x++)
            {
                run = d.Cells[y * d.Width + x] == Palette.Miss ? run + 1 : 0;
                if (run > maxFloat)
                {
                    r.Warnings.Add(new("WARN_LONG_FLOAT",
                        $"ด้ายลอยยาว {run} เข็มติดกันที่แถว {y} (x={x}) ควรแทรก TUCK กันด้ายเกี่ยว", x, y));
                    return r;
                }
            }
        }
        return r;
    }
}
