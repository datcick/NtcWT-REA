using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NtcWT.Core;

/// <summary>One open tab as kept in the session.</summary>
public sealed class SessionTab
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string? FilePath { get; set; }
    public bool Dirty { get; set; }
    public bool HeaderNameExplicit { get; set; }
    public int CamX { get; set; }
    public int CamY { get; set; }
    /// <summary>Screen pixels per stitch (below 1 = zoomed out; 0 = fit the window).</summary>
    public double Zoom { get; set; }

    /// <summary>True when the tab's stitches are in their own file (unsaved work); else it reopens <see cref="FilePath"/>.</summary>
    public bool HasContent { get; set; }

    /// <summary>
    /// Saving: the document to keep when it has unsaved work or no file (null = reopen from <see cref="FilePath"/>).
    /// Restoring: the kept document, if there was one.
    /// </summary>
    [JsonIgnore] public PatternSnapshot? Content { get; set; }

    /// <summary>Saving: changes counter of the tab — when it equals the last saved one the content file isn't rewritten.</summary>
    [JsonIgnore] public long Version { get; set; }
}

/// <summary>A session left by a copy of the program that is no longer running (closed, crashed or power cut).</summary>
public sealed record SavedSession(string Folder, DateTime SavedAt, int Active, IReadOnlyList<SessionTab> Tabs);

/// <summary>
/// Keeps every open tab — unsaved work included — on disk, so closing the program, a crash or a power cut never loses
/// work and the next start opens what was open. One folder per running copy (session-{process id}), like the autosave,
/// so two windows never overwrite each other; a folder whose program is no longer running is restored on the next
/// start. Files are written to a temporary file, forced to disk, then moved over the old one: a power cut while
/// writing leaves the previous good copy.
/// </summary>
public sealed class SessionStore
{
    const string Prefix = "session-";
    const string Manifest = "session.json";

    public static SessionStore Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NtcWT", "sessions"),
        Environment.ProcessId, AutoSaveStore.IsProgramRunning);

    readonly string root;
    readonly Func<int, bool> isRunning;
    readonly Dictionary<string, long> writtenVersions = [];

    public SessionStore(string rootFolder, int processId, Func<int, bool> isRunning)
    {
        root = rootFolder;
        this.isRunning = isRunning;
        OwnFolder = Path.Combine(rootFolder, $"{Prefix}{processId}");
    }

    public string OwnFolder { get; }

    sealed record ManifestData(int Version, DateTime SavedAt, int Active, List<SessionTab> Tabs);

    /// <summary>
    /// Writes the session: the content of tabs that changed since the last write, then the list of tabs.
    /// Returns false if the disk refused (the previous copy on disk is then still whole).
    /// </summary>
    public bool Save(IReadOnlyList<SessionTab> tabs, int active)
    {
        try
        {
            Directory.CreateDirectory(OwnFolder);
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Manifest };
            foreach (var tab in tabs)
            {
                tab.HasContent = tab.Content != null;
                if (tab.Content == null) continue;
                string file = ContentFile(tab.Id);
                keep.Add(Path.GetFileName(file));
                if (writtenVersions.TryGetValue(tab.Id, out long v) && v == tab.Version && File.Exists(file)) continue;
                WriteDurably(file, tab.Content.ToJson());
                writtenVersions[tab.Id] = tab.Version;
            }
            WriteDurably(Path.Combine(OwnFolder, Manifest),
                JsonSerializer.Serialize(new ManifestData(1, DateTime.Now, active, [.. tabs])));
            // Content of closed tabs or tabs that are saved to their file now
            foreach (var f in Directory.EnumerateFiles(OwnFolder))
                if (!keep.Contains(Path.GetFileName(f))) TryDelete(f);
            foreach (var id in writtenVersions.Keys.Where(id => !tabs.Any(t => t.Id == id && t.Content != null)).ToList())
                writtenVersions.Remove(id);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    string ContentFile(string id) => Path.Combine(OwnFolder, $"tab-{id}.json");

    static void WriteDurably(string path, string text)
    {
        string tmp = path + ".tmp";
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            fs.Write(bytes);
            fs.Flush(flushToDisk: true);
        }
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>
    /// Sessions of copies that are no longer running, newest first, with each tab's kept content loaded.
    /// Unreadable tab contents are dropped (the tab is skipped); an unreadable session folder is left alone.
    /// </summary>
    public IReadOnlyList<SavedSession> FindOrphans()
    {
        var found = new List<SavedSession>();
        if (!Directory.Exists(root)) return found;
        foreach (var dir in Directory.EnumerateDirectories(root, Prefix + "*"))
        {
            if (string.Equals(dir, OwnFolder, StringComparison.OrdinalIgnoreCase)) continue;
            if (int.TryParse(Path.GetFileName(dir)[Prefix.Length..], out int pid) && isRunning(pid)) continue;
            try
            {
                var m = JsonSerializer.Deserialize<ManifestData>(File.ReadAllText(Path.Combine(dir, Manifest)));
                if (m == null) continue;
                var tabs = new List<SessionTab>();
                foreach (var t in m.Tabs ?? [])
                {
                    if (t.HasContent)
                    {
                        try
                        {
                            var snap = PatternSnapshot.FromJson(File.ReadAllText(Path.Combine(dir, $"tab-{t.Id}.json")));
                            snap.ToDocument(); // validates
                            t.Content = snap;
                        }
                        catch (Exception e) when (e is IOException or JsonException or MdFormatException) { continue; }
                    }
                    else if (t.FilePath == null) continue; // nothing to reopen
                    tabs.Add(t);
                }
                found.Add(new SavedSession(dir, m.SavedAt, Math.Clamp(m.Active, 0, Math.Max(0, tabs.Count - 1)), tabs));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return found.OrderByDescending(s => s.SavedAt).ToList();
    }

    /// <summary>Removes a restored session (call after this copy has saved its own session with the same work).</summary>
    public void Discard(SavedSession session)
    {
        try { if (Directory.Exists(session.Folder)) Directory.Delete(session.Folder, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static void TryDelete(string f)
    {
        try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
