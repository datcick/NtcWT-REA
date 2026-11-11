using System.Text;

namespace NtcWT.Core;

public sealed class TokenStats
{
    public int Literal, Rle1B, Block1C, Block1D, Long1E, Block1F;
}

/// <summary>Storage-level raster as it lives in the .MD file (mirrored, feeder-expanded rows).</summary>
public sealed class Raster
{
    public required byte[] Header { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public required byte[] Cells { get; init; }
    public MdSettings? Settings { get; init; }
    public TokenStats Stats { get; init; } = new();
}

/// <summary>Logical design grid as the user draws it (one code per stitch).</summary>
public sealed class Design(int width, int height, byte[] cells)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public byte[] Cells { get; } = cells;

    public static Design Blank(int width, int height, byte fill = Palette.Miss)
    {
        long count = (long)width * height;
        if (width <= 0 || height <= 0 || width > MdCodec.MaxWidth || height > MdCodec.MaxHeight || count > int.MaxValue)
            throw new MdFormatException($"Pattern dimensions {width}×{height} are outside the supported 1..{MdCodec.MaxWidth} × 1..{MdCodec.MaxHeight} range");
        var cells = new byte[(int)count];
        Array.Fill(cells, fill);
        return new Design(width, height, cells);
    }
}

public sealed class CompiledPattern
{
    public required byte[] Header { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public required byte[] Cells { get; init; }
    public required byte[] Payload { get; init; }
    public required byte[] FileBytes { get; init; }
    public required TokenStats Stats { get; init; }
    public required MdSettings Settings { get; init; }
}

public sealed class MdFormatException(string message) : Exception(message);

/// <summary>
/// NTC .MD / .WAC codec and machine compiler (see docs/pattern-layout-notes.md),
/// reconstructed via REA/Ghidra from NTCDLLM.DLL, NtcMach.exe and Wt_dvc.dat.
/// </summary>
public static class MdCodec
{
    public const int HeaderSize = 0x400;
    public const int MaxWidth = 16384;
    public const int MaxHeight = 65535;

    // Proven via NtcMach.exe FUN_00420ee0 and Wt_dvc.dat CFG[52..83]
    public static readonly byte[] ColorTable = BuildTable([0, 8, 4, 12, 9, 7, 14, 3, 5, 2, 1, 6, 10, 11, 13, 15]);
    public static readonly byte[] RecolorTable = BuildTable([0, 10, 9, 7, 2, 8, 11, 5, 1, 4, 12, 13, 3, 14, 6, 15]);

    /// <summary>Default c_table[0..31] at header 0x140.</summary>
    public static byte[] DefaultCTable()
    {
        var t = new byte[32];
        Array.Fill(t, (byte)0xff);
        byte[] head = [8, 4, 12, 9, 7, 14, 3, 1];
        head.CopyTo(t, 0);
        return t;
    }

    static byte[] BuildTable(byte[] base16)
    {
        var t = new byte[256];
        for (int i = 0; i < 256; i++) t[i] = i < 16 ? base16[i] : (byte)i;
        return t;
    }

    static int Or(int value, int fallback) => value != 0 ? value : fallback;

    public static int CalcStorageWidth(int activeWidth)
    {
        if (activeWidth <= 0) throw new ArgumentOutOfRangeException(nameof(activeWidth), "Active width must be positive");
        return ((activeWidth + 255) >> 8) << 8;
    }

    // ---- little helpers -------------------------------------------------------------------

