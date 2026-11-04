using System.IO;
using System.Text.Json;
using NtcWT.Core;

namespace NtcWT.App;

public sealed class AutoSaveMeta
{
    public string? OriginalFilePath { get; set; }
    public DateTime SavedAt { get; set; }
    public string PatternName { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
}

public static class AutoSaveManager
{
    static readonly string BackupDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NtcWT");
    static readonly string BackupFile = Path.Combine(BackupDir, "autosave.md");
    static readonly string MetaFile = Path.Combine(BackupDir, "autosave_meta.json");

    public static bool HasRecoveryFile(out AutoSaveMeta? meta)
    {
        meta = null;
        try
        {
            if (File.Exists(BackupFile) && File.Exists(MetaFile))
            {
                string json = File.ReadAllText(MetaFile);
                meta = JsonSerializer.Deserialize<AutoSaveMeta>(json);
                return meta != null;
            }
        }
        catch { }
        return false;
    }

    public static void SaveBackup(PatternDocument doc, string? originalFilePath)
    {
        try
        {
            Directory.CreateDirectory(BackupDir);
            var result = PatternFile.Compile(doc);
            File.WriteAllBytes(BackupFile, result.FileBytes);

            var meta = new AutoSaveMeta
            {
                OriginalFilePath = originalFilePath,
                SavedAt = DateTime.Now,
                PatternName = doc.Settings.PatternName,
                Width = doc.Design.Width,
                Height = doc.Design.Height,
            };
            string json = JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(MetaFile, json);
        }
        catch { }
    }

    public static (PatternDocument Doc, AutoSaveMeta Meta)? RestoreBackup()
    {
        try
        {
            if (HasRecoveryFile(out var meta) && meta != null && File.Exists(BackupFile))
            {
                byte[] bytes = File.ReadAllBytes(BackupFile);
                var doc = PatternFile.Open(bytes);
                return (doc, meta);
            }
        }
        catch { }
        return null;
    }

    public static void ClearBackup()
    {
        try
        {
            if (File.Exists(BackupFile)) File.Delete(BackupFile);
            if (File.Exists(MetaFile)) File.Delete(MetaFile);
        }
        catch { }
    }
}
