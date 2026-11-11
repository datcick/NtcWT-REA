using System.Text.Json;

namespace NtcWT.Core;

/// <summary>
/// Lossless copy of an editor document (every drawn cell, all settings, the raw-rows flag) for autosave.
/// A compiled .MD is not lossless: in Mode 1 it drops colours that no feeder knits, so it can't be used as a backup.
/// </summary>
public sealed class PatternSnapshot
{
    public int Width { get; set; }
    public int Height { get; set; }
    public byte[] Cells { get; set; } = [];
    public bool RawRows { get; set; }
    public MdSettings Settings { get; set; } = new();

    /// <summary>Path of the file the work came from, shown to the user when recovering (never written back automatically).</summary>
    public string? OriginalFilePath { get; set; }
    public DateTime SavedAt { get; set; }

    public static PatternSnapshot From(PatternDocument doc, string? originalFilePath) => new()
    {
        Width = doc.Design.Width,
        Height = doc.Design.Height,
        Cells = (byte[])doc.Design.Cells.Clone(),
        RawRows = doc.RawRows,
        Settings = doc.Settings.Clone(),
        OriginalFilePath = originalFilePath,
        SavedAt = DateTime.Now,
    };

    public PatternDocument ToDocument()
    {
        long expected = (long)Width * Height;
        if (Width <= 0 || Height <= 0 || Width > MdCodec.MaxWidth || Height > MdCodec.MaxHeight || Cells.Length != expected)
            throw new MdFormatException($"Autosave data is damaged ({Width}×{Height}, {Cells.Length} cells)");
        return new PatternDocument { Design = new Design(Width, Height, (byte[])Cells.Clone()), Settings = Settings.Clone(), RawRows = RawRows };
    }

    public string ToJson() => JsonSerializer.Serialize(this);

    public static PatternSnapshot FromJson(string json) =>
        JsonSerializer.Deserialize<PatternSnapshot>(json) ?? throw new MdFormatException("Autosave data is empty");
}
