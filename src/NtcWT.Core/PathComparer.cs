namespace NtcWT.Core;

/// <summary>File-path comparison matching the host filesystem (case-insensitive on Windows, exact on Linux/macOS).</summary>
public static class PathComparer
{
    public static StringComparer Instance { get; } =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static StringComparison Comparison { get; } =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static bool Equals(string? a, string? b) => string.Equals(a, b, Comparison);

    /// <summary>Normalized dictionary key for a file path on the current OS.</summary>
    public static string Key(string path) =>
        OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
}