    static void WriteU16LE(byte[] b, int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }
    static void WriteU16BE(byte[] b, int o, int v) { b[o] = (byte)(v >> 8); b[o + 1] = (byte)v; }
    static void WriteU32LE(byte[] b, int o, uint v)
    {
        b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24);
    }
    static int ReadU16LE(byte[] b, int o) => b[o] | (b[o + 1] << 8);
    static int ReadU16BE(byte[] b, int o) => (b[o] << 8) | b[o + 1];
    static uint ReadU32LE(byte[] b, int o) => (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));

    static string AsciiSlice(byte[] b, int start, int end)
    {
        var sb = new StringBuilder();
        for (int i = start; i < end; i++)
        {
            if (b[i] == 0) break;
            sb.Append((char)b[i]);
        }
        return sb.ToString();
    }

    static void WriteAscii(byte[] b, int offset, string s, int maxLen, byte pad)
    {
        for (int i = 0; i < maxLen; i++) b[offset + i] = i < s.Length ? (byte)(s[i] & 0xff) : pad;
    }

    static int ParseLeadingInt(string s)
    {
        s = s.Trim();
        long n = 0;
        int i = 0;
        bool neg = i < s.Length && s[i] == '-';
        if (neg) i++;
        int start = i;
        while (i < s.Length && char.IsAsciiDigit(s[i]))
        {
            n = n * 10 + (s[i++] - '0');
            if (n > int.MaxValue) return neg ? int.MinValue : int.MaxValue;
        }
        return i == start ? 0 : (int)(neg ? -n : n);
    }

    // ---- header ---------------------------------------------------------------------------

    public static byte[] BuildPatternTable0x200(int mode, int storageHeight, int logicalWidth, int knitTran,
        int threeFourWay, bool slvEnabled, int slvValue, int widthFfe6)
    {
        var o = new byte[180];
        if (mode == 1 && (knitTran & 2) != 0)
        {
            int fGrp = (threeFourWay & 2) != 0 ? 4 : 3;
            int s10 = fGrp * 3;
            WriteU16LE(o, 0, s10);
            WriteU16LE(o, 2, 0);
            WriteU16LE(o, 4, s10 - 1);
            int iVar9 = storageHeight - 1;
            int bodyLen = iVar9 - s10 + 1;
            int repVal = bodyLen > 0 ? 30000 - (30000 % bodyLen) : 30000;
            for (int idx = 1; idx < 27; idx++)
            {
                WriteU16LE(o, idx * 6, repVal);
                WriteU16LE(o, idx * 6 + 2, s10);
                WriteU16LE(o, idx * 6 + 4, iVar9);
            }
            WriteU16LE(o, 27 * 6, 0xffe6);
            WriteU16LE(o, 27 * 6 + 2, widthFfe6);
            WriteU16LE(o, 27 * 6 + 4, 0);
            WriteU16LE(o, 28 * 6, 0xffff);
            WriteU16LE(o, 28 * 6 + 2, 0xffff);
            WriteU16LE(o, 28 * 6 + 4, 0xffff);
        }
        else
        {
            int idx = 0;
            WriteU16LE(o, 0, storageHeight);
            WriteU16LE(o, 2, 0);
            WriteU16LE(o, 4, storageHeight - 1);
            idx++;
            if (mode == 3 && slvEnabled)
            {
                WriteU16LE(o, idx * 6, 0xffcd);
                WriteU16LE(o, idx * 6 + 2, slvValue);
                WriteU16LE(o, idx * 6 + 4, 0);
                idx++;
            }
            WriteU16LE(o, idx * 6, 0xffe6);
            WriteU16LE(o, idx * 6 + 2, widthFfe6);
            WriteU16LE(o, idx * 6 + 4, 0);
            idx++;
            WriteU16LE(o, idx * 6, 0xffff);
            WriteU16LE(o, idx * 6 + 2, 0xffff);
            WriteU16LE(o, idx * 6 + 4, 0xffff);
        }
        return o;
    }

    public static MdSettings ParseHeaderSettings(byte[] header)
    {
        if (header.Length != HeaderSize) throw new MdFormatException($"Header must be {HeaderSize} bytes");

        var s = new MdSettings
        {
            Needles = ReadU16BE(header, 0x08),
            RawPrefix8 = header[..8],
            RawDate8 = header[0x16..0x1e],
            RawRoll80 = header[0x160..0x1b0],
            CTable = header[0x140..0x160],
            Gauge = ParseLeadingInt(AsciiSlice(header, 0x1e, 0x26).Split('G')[0]),
            HeaderCField = Or(ParseLeadingInt(AsciiSlice(header, 0x26, 0x32).Split('C')[0]), 1),
            StorageWidth = ReadU16LE(header, 0x34),
            StorageHeight = ReadU16LE(header, 0x36) + 1,
            Mode = Or(header[0x1b1], 1),
            LogicalWidth = ReadU16LE(header, 0x1b2),
            LogicalHeight = ReadU16LE(header, 0x1b4),
            LogicalHeight2 = ReadU16LE(header, 0x1ba),
            WacFormat = AsciiSlice(header, 0, 8) == "@HDR  3J",
        };
        string name = AsciiSlice(header, 0x0a, 0x15).TrimEnd();
        s.PatternName = name.Length > 0 ? name : "PATTERN.MD";
        s.DateCode = "20" + AsciiSlice(header, 0x17, 0x1c) + "0";

        int lastNonzeroF = -1;
        for (int f = 0; f < MdSettings.MaxFeeders; f++)
        {
            s.KnitMasks[f] = ReadU32LE(header, 0x40 + f * 8);
            s.TuckMasks[f] = ReadU32LE(header, 0x44 + f * 8);
            if (s.KnitMasks[f] != 0 || s.TuckMasks[f] != 0) lastNonzeroF = f;
        }
        s.FeederCount = s.Mode == 1 && lastNonzeroF >= 0 ? lastNonzeroF + 1 : s.HeaderCField;

        int rec0A = ReadU16LE(header, 0x200);
        int rec1A = ReadU16LE(header, 0x206);
        int rec1B = ReadU16LE(header, 0x208);
        s.KnitTran = 1;
        s.ThreeFourWay = s.FeederCount == 4 ? 2 : 1;
        s.WidthFfe6 = s.LogicalWidth;

        if (s.Mode == 1 && (rec0A == 9 || rec0A == 12) && rec0A != s.StorageHeight)
        {
            s.KnitTran = 2;
            s.ThreeFourWay = rec0A == 12 ? 2 : 1;
            s.WidthFfe6 = ReadU16LE(header, 0x200 + 27 * 6 + 2);
        }
        else if (rec1A == 0xffcd)
        {
            s.SlvEnabled = true;
            s.SlvValue = rec1B;
            s.WidthFfe6 = ReadU16LE(header, 0x20e);
        }
        else if (rec1A == 0xffe6)
        {
            s.WidthFfe6 = rec1B;
        }
        return s;
    }

    public static byte[] BuildHeader(MdSettings s)
    {
        var hdr = new byte[HeaderSize];
        int mode = Or(s.Mode, 1);
        int feederCount = Or(s.FeederCount, 3);

        WriteAscii(hdr, 0x00, s.WacFormat ? "@HDR  3J" : "@HDR  SC", 8, 0x20);
        bool keepHdrPrefix = s.RawPrefix8 is { Length: 8 } && s.RawPrefix8[0] == (byte)'@';
        if (keepHdrPrefix && !s.WacFormat)
        {
            // Some Mode 1 files (USER/0.MD) were saved with "@HDR  SC" instead of "m N\n"; keep what was there.
            s.RawPrefix8!.CopyTo(hdr, 0);
        }
        else if (mode == 1 && !s.WacFormat)
        {
            string prefix = $"m {feederCount - 1}\n";
            for (int i = 0; i < prefix.Length; i++) hdr[i] = (byte)prefix[i];
            hdr[prefix.Length] = 0;
        }

        WriteU16BE(hdr, 0x08, s.Needles & 0xffff);
        // Names read from a header are already valid and pass through unchanged; anything else is made ASCII.
        string name = string.IsNullOrEmpty(s.PatternName) ? "PATTERN.MD" : s.PatternName;
        if (name.Length > MdSettings.MaxNameLength || name.Any(c => c < 0x20 || c > 0x7e)) name = MdSettings.ToHeaderName(name);
        WriteAscii(hdr, 0x0a, name, 11, 0x20);
        hdr[0x15] = 0;

        if (s.RawDate8 is { Length: 8 })
        {
            s.RawDate8.CopyTo(hdr, 0x16);
        }
        else
        {
            string dc = (string.IsNullOrEmpty(s.DateCode) ? "20261022" : s.DateCode).PadRight(8, '0');
            hdr[0x16] = 0x31; // '1'
            WriteAscii(hdr, 0x17, dc.Substring(2, 5), 5, 0x30);
            hdr[0x1c] = 0xc0;
            hdr[0x1d] = 0x08;
        }

        WriteAscii(hdr, 0x1e, $"{s.Gauge}G", 8, 0x20);
        WriteAscii(hdr, 0x26, $"  {Or(s.HeaderCField, feederCount)}C", 12, 0x20);
        hdr[0x32] = 0x80;
        hdr[0x33] = 0;

        int storageWidth = Or(s.StorageWidth, CalcStorageWidth(Or(s.LogicalWidth, 100)));
        int storageHeight = Or(s.StorageHeight,
            mode == 1 ? Or(s.LogicalHeight, 60) * feederCount : Or(s.LogicalHeight, 60));
        WriteU16LE(hdr, 0x34, storageWidth);
        WriteU16LE(hdr, 0x36, storageHeight - 1);

        for (int f = 0; f < MdSettings.MaxFeeders; f++)
        {
            WriteU32LE(hdr, 0x40 + f * 8, f < s.KnitMasks.Length ? s.KnitMasks[f] : 0);
            WriteU32LE(hdr, 0x44 + f * 8, f < s.TuckMasks.Length ? s.TuckMasks[f] : 0);
        }

        WriteAscii(hdr, 0x100, "@SUBPTKF", 8, 0x20);
        Array.Copy(hdr, 0x08, hdr, 0x108, 0x0e);

        var cTable = s.CTable ?? DefaultCTable();
        for (int i = 0; i < 32; i++) hdr[0x140 + i] = i < cTable.Length ? cTable[i] : (byte)0xff;

        if (s.RawRoll80 is { Length: 80 }) s.RawRoll80.CopyTo(hdr, 0x160);

        int logicalWidth = Or(s.LogicalWidth, 100);
        int logicalHeightHeader = mode == 2 ? storageHeight : Or(s.LogicalHeight, storageHeight / feederCount);
        int logicalHeight2 = Or(s.LogicalHeight2, logicalHeightHeader);

        hdr[0x1b0] = 0;
        hdr[0x1b1] = (byte)mode;
        WriteU16LE(hdr, 0x1b2, logicalWidth);
        WriteU16LE(hdr, 0x1b4, logicalHeightHeader);
        WriteU16LE(hdr, 0x1b6, 0);
        WriteU16LE(hdr, 0x1b8, logicalWidth);
        WriteU16LE(hdr, 0x1ba, logicalHeight2);

        var tbl = BuildPatternTable0x200(mode, storageHeight, logicalWidth, Or(s.KnitTran, 1),
            Or(s.ThreeFourWay, feederCount == 4 ? 2 : 1), s.SlvEnabled, s.SlvValue, Or(s.WidthFfe6, logicalWidth));
        tbl.CopyTo(hdr, 0x200);
        return hdr;
    }

    // ---- payload --------------------------------------------------------------------------

    static int BlockSize(byte marker) => marker switch { 0x1c => 2, 0x1d => 3, 0x1f => 4, _ => 0 };

    public static (byte[] Cells, TokenStats Stats) DecodePayload(ReadOnlySpan<byte> payload, int expectedCells)
    {
        var o = new byte[expectedCells];
        var stats = new TokenStats();
        int outPos = 0, pos = 0;

        while (pos < payload.Length)
        {
            byte marker = payload[pos++];
            int count;
            ReadOnlySpan<byte> block;

            if (marker == 0x1e)
            {
                if (pos + 3 > payload.Length) throw new MdFormatException("Truncated 1E token");
                count = (payload[pos] << 8) | payload[pos + 1];
                block = payload.Slice(pos + 2, 1);
                pos += 3;
                stats.Long1E++;
            }
            else if (marker == 0x1b || BlockSize(marker) > 0)
            {
                int bsize = marker == 0x1b ? 1 : BlockSize(marker);
                if (pos + 1 + bsize > payload.Length) throw new MdFormatException("Truncated repeat token");
                count = payload[pos];
                block = payload.Slice(pos + 1, bsize);
                pos += 1 + bsize;
                switch (marker)
                {
                    case 0x1b: stats.Rle1B++; break;
                    case 0x1c: stats.Block1C++; break;
                    case 0x1d: stats.Block1D++; break;
                    default: stats.Block1F++; break;
                }
            }
            else
            {
                if (outPos + 1 > expectedCells) throw new MdFormatException("Payload overflow");
                o[outPos++] = marker;
                stats.Literal++;
                continue;
            }

            if (outPos + block.Length * count > expectedCells)
                throw new MdFormatException("Payload expands beyond header dimensions");
            for (int c = 0; c < count; c++)
            {
                block.CopyTo(o.AsSpan(outPos));
                outPos += block.Length;
            }
        }
        if (outPos != expectedCells) throw new MdFormatException($"Expected {expectedCells} cells, decoded {outPos}");
        return (o, stats);
    }

    public static Raster DecodeFile(byte[] bytes)
    {
        if (bytes.Length < HeaderSize) throw new MdFormatException("File is shorter than 1024-byte header");
        var header = bytes[..HeaderSize];
        string sub = AsciiSlice(header, 0x100, 0x108);
        string prefix = AsciiSlice(header, 0x00, 0x08);
        if (sub != "@SUBPTKF" && prefix != "@HDR  3J") throw new MdFormatException("Unsupported MD header variant");
        int width = ReadU16LE(header, 0x34);
        int height = ReadU16LE(header, 0x36) + 1;
        if (width <= 0 || width > MaxWidth || height <= 0 || height > MaxHeight)
            throw new MdFormatException($"Header size {width}×{height} is outside the supported 1..{MaxWidth} × 1..{MaxHeight} range");
        // The longest token (1E hi lo v, 4 bytes) yields 65,535 cells, so a payload this size can't fill more than
        // this; a damaged header asking for more would otherwise allocate gigabytes (or overflow) before failing.
        long cellCount = (long)width * height;
        long payloadLength = bytes.Length - HeaderSize;
        if (cellCount > (payloadLength / 4 + 1) * 65535)
            throw new MdFormatException($"Header size {width}×{height} doesn't match the {payloadLength:N0}-byte payload");
        var (cells, stats) = DecodePayload(bytes.AsSpan(HeaderSize), (int)cellCount);
        return new Raster
        {
            Header = header, Width = width, Height = height, Cells = cells, Stats = stats,
            Settings = sub == "@SUBPTKF" ? ParseHeaderSettings(header) : null,
        };
    }

    public static (byte[] Payload, TokenStats Stats) EncodePayload(byte[] cells, int rowWidth)
    {
        if (rowWidth <= 0 || cells.Length == 0 || cells.Length % rowWidth != 0)
            throw new ArgumentException("Cells must contain complete non-empty rows");
        var o = new List<byte>(cells.Length / 4);
        var stats = new TokenStats();

        for (int start = 0; start < cells.Length; start += rowWidth)
        {
            int pos = 0;
            while (pos < rowWidth)
            {
                byte value = cells[start + pos];
                int end = pos + 1;
                while (end < rowWidth && cells[start + end] == value && end - pos < 65535) end++;
                int runLen = end - pos;

                if (runLen >= 256)
                {
                    o.Add(0x1e); o.Add((byte)(runLen >> 8)); o.Add((byte)runLen); o.Add(value);
                    pos += runLen;
                    stats.Long1E++;
                    continue;
                }
                if (runLen >= 4)
                {
                    o.Add(0x1b); o.Add((byte)runLen); o.Add(value);
                    pos += runLen;
                    stats.Rle1B++;
                    continue;
                }

                bool matchedBlock = false;
                foreach (int bsize in (int[])[4, 3, 2])
                {
                    int scan = pos + bsize;
                    while (scan + bsize <= rowWidth)
                    {
                        bool same = true;
                        for (int k = 0; k < bsize; k++)
                        {
                            if (cells[start + scan + k] != cells[start + pos + k]) { same = false; break; }
                        }
                        if (!same) break;
                        scan += bsize;
                    }
                    int totalBytes = scan - pos;
                    if (totalBytes <= 4) continue;

                    int rep = totalBytes / bsize;
                    byte marker = (byte)((3 >> (4 - bsize)) | 0x1c);
                    while (rep > 0)
                    {
                        int chunk = Math.Min(rep, 255);
                        o.Add(marker); o.Add((byte)chunk);
                        for (int k = 0; k < bsize; k++) o.Add(cells[start + pos + k]);
                        rep -= chunk;
                        if (marker == 0x1c) stats.Block1C++;
                        else if (marker == 0x1d) stats.Block1D++;
                        else stats.Block1F++;
                    }
                    pos = scan;
                    matchedBlock = true;
                    break;
                }
                if (matchedBlock) continue;

                if (value >= 0x1b && value <= 0x1f)
                {
                    o.Add(0x1b); o.Add(1); o.Add(value);
                    stats.Rle1B++;
                }
                else
                {
                    o.Add(value);
                    stats.Literal++;
                }
                pos++;
            }
        }
        return (o.ToArray(), stats);
    }

    /// <summary>Re-encodes a decoded raster with its original header.</summary>
    public static byte[] EncodeFile(Raster raster)
    {
        var (payload, _) = EncodePayload(raster.Cells, raster.Width);
        var file = new byte[HeaderSize + payload.Length];
        raster.Header.CopyTo(file, 0);
        payload.CopyTo(file, HeaderSize);
        return file;
    }

    // ---- logical design <-> storage ------------------------------------------------------

    /// <summary>put_wac algorithm from NTCDLLM.DLL: storage raster back to the drawable design.</summary>
    public static Design LoadLogicalDesign(Raster raster)
    {
        var s = raster.Settings ?? ParseHeaderSettings(raster.Header);
        int lw = Or(s.LogicalWidth, raster.Width);
        int fCnt = Math.Max(1, s.FeederCount);
        int mode = Or(s.Mode, 1);

        if (mode == 1)
        {
            int lh = Or(s.LogicalHeight, raster.Height / fCnt);
            if (lw <= 0 || lw > MaxWidth || lh <= 0 || lh > MaxHeight || lw > raster.Width || (long)lh * fCnt > raster.Height)
                throw new MdFormatException($"Logical size {lw}×{lh} ({fCnt} feeders) does not fit inside {raster.Width}×{raster.Height} storage");
            var d = Design.Blank(lw, lh);
            long maxSy = Math.Min(raster.Height, (long)lh * fCnt);
            for (int sy = 0; sy < maxSy; sy++)
            {
                int ly = sy / fCnt;
                int row = sy * raster.Width;
                for (int sx = 0; sx < Math.Min(lw, raster.Width); sx++)
                {
                    byte code = raster.Cells[row + sx];
                    if (code < 8 || code > 14) d.Cells[ly * lw + (lw - 1 - sx)] = code;
                }
            }
            return d;
        }
        else
        {
            if (lw <= 0 || lw > MaxWidth || lw > raster.Width)
                throw new MdFormatException($"Logical width {lw} does not fit inside {raster.Width} storage");
            // Mode 2/3 storage rows are already one row per feeder pass (H-13A.MD alternates knit and tuck
            // rows), so every row is kept; dropping rows would lose the tuck passes.
            var d = Design.Blank(lw, raster.Height);
            for (int y = 0; y < raster.Height; y++)
            {
                int row = y * raster.Width;
                for (int sx = 0; sx < Math.Min(lw, raster.Width); sx++)
                    d.Cells[y * lw + (lw - 1 - sx)] = raster.Cells[row + sx];
            }
            return d;
        }
    }

    static int[] CTableCodes(MdSettings s)
    {
        var cTable = s.CTable ?? DefaultCTable();
        var codes = new int[32];
        for (int i = 0; i < 32; i++) codes[i] = i < cTable.Length && cTable[i] != 0xff ? RecolorTable[cTable[i]] : -1;
        return codes;
    }

    /// <summary>
    /// Mode 1: the machine code each drawn code (0..255) becomes on feeder <paramref name="feeder"/>'s pass —
    /// the same rule as <see cref="Compile"/> (kept if the feeder knits its c_table bit, TUCK if it tucks it,
    /// otherwise MISS). Lets checks look at what a feeder really does without compiling the whole file.
    /// </summary>
    public static byte[] Mode1FeederMap(MdSettings settings, int feeder)
    {
        var cCodes = CTableCodes(settings);
        uint km = feeder < settings.KnitMasks.Length ? settings.KnitMasks[feeder] : 0;
        uint tm = feeder < settings.TuckMasks.Length ? settings.TuckMasks[feeder] : 0;
        var map = new byte[256];
        for (int v = 0; v < 256; v++)
        {
            byte code = (byte)v;
            int bitIdx = Array.IndexOf(cCodes, code);
            uint bit = bitIdx >= 0 ? 1u << bitIdx : 0;
            if ((km & bit) == 0)
            {
                if ((tm & bit) == 0) code = Palette.Miss;
                else if (code < 8 || code > 14) code = Palette.Tuck;
            }
            map[v] = code;
        }
        return map;
    }

    /// <summary>
    /// Compiles a drawn design into a full .MD file.
    /// Mode 1 expands each row once per feeder using the KNIT/TUCK masks; in Modes 2 and 3 each drawn row is
    /// already one machine row (H-13A.MD stores alternating knit and tuck rows).
    /// </summary>
    public static CompiledPattern Compile(Design design, MdSettings settings)
    {
        if (design.Width <= 0 || design.Height <= 0 || design.Width > MaxWidth || design.Height > MaxHeight)
            throw new MdFormatException($"Pattern size {design.Width}×{design.Height} exceeds the supported 1..{MaxWidth} × 1..{MaxHeight} limit");
        int mode = Or(settings.Mode, 1);
        int feederCount = Math.Max(1, settings.FeederCount);
        int rowsPerDesignRow = mode == 1 ? feederCount : 1;
        int storageWidth = CalcStorageWidth(design.Width);
        long storageHeightLong = (long)design.Height * rowsPerDesignRow;
        if (storageHeightLong <= 0 || storageHeightLong > MaxHeight)
            throw new MdFormatException($"Storage height {storageHeightLong} exceeds the {MaxHeight}-row header limit");
        int storageHeight = (int)storageHeightLong;

        var cells = new byte[storageWidth * storageHeight];
        Array.Fill(cells, Palette.Miss);
        byte[][]? feederMaps = null;
        byte[]? emptyFeederMap = null;
        if (mode == 1)
        {
            int maskCount = Math.Min(feederCount, Math.Max(settings.KnitMasks.Length, settings.TuckMasks.Length));
            feederMaps = new byte[maskCount][];
            for (int f = 0; f < maskCount; f++) feederMaps[f] = Mode1FeederMap(settings, f);
            if (feederCount > maskCount)
            {
                emptyFeederMap = new byte[256];
                Array.Fill(emptyFeederMap, Palette.Miss);
            }
        }

        int outRow = 0;
        for (int ly = 0; ly < design.Height; ly++)
        {
            int src = ly * design.Width;
            for (int f = 0; f < rowsPerDesignRow; f++, outRow++)
            {
                int dst = outRow * storageWidth;
                if (mode == 1)
                {
                    byte[] map = f < feederMaps!.Length ? feederMaps[f] : emptyFeederMap!;
                    for (int lx = 0; lx < design.Width; lx++)
                        cells[dst + design.Width - 1 - lx] = map[design.Cells[src + lx]];
                }
                else
                {
                    for (int lx = 0; lx < design.Width; lx++)
                        cells[dst + design.Width - 1 - lx] = design.Cells[src + lx];
                }
            }
        }

        var full = settings.Clone();
        // The FFE6 record in the 0x200 table holds the pattern width (equal to the logical width in every
        // logical-design sample). Keep an opened file's value only while the width is unchanged.
        if (settings.LogicalWidth != design.Width) full.WidthFfe6 = 0;
        full.Mode = mode;
        full.FeederCount = feederCount;
        full.LogicalWidth = design.Width;
        full.LogicalHeight = mode == 2 ? storageHeight : design.Height;
        full.LogicalHeight2 = full.LogicalHeight;
        full.StorageWidth = storageWidth;
        full.StorageHeight = storageHeight;
        full.HeaderCField = Or(settings.HeaderCField, feederCount);

        var header = BuildHeader(full);
        var (payload, stats) = EncodePayload(cells, storageWidth);
        var fileBytes = new byte[HeaderSize + payload.Length];
        header.CopyTo(fileBytes, 0);
        payload.CopyTo(fileBytes, HeaderSize);

        // Self-check: the payload must decode back to exactly the storage cells.
        var (check, _) = DecodePayload(payload, cells.Length);
        if (!check.AsSpan().SequenceEqual(cells)) throw new InvalidOperationException("Self-check failed: payload does not round-trip");

        return new CompiledPattern
        {
            Header = header, Width = storageWidth, Height = storageHeight, Cells = cells,
            Payload = payload, FileBytes = fileBytes, Stats = stats, Settings = full,
        };
    }
}
