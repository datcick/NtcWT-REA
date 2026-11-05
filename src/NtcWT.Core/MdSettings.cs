namespace NtcWT.Core;

/// <summary>
/// Machine settings stored in the 1,024-byte NTC header.
/// Zero means "not set" for numeric fields, matching the JS codec's `||` defaults.
/// </summary>
public sealed class MdSettings
{
    public const int MaxFeeders = 24;

    public string PatternName { get; set; } = "PATTERN.MD";
    public string DateCode { get; set; } = "20261022";
    /// <summary>Original header bytes 0x00..0x07 ("m N\n" or "@HDR  SC").</summary>
    public byte[]? RawPrefix8 { get; set; }
    /// <summary>Original header bytes 0x16..0x1D, kept so re-saved files stay byte-identical.</summary>
    public byte[]? RawDate8 { get; set; }
    /// <summary>Original header bytes 0x160..0x1AF.</summary>
    public byte[]? RawRoll80 { get; set; }

    public int Mode { get; set; } = 1;
    public int Gauge { get; set; } = 20;
    public int Needles { get; set; }
    public int FeederCount { get; set; } = 3;
    public int HeaderCField { get; set; }

    public int LogicalWidth { get; set; }
    public int LogicalHeight { get; set; }
    public int LogicalHeight2 { get; set; }
    public int StorageWidth { get; set; }
    public int StorageHeight { get; set; }

    public uint[] KnitMasks { get; set; } = new uint[MaxFeeders];
    public uint[] TuckMasks { get; set; } = new uint[MaxFeeders];
    public byte[]? CTable { get; set; }

    public int KnitTran { get; set; } = 1;
    public int ThreeFourWay { get; set; }
    public bool SlvEnabled { get; set; }
    public int SlvValue { get; set; }
    public int WidthFfe6 { get; set; }

    /// <summary>Write the "@HDR  3J" WAC prefix instead of "@HDR  SC".</summary>
    public bool WacFormat { get; set; }

    public const int MaxNameLength = 11;

    /// <summary>
    /// Turns a file or user name into something the 11-byte ASCII header field can hold: upper case, printable
    /// ASCII only (Thai and other characters are dropped), shortened while keeping the extension.
    /// </summary>
    public static string ToHeaderName(string name)
    {
        var ascii = new string(name.ToUpperInvariant().Where(c => c >= 0x20 && c <= 0x7e).ToArray()).Trim();
        int dot = ascii.LastIndexOf('.');
        // dot >= 0, not > 0: a Thai-only stem leaves just ".MD", which still has an extension to keep.
        string stem = dot >= 0 ? ascii[..dot].Trim() : ascii, ext = dot >= 0 ? ascii[dot..] : "";
        if (stem.Length == 0) stem = "PATTERN";
        if (ext.Length > 4) ext = ext[..4];
        if (stem.Length + ext.Length > MaxNameLength) stem = stem[..(MaxNameLength - ext.Length)];
        return stem + ext;
    }

    /// <summary>Header date for today in the "1yyMMd" form NtcMach writes (H-13A saved 2003-12-01 stores "03120").</summary>
    public void StampToday()
    {
        RawDate8 = null;
        DateCode = DateTime.Today.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether saving should write today's date: always for an edited pattern, and for a pattern that has no date
    /// of its own yet (new, sample, imported or recovered — <see cref="RawDate8"/> is null). Only an unchanged
    /// opened file keeps its original header date, so re-saving it gives the identical file.
    /// </summary>
    public bool NeedsDateStamp(bool dirty) => dirty || RawDate8 == null;

    public MdSettings Clone()
    {
        var c = (MdSettings)MemberwiseClone();
        c.KnitMasks = (uint[])KnitMasks.Clone();
        c.TuckMasks = (uint[])TuckMasks.Clone();
        c.CTable = (byte[]?)CTable?.Clone();
        c.RawPrefix8 = (byte[]?)RawPrefix8?.Clone();
        c.RawDate8 = (byte[]?)RawDate8?.Clone();
        c.RawRoll80 = (byte[]?)RawRoll80?.Clone();
        return c;
    }

    /// <summary>Settings for a fresh design: storage geometry and preserved raw bytes are cleared.</summary>
    public MdSettings CloneForNewDesign()
    {
        var c = Clone();
        c.RawPrefix8 = null;
        c.RawDate8 = null;
        c.RawRoll80 = null;
        c.LogicalWidth = c.LogicalHeight = c.LogicalHeight2 = 0;
        c.StorageWidth = c.StorageHeight = 0;
        c.HeaderCField = 0;
        c.WidthFfe6 = 0;
        // Some files carry an all-zero c_table (no yarn bits); a new design needs the standard one.
        if (c.CTable != null && c.CTable.All(b => b == 0 || b == 0xff)) c.CTable = null;
        return c;
    }
}

public sealed class MachinePreset
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public int Mode { get; init; }
    public int Gauge { get; init; }
    public int Needles { get; init; }
    public int FeederCount { get; init; }
    public int ThreeFourWay { get; init; } = 1;
    public uint[] KnitMasks { get; init; } = [];
    public uint[] TuckMasks { get; init; } = [];
    public bool SlvEnabled { get; init; }
    public int SlvValue { get; init; }

    public void ApplyTo(MdSettings s)
    {
        s.Mode = Mode;
        s.Gauge = Gauge;
        s.Needles = Needles;
        s.FeederCount = FeederCount;
        s.HeaderCField = 0;
        s.KnitTran = 1;
        s.ThreeFourWay = ThreeFourWay;
        s.SlvEnabled = SlvEnabled;
        s.SlvValue = SlvValue;
        s.KnitMasks = new uint[MdSettings.MaxFeeders];
        s.TuckMasks = new uint[MdSettings.MaxFeeders];
        KnitMasks.CopyTo(s.KnitMasks, 0);
        TuckMasks.CopyTo(s.TuckMasks, 0);
    }

    public static readonly MachinePreset[] All =
    [
        new() { Id = "WAC_3C_JACQ", Label = "WAC-3800 / PaiLung 3C Jacquard (Mode 1, 3 Feeders)",
                Mode = 1, Gauge = 24, Needles = 1872, FeederCount = 3, KnitMasks = [0x01, 0x02, 0x04], TuckMasks = [0, 0, 0] },
        new() { Id = "WAC_4C_JACQ", Label = "WAC-3800 / PaiLung 4C Jacquard (Mode 1, 4 Feeders)",
                Mode = 1, Gauge = 24, Needles = 1872, FeederCount = 4, ThreeFourWay = 2,
                KnitMasks = [0x01, 0x02, 0x04, 0x08], TuckMasks = [0, 0, 0, 0] },
        new() { Id = "STRIPER_2C", Label = "PaiLung Striper / Direct 2C (Mode 2, 2 Feeders)",
                Mode = 2, Gauge = 20, Needles = 1656, FeederCount = 2 },
        new() { Id = "MODE3_SLV", Label = "Mode 3 SLV Pattern (Mode 3, SLV = 70)",
                Mode = 3, Gauge = 20, Needles = 1920, FeederCount = 1, SlvEnabled = true, SlvValue = 70 },
    ];
}
