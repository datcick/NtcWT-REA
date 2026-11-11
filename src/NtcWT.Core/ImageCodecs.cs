using System.Buffers.Binary;
using System.IO.Compression;

namespace NtcWT.Core;

/// <summary>BMP, PCX and PNG writers/readers for pattern grids, using the NTC palette.</summary>
public static class ImageCodecs
{
    public const long MaxExportPixels = 200_000_000;

    static void ValidateExportSize(Design d, int repeat = 1)
    {
        if (d.Width <= 0 || d.Height <= 0 || repeat <= 0)
            throw new MdFormatException("ขนาดลายไม่ถูกต้องสำหรับการส่งออก");
        long w = (long)d.Width * repeat;
        long h = (long)d.Height * repeat;
        long pixels = w * h;
        if (pixels > MaxExportPixels || w > int.MaxValue || h > int.MaxValue)
            throw new MdFormatException($"ลายใหญ่เกินกว่าจะส่งออกเป็นรูปภาพ ({w:N0}×{h:N0} = {pixels:N0} พิกเซล, สูงสุด {MaxExportPixels:N0} พิกเซล)");
    }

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
        ValidateExportSize(d);
        long strideL = ((long)d.Width * 3 + 3) & ~3L;
        long total = 54 + strideL * d.Height;
        if (total > Array.MaxLength)
            throw new MdFormatException($"ลายใหญ่เกินกว่าจะส่งออกเป็นไฟล์ BMP 24-bit ({d.Width:N0}×{d.Height:N0})");
        int stride = (int)strideL;
        var o = new byte[(int)total];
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
        ValidateExportSize(d);
        int dataOffset = 54 + 256 * 4;
        long strideL = (d.Width + 3L) & ~3L;
        long total = dataOffset + strideL * d.Height;
        if (total > Array.MaxLength)
            throw new MdFormatException($"ลายใหญ่เกินกว่าจะส่งออกเป็นไฟล์ BMP 8-bit ({d.Width:N0}×{d.Height:N0})");
        int stride = (int)strideL;
        var o = new byte[(int)total];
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
        ValidateExportSize(d);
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
        // Same limits as MdCodec/Editor.Resize; a damaged header otherwise overflows the cell array.
        if (width <= 0 || height <= 0 || width > MdCodec.MaxWidth || height > MdCodec.MaxHeight)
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
        if (srcW <= 0 || srcH <= 0 || dstW <= 0 || dstH <= 0 || dstW > MdCodec.MaxWidth || dstH > MdCodec.MaxHeight)
            throw new MdFormatException($"ขนาดภาพไม่ถูกต้อง ({dstW}×{dstH})");
        long dstBytes = (long)dstW * dstH * 4;
        long srcBytes = (long)srcW * srcH * 4;
        if (dstBytes > Array.MaxLength || src.Length < srcBytes)
            throw new MdFormatException($"ขนาดภาพ {dstW}×{dstH} ใหญ่เกินกว่าจะแปลงได้");
        if (srcW == dstW && srcH == dstH) return (byte[])src.Clone();
        var dst = new byte[(int)dstBytes];
        if (!smooth)
        {
            for (int y = 0; y < dstH; y++)
            {
                int sy = (int)Math.Clamp((long)y * srcH / dstH, 0, srcH - 1);
                int srcRow = sy * srcW * 4;
                int dstRow = y * dstW * 4;
                for (int x = 0; x < dstW; x++)
                {
                    int sx = (int)Math.Clamp((long)x * srcW / dstW, 0, srcW - 1);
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
        if (width <= 0 || height <= 0 || width > MdCodec.MaxWidth || height > MdCodec.MaxHeight)
            throw new MdFormatException($"ขนาดภาพไม่ถูกต้อง ({width}×{height})");
        long cellCount = (long)width * height;
        if (bgra.Length < cellCount * 4)
            throw new MdFormatException("ข้อมูลพิกเซลของภาพไม่ครบตามขนาด");
        var cells = new byte[(int)cellCount];
        for (int i = 0; i < cells.Length; i++)
            cells[i] = Palette.Nearest(bgra[i * 4 + 2], bgra[i * 4 + 1], bgra[i * 4], allowed);
        return new Design(width, height, cells);
    }

    static readonly uint[] Crc32Table = BuildCrc32Table();

    static uint[] BuildCrc32Table()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    static uint UpdateCrc32(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte b in data) crc = Crc32Table[(crc ^ b) & 0xff] ^ (crc >> 8);
        return crc;
    }

    static void WritePngChunk(Stream s, ReadOnlySpan<byte> type4, ReadOnlySpan<byte> data)
    {
        Span<byte> lenBuf = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBuf, data.Length);
        s.Write(lenBuf);
        s.Write(type4);
        s.Write(data);
        uint crc = UpdateCrc32(UpdateCrc32(0xffffffffu, type4), data) ^ 0xffffffffu;
        Span<byte> crcBuf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBuf, crc);
        s.Write(crcBuf);
    }

    /// <summary>Encodes the pattern (optionally tiled <paramref name="repeat"/>×<paramref name="repeat"/>) as a 24-bit RGB PNG.</summary>
    public static byte[] EncodePng(Design d, int repeat = 1)
    {
        ValidateExportSize(d, repeat);
        int w = d.Width * repeat, h = d.Height * repeat;
        using var outMs = new MemoryStream();
        outMs.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0d, 0x0a, 0x1a, 0x0a]);

        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr[..4], w);
        BinaryPrimitives.WriteInt32BigEndian(ihdr[4..8], h);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 2; // color type 2 = RGB
        WritePngChunk(outMs, "IHDR"u8, ihdr);

        using var idatMs = new MemoryStream();
        using (var zlib = new ZLibStream(idatMs, CompressionLevel.Fastest, leaveOpen: true))
        {
            var scanline = new byte[1 + w * 3];
            scanline[0] = 0; // filter None
            int unitBytes = d.Width * 3;
            for (int y = 0; y < h; y++)
            {
                int srcRow = (y % d.Height) * d.Width;
                for (int x = 0; x < d.Width; x++)
                {
                    var (r, g, b) = Palette.Rgb(d.Cells[srcRow + x]);
                    int o = 1 + x * 3;
                    scanline[o] = r; scanline[o + 1] = g; scanline[o + 2] = b;
                }
                for (int rep = 1; rep < repeat; rep++)
                    Buffer.BlockCopy(scanline, 1, scanline, 1 + rep * unitBytes, unitBytes);
                zlib.Write(scanline);
            }
        }
        WritePngChunk(outMs, "IDAT"u8, idatMs.GetBuffer().AsSpan(0, (int)idatMs.Length));
        WritePngChunk(outMs, "IEND"u8, ReadOnlySpan<byte>.Empty);
        return outMs.ToArray();
    }
}
