using System.IO;
using System.Text.Json;

namespace NtcWT.App;

public sealed class AppSettings
{
    public List<string> RecentFiles { get; set; } = [];
    public string? LastOpenFolder { get; set; }
    public string? LastImageFolder { get; set; }
    public bool AutoSaveEnabled { get; set; } = true;
    public int AutoSaveIntervalSeconds { get; set; } = 60;
    public bool ShowRulers { get; set; } = true;

    // Window and panel layout, restored on the next start
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public bool WindowMaximized { get; set; }
    public bool ShowPanels { get; set; } = true;
    /// <summary>Right-hand panel name → expanded.</summary>
    public Dictionary<string, bool> Panels { get; set; } = [];

    static readonly string SettingsDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NtcWT");
    static readonly string SettingsFile = Path.Combine(SettingsDir, "settings.json");

    static AppSettings? instance;
    public static AppSettings Current => instance ??= Load();

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                string json = File.ReadAllText(SettingsFile);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null) return loaded;
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            // Temp file + move, like the autosave: a crash mid-write must not leave a cut-off settings file.
            string tmp = SettingsFile + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, SettingsFile, overwrite: true);
        }
        catch { }
    }

    public void AddRecentFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string full = Path.GetFullPath(path);
        RecentFiles.RemoveAll(p => string.Equals(p, full, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, full);
        if (RecentFiles.Count > 10) RecentFiles.RemoveRange(10, RecentFiles.Count - 10);
        Save();
    }

    public void ClearRecentFiles()
    {
        RecentFiles.Clear();
        Save();
    }
}
