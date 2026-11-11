namespace NtcWT.Core;

public sealed record DriveEntry(string RootPath, string Label, bool IsRemovable);

public interface IRemovableDrives
{
    bool IsRemovablePath(string path);
    IReadOnlyList<DriveEntry> ListDrives();
}

/// <summary>
/// Cross-platform drive discovery and removable-media detection:
/// Windows uses <see cref="DriveInfo"/>; Linux reads <c>/proc/mounts</c> and <c>/sys/block/&lt;dev&gt;/removable</c>.
/// </summary>
public sealed class SystemRemovableDrives : IRemovableDrives
{
    public static SystemRemovableDrives Instance { get; } = new();

    public bool IsRemovablePath(string path)
    {
        try
        {
            string full = Path.GetFullPath(path);
            if (OperatingSystem.IsWindows())
            {
                string? root = Path.GetPathRoot(full);
                return !string.IsNullOrEmpty(root) && new DriveInfo(root).DriveType == DriveType.Removable;
            }
            return ListLinuxRemovableMounts().Any(m =>
                full.Equals(m.MountPoint, StringComparison.Ordinal) ||
                full.StartsWith(m.MountPoint.TrimEnd('/') + "/", StringComparison.Ordinal));
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public IReadOnlyList<DriveEntry> ListDrives()
    {
        var list = new List<DriveEntry>();
        if (OperatingSystem.IsWindows())
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (!d.IsReady) continue;
                string label;
                try { label = string.IsNullOrEmpty(d.VolumeLabel) ? "" : $" {d.VolumeLabel}"; } catch (IOException) { label = ""; }
                list.Add(new DriveEntry(d.RootDirectory.FullName, $"{d.Name}{label}", d.DriveType == DriveType.Removable));
            }
            return list;
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(home) && Directory.Exists(home))
            list.Add(new DriveEntry(home, "Home", false));
        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!string.IsNullOrEmpty(docs) && Directory.Exists(docs) && !PathComparer.Equals(docs, home))
            list.Add(new DriveEntry(docs, "Documents", false));

        foreach (var (mount, label) in ListLinuxRemovableMounts())
            list.Add(new DriveEntry(mount, label, true));
        return list;
    }

    internal static IReadOnlyList<(string MountPoint, string Label)> ListLinuxRemovableMounts()
    {
        var result = new List<(string, string)>();
        try
        {
            if (!File.Exists("/proc/mounts")) return result;
            string user = Environment.UserName;
            foreach (var line in File.ReadLines("/proc/mounts"))
            {
                var parts = line.Split(' ', 4);
                if (parts.Length < 3) continue;
                string dev = parts[0];
                string mount = UnescapeProcMount(parts[1]);
                bool underUserMedia =
                    mount.StartsWith($"/media/{user}/", StringComparison.Ordinal) ||
                    mount.StartsWith($"/run/media/{user}/", StringComparison.Ordinal) ||
                    mount.StartsWith("/mnt/", StringComparison.Ordinal);
                if (!underUserMedia && !IsSysBlockRemovable(dev)) continue;
                if (!Directory.Exists(mount)) continue;
                string label = Path.GetFileName(mount.TrimEnd('/'));
                result.Add((mount, string.IsNullOrEmpty(label) ? mount : label));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return result;
    }

    static bool IsSysBlockRemovable(string devicePath)
    {
        if (!devicePath.StartsWith("/dev/", StringComparison.Ordinal)) return false;
        string name = Path.GetFileName(devicePath);
        // Strip partition number (e.g. sdb1 -> sdb, mmcblk0p1 -> mmcblk0, nvme0n1p1 -> nvme0n1)
        string block = name;
        if (name.StartsWith("sd", StringComparison.Ordinal) || name.StartsWith("hd", StringComparison.Ordinal) || name.StartsWith("vd", StringComparison.Ordinal))
        {
            while (block.Length > 0 && char.IsAsciiDigit(block[^1])) block = block[..^1];
        }
        else
        {
            int p = name.LastIndexOf('p');
            if (p > 0 && name[(p + 1)..].All(char.IsAsciiDigit)) block = name[..p];
        }
        try
        {
            string sysPath = $"/sys/block/{block}/removable";
            return File.Exists(sysPath) && File.ReadAllText(sysPath).Trim() == "1";
        }
        catch { return false; }
    }

    static string UnescapeProcMount(string s) =>
        s.Replace("\\040", " ").Replace("\\011", "\t").Replace("\\012", "\n").Replace("\\134", "\\");
}
