namespace NtcWT.Core;

/// <summary>A small picture of a pattern as Bgr32 pixels (0xFFRRGGBB), for file browsers.</summary>
public sealed record Thumbnail(int Width, int Height, int[] Pixels);

/// <summary>Picture and file-type check for the pattern browser (open dialog and USB), like RAMBO's open dialog (docs/ref-rambo.md).</summary>
public static class PatternThumbnail
{
    static readonly int[] Bgr32 = BuildColours();

    static int[] BuildColours()
    {
        var t = new int[256];
        for (int i = 0; i < 256; i++)
        {
            var (r, g, b) = Palette.Rgb((byte)i);
            t[i] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
        }
        return t;
    }

    /// <summary>
    /// True when a file's first bytes are an NTC header the decoder accepts: the full 1,024-byte header with the
    /// "@SUBPTKF" marker at 0x100, or the "@HDR  3J" WAC prefix. Checked on content, not the name, so a pattern
    /// saved without its extension is still found.
    /// </summary>
    public static bool LooksLikePattern(ReadOnlySpan<byte> head) =>
        head.Length >= MdCodec.HeaderSize &&
        (head.Slice(0x100, 8).SequenceEqual("@SUBPTKF"u8) || head[..8].SequenceEqual("@HDR  3J"u8));

    /// <summary>
    /// The design scaled to fit inside max × max with its proportions kept: whole-number enlargement for small
    /// designs (every stitch stays a clean square), nearest stitch when shrinking.
    /// </summary>
    public static Thumbnail Render(Design d, int maxWidth, int maxHeight)
    {
        if (d.Width <= 0 || d.Height <= 0 || maxWidth <= 0 || maxHeight <= 0)
            throw new ArgumentException("Design and thumbnail sizes must be positive");
        double fit = Math.Min((double)maxWidth / d.Width, (double)maxHeight / d.Height);
        if (fit > 1) fit = Math.Floor(fit);
        int w = Math.Clamp((int)(d.Width * fit), 1, maxWidth), h = Math.Clamp((int)(d.Height * fit), 1, maxHeight);

        var px = new int[w * h];
        for (int y = 0; y < h; y++)
        {
            int row = Math.Min(d.Height - 1, (int)(y / fit)) * d.Width;
            for (int x = 0; x < w; x++)
                px[y * w + x] = Bgr32[d.Cells[row + Math.Min(d.Width - 1, (int)(x / fit))]];
        }
        return new Thumbnail(w, h, px);
    }
}
