using System.IO;
using NtcWT.Core;

namespace NtcWT.App;

/// <summary>
/// Periodic crash backup in %LOCALAPPDATA%\NtcWT\autosave.json. The backup is a lossless <see cref="PatternSnapshot"/>
/// (not a compiled .MD, which drops Mode 1 colours no feeder knits) and recovered work opens as an unsaved,
/// untitled pattern so Ctrl+S never silently overwrites the file it came from.
/// </summary>
public static class AutoSaveManager
{
    static readonly string BackupDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NtcWT");
    static readonly string BackupFile = Path.Combine(BackupDir, "autosave.json");
    // Written by the first autosave version (compiled .MD + metadata); removed so it can't be offered again.
    static readonly string[] LegacyFiles = [Path.Combine(BackupDir, "autosave.md"), Path.Combine(BackupDir, "autosave_meta.json")];

    /// <summary>Returns the backup if one exists and can be read; a damaged backup is treated as none.</summary>
    public static PatternSnapshot? LoadBackup()
    {
        try
        {
            if (!File.Exists(BackupFile)) return null;
            var snapshot = PatternSnapshot.FromJson(File.ReadAllText(BackupFile));
            snapshot.ToDocument(); // validates size and cell count
            return snapshot;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or MdFormatException)
        {
            return null;
        }
    }

    public static void SaveBackup(PatternDocument doc, string? originalFilePath)
    {
        try
        {
            Directory.CreateDirectory(BackupDir);
            // Temp file + move: a crash in the middle of writing must not destroy the previous good backup.
            string tmp = BackupFile + ".tmp";
            File.WriteAllText(tmp, PatternSnapshot.From(doc, originalFilePath).ToJson());
            File.Move(tmp, BackupFile, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void ClearBackup()
    {
        foreach (var f in LegacyFiles.Append(BackupFile))
        {
            try { if (File.Exists(f)) File.Delete(f); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
