using System.Globalization;
using System.IO;

namespace NtcWT.App;

/// <summary>Appends unexpected errors to %LOCALAPPDATA%\NtcWT\logs\crash-yyyyMMdd.log, so a problem at the factory can be reported with its details.</summary>
public static class CrashLog
{
    public static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NtcWT", "logs");

    /// <summary>Returns the log file written, or null if it couldn't be written (logging must never raise a second error).</summary>
    public static string? Write(Exception e, string where)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            // Invariant culture: on a Thai PC "yyyy" would give the Buddhist year.
            var now = DateTime.Now;
            string file = Path.Combine(Dir, $"crash-{now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");
            File.AppendAllText(file,
                $"[{now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}] {where} — NtcWT {typeof(CrashLog).Assembly.GetName().Version}\n{e}\n\n");
            return file;
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
