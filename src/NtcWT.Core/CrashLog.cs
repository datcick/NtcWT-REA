using System.Globalization;
using System.Reflection;

namespace NtcWT.Core;

/// <summary>Appends unexpected errors to %LOCALAPPDATA%/NtcWT/logs/crash-yyyyMMdd.log, so a problem at the factory can be reported with its details.</summary>
public static class CrashLog
{
    public static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NtcWT", "logs");

    /// <summary>Returns the log file written, or null if it couldn't be written (logging must never raise a second error).</summary>
    public static string? Write(Exception e, string where, string? logDir = null)
    {
        try
        {
            string dir = logDir ?? Dir;
            Directory.CreateDirectory(dir);
            // Invariant culture: on a Thai PC "yyyy" would give the Buddhist year.
            var now = DateTime.Now;
            string file = Path.Combine(dir, $"crash-{now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");
            var ver = Assembly.GetEntryAssembly()?.GetName().Version ?? typeof(CrashLog).Assembly.GetName().Version;
            File.AppendAllText(file,
                $"[{now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}] {where} — NtcWT {ver}\n{e}\n\n");
            return file;
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
