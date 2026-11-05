namespace NtcWT.Core;

/// <summary>BMP and PCX writers/readers for pattern grids, using the NTC palette.</summary>
public static class ImageCodecs
{
    static void U16(byte[] b, int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }
    static void U32(byte[] b, int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24); }
    static int R16(byte[] b, int o) => b[o] | (b[o + 1] << 8);

    static void BmpHeaders(byte[] o, int width, int height, int bpp, int dataOffset, int pixelBytes, int colors)
    {
        o[0] = (byte)'B'; o[1] = (byte)'M';
        U32(o, 2, o.Length);
        U32(o, 10, dataOffset);
        U32(o, 14, 40);
        U32(o, 18, width);
        U32(o, 22, height); // bottom-up
        U16(o, 26, 1);
        U16(o, 28, bpp);
        U32(o, 34, pixelBytes);
        U32(o, 38, 2835);
        U32(o, 42, 2835);
        U32(o, 46, colors);
        U32(o, 50, colors);
    }

    public static byte[] EncodeBmp24(Design d)
    {
        int stride = (d.Width * 3 + 3) & ~3;
        var o = new byte[54 + stride * d.Height];
        BmpHeaders(o, d.Width, d.Height, 24, 54, stride * d.Height, 0);
        for (int y = 0; y < d.Height; y++)
        {
            int src = (d.Height - 1 - y) * d.Width, dst = 54 + y * stride;
            for (int x = 0; x < d.Width; x++)
            {
                var (r, g, b) = Palette.Rgb(d.Cells[src + x]);
                o[dst + x * 3] = b; o[dst + x * 3 + 1] = g; o[dst + x * 3 + 2] = r;
            }
        }
        return o;
    }

    /// <summary>8-bit indexed BMP whose palette index equals the NTC code.</summary>
    public static byte[] EncodeBmp8(Design d)
    {
        int stride = (d.Width + 3) & ~3;
        int dataOffset = 54 + 256 * 4;
        var o = new byte[dataOffset + stride * d.Height];
        BmpHeaders(o, d.Width, d.Height, 8, dataOffset, stride * d.Height, 256);
        for (int i = 0; i < 256; i++)
        {
            var (r, g, b) = Palette.Rgb((byte)i);
            o[54 + i * 4] = b; o[54 + i * 4 + 1] = g; o[54 + i * 4 + 2] = r;
        }
        for (int y = 0; y < d.Height; y++)
            Array.Copy(d.Cells, (d.Height - 1 - y) * d.Width, o, dataOffset + y * stride, d.Width);
        return o;
    }

    /// <summary>ZSoft PCX v5, 8-bit RLE with a 256-colour VGA palette.</summary>
    public static byte[] EncodePcx(Design d)
    {
        int bytesPerLine = d.Width + (d.Width & 1);
        var o = new List<byte>(128 + d.Cells.Length + 769);
        var hdr = new byte[128];
        hdr[0] = 0x0a; hdr[1] = 5; hdr[2] = 1; hdr[3] = 8;
        U16(hdr, 8, d.Width - 1);
        U16(hdr, 10, d.Height - 1);
        U16(hdr, 12, 72);
        U16(hdr, 14, 72);
        for (int i = 0; i < 16; i++)
        {
            var (r, g, b) = Palette.Rgb((byte)i);
            hdr[16 + i * 3] = r; hdr[17 + i * 3] = g; hdr[18 + i * 3] = b;
        }
        hdr[65] = 1;
        U16(hdr, 66, bytesPerLine);
        U16(hdr, 68, 1);
        o.AddRange(hdr);

        var line = new byte[bytesPerLine];
        for (int y = 0; y < d.Height; y++)
        {
            Array.Fill(line, Palette.Miss);
            Array.Copy(d.Cells, y * d.Width, line, 0, d.Width);
            for (int x = 0; x < bytesPerLine;)
            {
                byte v = line[x];
                int run = 1;
                while (x + run < bytesPerLine && line[x + run] == v && run < 63) run++;
                if (run > 1 || (v & 0xc0) == 0xc0) { o.Add((byte)(0xc0 | run)); o.Add(v); }
                else o.Add(v);
                x += run;
            }
        }
        o.Add(0x0c);
        for (int i = 0; i < 256; i++)
        {
            var (r, g, b) = Palette.Rgb((byte)i);
            o.Add(r); o.Add(g); o.Add(b);
        }
        return o.ToArray();
    }

    public static Design DecodePcx(byte[] buf, IReadOnlyCollection<byte>? allowed = null)
    {
        if (buf.Length < 128 || buf[0] != 0x0a) throw new MdFormatException("Invalid PCX header signature");
        int bpp = buf[3], planes = buf[65], bytesPerLine = R16(buf, 66);
        int width = R16(buf, 8) - R16(buf, 4) + 1;
        int height = R16(buf, 10) - R16(buf, 6) + 1;
        if (bpp != 8 || planes != 1)
            throw new MdFormatException($"รองรับเฉพาะ PCX 8-bit 1 plane (ไฟล์นี้ {bpp}bpp, {planes} planes)");
        // Same limits as Editor.Resize; a damaged header otherwise overflows the cell array.
        if (width <= 0 || height <= 0 || width > 16384 || height > 65535)
            throw new MdFormatException($"ขนาดภาพใน PCX ไม่ถูกต้อง ({width}×{height})");

        bool hasPalette = buf.Length > 769 && buf[^769] == 0x0c;
        var codeMap = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            if (hasPalette)
            {
                int p = buf.Length - 768 + i * 3;
                codeMap[i] = Palette.Nearest(buf[p], buf[p + 1], buf[p + 2], allowed);
            }
            else codeMap[i] = i <= 15 && (allowed == null || allowed.Contains((byte)i)) ? (byte)i : Palette.Miss;
        }

        var d = Design.Blank(width, height);
        int src = 128, dataEnd = hasPalette ? buf.Length - 769 : buf.Length;
        for (int y = 0; y < height; y++)
        {
            int idx = 0;
            while (idx < bytesPerLine && src < dataEnd)
            {
                byte b = buf[src++];
                int count = 1;
                byte v = b;
                if ((b & 0xc0) == 0xc0)
                {
                    count = b & 0x3f;
                    v = src < dataEnd ? buf[src++] : (byte)0;
                }
                for (int k = 0; k < count && idx < bytesPerLine; k++, idx++)
                    if (idx < width) d.Cells[y * width + idx] = codeMap[v];
            }
        }
        return d;
    }

    /// <summary>Resizes 32-bit BGRA pixel buffer to target dimensions.</summary>
    public static byte[] ResizeBgra(int srcW, int srcH, byte[] src, int dstW, int dstH, bool smooth)
    {
        if (srcW == dstW && srcH == dstH) return (byte[])src.Clone();
        var dst = new byte[dstW * dstH * 4];
        if (!smooth)
        {
            for (int y = 0; y < dstH; y++)
            {
                int sy = Math.Clamp(y * srcH / dstH, 0, srcH - 1);
                int srcRow = sy * srcW * 4;
                int dstRow = y * dstW * 4;
                for (int x = 0; x < dstW; x++)
                {
                    int sx = Math.Clamp(x * srcW / dstW, 0, srcW - 1);
                    int sp = srcRow + sx * 4;
                    int dp = dstRow + x * 4;
                    dst[dp] = src[sp];
                    dst[dp + 1] = src[sp + 1];
                    dst[dp + 2] = src[sp + 2];
                    dst[dp + 3] = src[sp + 3];
                }
            }
            return dst;
        }

        for (int y = 0; y < dstH; y++)
        {
            float fy = (y + 0.5f) * srcH / dstH - 0.5f;
            int y0 = Math.Clamp((int)MathF.Floor(fy), 0, srcH - 1);
            int y1 = Math.Clamp(y0 + 1, 0, srcH - 1);
            float yWeight = Math.Clamp(fy - y0, 0f, 1f);

            int dstRow = y * dstW * 4;
            int srcRow0 = y0 * srcW * 4;
            int srcRow1 = y1 * srcW * 4;

            for (int x = 0; x < dstW; x++)
            {
                float fx = (x + 0.5f) * srcW / dstW - 0.5f;
                int x0 = Math.Clamp((int)MathF.Floor(fx), 0, srcW - 1);
                int x1 = Math.Clamp(x0 + 1, 0, srcW - 1);
                float xWeight = Math.Clamp(fx - x0, 0f, 1f);

                int p00 = srcRow0 + x0 * 4;
                int p10 = srcRow0 + x1 * 4;
                int p01 = srcRow1 + x0 * 4;
                int p11 = srcRow1 + x1 * 4;

                int dp = dstRow + x * 4;
                for (int c = 0; c < 4; c++)
                {
                    float top = src[p00 + c] * (1f - xWeight) + src[p10 + c] * xWeight;
                    float bot = src[p01 + c] * (1f - xWeight) + src[p11 + c] * xWeight;
                    dst[dp + c] = (byte)Math.Clamp((int)MathF.Round(top * (1f - yWeight) + bot * yWeight), 0, 255);
                }
            }
        }
        return dst;
    }

    /// <summary>Maps 32-bit BGRA pixels (top-down) to NTC codes, optionally only to <paramref name="allowed"/> codes.</summary>
    public static Design FromBgra(int width, int height, byte[] bgra, IReadOnlyCollection<byte>? allowed = null)
    {
        var cells = new byte[width * height];
        for (int i = 0; i < cells.Length; i++)
            cells[i] = Palette.Nearest(bgra[i * 4 + 2], bgra[i * 4 + 1], bgra[i * 4], allowed);
        return new Design(width, height, cells);
    }
}
