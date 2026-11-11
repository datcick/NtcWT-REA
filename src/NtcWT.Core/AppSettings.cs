using System.Text.Json;

namespace NtcWT.Core;

public sealed class AppSettings
{
    public List<string> RecentFiles { get; set; } = [];
    public string? LastOpenFolder { get; set; }
    public string? LastImageFolder { get; set; }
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

    static readonly string DefaultDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NtcWT");
    static readonly string DefaultFile = Path.Combine(DefaultDir, "settings.json");

    static AppSettings? instance;
    public static AppSettings Current => instance ??= Load();

    public static AppSettings Load() => Load(DefaultFile);

    public static AppSettings Load(string file)
    {
        try
        {
            if (File.Exists(file))
            {
                string json = File.ReadAllText(file);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null) return loaded;
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save() => Save(DefaultFile);

    public void Save(string file)
    {
        try
        {
            string? dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            SafeFile.WriteDurably(file, json);
        }
        catch { }
    }

    public void AddRecentFile(string path, string? settingsFile = null)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string full = Path.GetFullPath(path);
        RecentFiles.RemoveAll(p => PathComparer.Equals(p, full));
        RecentFiles.Insert(0, full);
        if (RecentFiles.Count > 10) RecentFiles.RemoveRange(10, RecentFiles.Count - 10);
        Save(settingsFile ?? DefaultFile);
    }

    public void ClearRecentFiles(string? settingsFile = null)
    {
        RecentFiles.Clear();
        Save(settingsFile ?? DefaultFile);
    }
}
