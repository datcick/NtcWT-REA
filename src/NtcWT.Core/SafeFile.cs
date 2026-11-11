using System.Runtime.InteropServices;
using System.Text;

namespace NtcWT.Core;

/// <summary>
/// Atomic, write-through file writes for sessions, settings and machine files.
/// Writes to a temporary file next to the target, forces it out of the write cache, and only then replaces the target.
/// </summary>
public static class SafeFile
{
    public static void WriteDurably(string path, string text) =>
        WriteDurably(path, Encoding.UTF8.GetBytes(text));

    public static void WriteDurably(string path, ReadOnlySpan<byte> bytes)
    {
        string tmp = path + ".tmp";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                fs.Write(bytes);
                fs.Flush(flushToDisk: true);
            }
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            TryDelete(tmp);
        }
    }

    /// <summary>
    /// Writes a machine file safely: writes to <c>.tmp</c> with write-through + flush, reads back and verifies exact
    /// bytes, decodes with <see cref="MdCodec.DecodeFile"/>, moves into place, and on non-Windows syncs the parent
    /// directory and re-reads the final file so USB flash drives (vfat) don't lose the rename on unplug.
    /// </summary>
    public static void WriteVerified(string path, byte[] bytes)
    {
        string tmp = path + ".tmp";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                fs.Write(bytes);
                fs.Flush(flushToDisk: true);
            }
            var check = File.ReadAllBytes(tmp);
            if (!check.AsSpan().SequenceEqual(bytes))
                throw new IOException("ไฟล์ที่อ่านกลับมาไม่ตรงกับที่เขียน");
            MdCodec.DecodeFile(check);
            File.Move(tmp, path, overwrite: true);
            if (!OperatingSystem.IsWindows())
            {
                string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (dir != null) SyncDirectory(dir);
                var finalCheck = File.ReadAllBytes(path);
                if (!finalCheck.AsSpan().SequenceEqual(bytes))
                    throw new IOException("ไฟล์หลังบันทึกไม่ตรงกับข้อมูลที่เขียน");
            }
        }
        finally
        {
            TryDelete(tmp);
        }
    }

    static void SyncDirectory(string dir)
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()) return;
        int fd = PosixOpen(dir, 0); // O_RDONLY == 0 on Linux and macOS
        if (fd < 0) return;
        try { PosixFsync(fd); }
        finally { PosixClose(fd); }
    }

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    static extern int PosixOpen([MarshalAs(UnmanagedType.LPUTF8Str)] string pathname, int flags);

    [DllImport("libc", EntryPoint = "fsync", SetLastError = true)]
    static extern int PosixFsync(int fd);

    [DllImport("libc", EntryPoint = "close", SetLastError = true)]
    static extern int PosixClose(int fd);

    static void TryDelete(string f)
    {
        try { if (File.Exists(f)) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
