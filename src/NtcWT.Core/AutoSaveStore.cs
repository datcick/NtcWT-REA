using System.Diagnostics;

namespace NtcWT.Core;

/// <summary>
/// Crash backups of unsaved work, one file per running copy of the program (autosave-{process id}.json), so two open
/// windows never overwrite or delete each other's backup. A backup whose program is no longer running is an orphan —
/// the work of a copy that crashed or was killed — and is offered for recovery on the next start.
/// The backup is a lossless <see cref="PatternSnapshot"/>, not a compiled .MD (which drops Mode 1 colours no feeder knits).
/// </summary>
public sealed class AutoSaveStore
{
    const string Prefix = "autosave-";

    public static AutoSaveStore Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NtcWT"),
        Environment.ProcessId, IsProgramRunning);

    readonly string dir;
    readonly Func<int, bool> isRunning;

    /// <param name="isRunning">Whether the copy with this process id is still running (its backup is not an orphan).</param>
    public AutoSaveStore(string directory, int processId, Func<int, bool> isRunning)
    {
        dir = directory;
        this.isRunning = isRunning;
        OwnFile = Path.Combine(directory, $"{Prefix}{processId}.json");
    }

    /// <summary>This copy's backup file.</summary>
    public string OwnFile { get; }

    // The first autosave version wrote a compiled .MD + metadata, which can't be recovered losslessly: removed.
    // (The single shared autosave.json of the next version is still recovered, as an orphan.)
    string[] Obsolete => [Path.Combine(dir, "autosave.md"), Path.Combine(dir, "autosave_meta.json")];

    /// <summary>Writes this copy's backup; false if the disk refused it.</summary>
    public bool Save(PatternDocument doc, string? originalFilePath)
    {
        try
        {
            Directory.CreateDirectory(dir);
            // Temp file + move: a crash in the middle of writing must not destroy the previous good backup.
            string tmp = OwnFile + ".tmp";
            File.WriteAllText(tmp, PatternSnapshot.From(doc, originalFilePath).ToJson());
            File.Move(tmp, OwnFile, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Removes this copy's backup (after a save or an intended close); other copies' backups are left alone.</summary>
    public void Clear()
    {
        foreach (var f in Obsolete.Append(OwnFile)) TryDelete(f);
    }

    /// <summary>Readable backups left by copies that are no longer running, newest first. Damaged ones are deleted.</summary>
    public IReadOnlyList<(PatternSnapshot Snapshot, string File)> FindOrphans()
    {
        var found = new List<(PatternSnapshot Snapshot, string File)>();
        if (!Directory.Exists(dir)) return found;
        foreach (var file in Directory.EnumerateFiles(dir, "autosave*.json"))
        {
            if (string.Equals(file, OwnFile, StringComparison.OrdinalIgnoreCase) || OwnerRunning(file)) continue;
            try
            {
                var snapshot = PatternSnapshot.FromJson(File.ReadAllText(file));
                snapshot.ToDocument(); // validates size and cell count
                found.Add((snapshot, file));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // locked: offered next start
            catch (Exception e) when (e is System.Text.Json.JsonException or MdFormatException) { TryDelete(file); }
        }
        return found.OrderByDescending(o => o.Snapshot.SavedAt).ToList();
    }

    /// <summary>Takes a recovered orphan over as this copy's backup, so it stays until the work is saved or closed.</summary>
    public void Adopt(string orphanFile)
    {
        try { File.Move(orphanFile, OwnFile, overwrite: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public void Discard(string orphanFile) => TryDelete(orphanFile);

    bool OwnerRunning(string file)
    {
        string stem = Path.GetFileNameWithoutExtension(file);
        return stem.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(stem.AsSpan(Prefix.Length), out int pid) && isRunning(pid);
    }

    /// <summary>Whether another copy of this program runs with this process id (shared with <see cref="SessionStore"/>).</summary>
    internal static bool IsProgramRunning(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            using var self = Process.GetCurrentProcess();
            // Process ids get reused: only another copy of this program counts.
            return !p.HasExited && string.Equals(p.ProcessName, self.ProcessName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    static void TryDelete(string f)
    {
        try { if (File.Exists(f)) File.Delete(f); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
