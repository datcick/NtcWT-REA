namespace NtcWT.Core;

public readonly record struct CodeInfo(byte Code, string Name, string Short, string Role, byte R, byte G, byte B);

/// <summary>Standard PaiLung NTC 16-color palette (Wt_dvc.dat colour order, sRGB values).</summary>
public static class Palette
{
    public const byte Tuck = 8;
    public const byte Miss = 9;

    public static readonly CodeInfo[] Codes =
    [
        new(0, "Control 0", "C0", "ctrl", 15, 23, 42),
        new(1, "Yarn 1 (KNIT C1)", "C1", "knit", 232, 73, 84),
        new(2, "Yarn 2 (KNIT C2)", "C2", "knit", 39, 146, 230),
        new(3, "Yarn 3 (KNIT C3)", "C3", "knit", 245, 187, 54),
        new(4, "Yarn 4 (KNIT C4)", "C4", "knit", 70, 177, 120),
        new(5, "Yarn 5 (KNIT C5)", "C5", "knit", 162, 107, 209),
        new(6, "Yarn 6 (KNIT C6)", "C6", "knit", 42, 183, 194),
        new(7, "Yarn 7 (KNIT C7)", "C7", "knit", 236, 132, 50),
        new(8, "TUCK (คล้องห่วง)", "TK", "tuck", 100, 116, 139),
        new(9, "MISS / WELT (ลอยเข็ม)", "MS", "miss", 30, 41, 59),
        new(10, "Yarn 8 (KNIT C8)", "C8", "knit", 244, 63, 94),
        new(11, "Reserve 11", "11", "reserve", 51, 65, 85),
        new(12, "Reserve 12", "12", "reserve", 71, 85, 105),
        new(13, "Reserve 13", "13", "reserve", 148, 163, 184),
        new(14, "Reserve 14", "14", "reserve", 203, 213, 225),
        new(15, "Reserve 15", "15", "reserve", 241, 245, 249),
    ];

    /// <summary>Colour used for codes outside 0..15 (shown pink so they stand out).</summary>
    public static readonly (byte R, byte G, byte B) Invalid = (236, 72, 153);

    public static (byte R, byte G, byte B) Rgb(byte code) =>
        code < Codes.Length ? (Codes[code].R, Codes[code].G, Codes[code].B) : Invalid;

    /// <summary>Exact palette match, else nearest colour by squared RGB distance, optionally among <paramref name="allowed"/> codes only.</summary>
    public static byte Nearest(byte r, byte g, byte b, IReadOnlyCollection<byte>? allowed = null)
    {
        int best = Miss, bestDist = int.MaxValue;
        foreach (var c in Codes)
        {
            if (allowed != null && !allowed.Contains(c.Code)) continue;
            int dr = r - c.R, dg = g - c.G, db = b - c.B;
            int dist = dr * dr + dg * dg + db * db;
            if (dist < bestDist) { bestDist = dist; best = c.Code; }
        }
        return (byte)best;
    }
}
