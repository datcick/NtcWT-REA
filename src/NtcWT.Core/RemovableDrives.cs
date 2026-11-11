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
        try
        {
            if (!File.Exists("/proc/mounts")) return [];
            return ParseRemovableMounts(File.ReadAllText("/proc/mounts"), Environment.UserName, IsSysBlockRemovable, Directory.Exists);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// Picks the removable mounts out of <c>/proc/mounts</c> text. Mounts under <c>/media/&lt;user&gt;/</c> and
    /// <c>/run/media/&lt;user&gt;/</c> count as removable on their own (udisks only automounts removable media there);
    /// anything else, including <c>/mnt/…</c>, counts only when its block device reports <c>removable = 1</c>,
    /// so permanent disks, network shares and WSL's <c>/mnt/c</c> are not treated as USB sticks.
    /// Pure function so the rules can be tested on any OS.
    /// </summary>
    public static IReadOnlyList<(string MountPoint, string Label)> ParseRemovableMounts(
        string procMounts, string user, Func<string, bool> isRemovableDevice, Func<string, bool> directoryExists)
    {
        var result = new List<(string, string)>();
        foreach (var raw in procMounts.Split('\n'))
        {
            var parts = raw.TrimEnd('\r').Split(' ', 4);
            if (parts.Length < 3) continue;
            string dev = parts[0];
            string mount = UnescapeProcMount(parts[1]);
            bool underUserMedia = !string.IsNullOrEmpty(user) && (
                mount.StartsWith($"/media/{user}/", StringComparison.Ordinal) ||
                mount.StartsWith($"/run/media/{user}/", StringComparison.Ordinal));
            if (!underUserMedia && !isRemovableDevice(dev)) continue;
            if (!directoryExists(mount)) continue;
            string label = Path.GetFileName(mount.TrimEnd('/'));
            result.Add((mount, string.IsNullOrEmpty(label) ? mount : label));
        }
        return result;
    }

    static bool IsSysBlockRemovable(string devicePath)
    {
        string? block = BlockDeviceName(devicePath);
        if (block == null) return false;
        try
        {
            string sysPath = $"/sys/block/{block}/removable";
            return File.Exists(sysPath) && File.ReadAllText(sysPath).Trim() == "1";
        }
        catch { return false; }
    }

    /// <summary>
    /// Whole-disk name under <c>/sys/block</c> for a partition device: <c>/dev/sdb1</c> → <c>sdb</c>,
    /// <c>/dev/mmcblk0p1</c> → <c>mmcblk0</c>, <c>/dev/nvme0n1p1</c> → <c>nvme0n1</c>. Null for non-<c>/dev/</c> sources
    /// (tmpfs, network shares, …).
    /// </summary>
    public static string? BlockDeviceName(string devicePath)
    {
        if (!devicePath.StartsWith("/dev/", StringComparison.Ordinal)) return null;
        string name = Path.GetFileName(devicePath);
        if (name.Length == 0) return null;
        if (name.StartsWith("sd", StringComparison.Ordinal) || name.StartsWith("hd", StringComparison.Ordinal) || name.StartsWith("vd", StringComparison.Ordinal))
        {
            string block = name;
            while (block.Length > 0 && char.IsAsciiDigit(block[^1])) block = block[..^1];
            return block;
        }
        int p = name.LastIndexOf('p');
        if (p > 0 && p < name.Length - 1 && char.IsAsciiDigit(name[p - 1]) && name[(p + 1)..].All(char.IsAsciiDigit)) return name[..p];
        return name;
    }

    static string UnescapeProcMount(string s) =>
        s.Replace("\\040", " ").Replace("\\011", "\t").Replace("\\012", "\n").Replace("\\134", "\\");
}
