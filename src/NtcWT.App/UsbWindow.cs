using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace NtcWT.App;

/// <summary>DIRLOAD / DIRSAVE: browse a USB flash drive (or any folder), open a pattern, or save the current one there.</summary>
public sealed class UsbWindow : Window
{
    static readonly string[] PatternExts = [".md", ".wac", ".bmp", ".pcx"];
    static string? lastFolder => AppSettings.Current.LastUsbFolder;

    readonly MainWindow main;
    readonly Editor editor;
    readonly ListBox drives = new() { Width = 170 };
    readonly TextBox folder = new() { IsReadOnly = true };
    readonly ListView files = new();
    readonly TextBox saveName = new() { CharacterCasing = CharacterCasing.Upper, MaxLength = 11, Width = 140 };
    readonly TextBlock status = new() { Margin = new Thickness(4), TextWrapping = TextWrapping.Wrap };

    sealed record FileRow(string Name, string Size, string Date, string Path);

    public UsbWindow(MainWindow main, Editor editor)
    {
        this.main = main;
        this.editor = editor;
        Ui.Dialog(this, "แฟลชไดรฟ์ USB — DIRLOAD / DIRSAVE", 760);
        SizeToContent = SizeToContent.Manual;
        Height = 520;
        ResizeMode = ResizeMode.CanResize;

        var view = new GridView();
        view.Columns.Add(new GridViewColumn { Header = "ชื่อไฟล์", Width = 220, DisplayMemberBinding = new System.Windows.Data.Binding("Name") });
        view.Columns.Add(new GridViewColumn { Header = "ขนาด", Width = 90, DisplayMemberBinding = new System.Windows.Data.Binding("Size") });
        view.Columns.Add(new GridViewColumn { Header = "แก้ไขล่าสุด", Width = 140, DisplayMemberBinding = new System.Windows.Data.Binding("Date") });
        files.View = view;
        files.MouseDoubleClick += (_, _) => OpenSelected();

        drives.SelectionChanged += (_, _) =>
        {
            if (drives.SelectedItem is ListBoxItem { Tag: string root }) ShowFolder(root);
        };

        var browse = new Button { Content = "เลือกโฟลเดอร์...", Margin = new Thickness(4, 0, 0, 0) };
        browse.Click += (_, _) =>
        {
            var dlg = new OpenFolderDialog { Title = "เลือกโฟลเดอร์บนแฟลชไดรฟ์" };
            if (dlg.ShowDialog(this) == true) ShowFolder(dlg.FolderName);
        };
        var up = new Button { Content = "↑ ขึ้น", Margin = new Thickness(4, 0, 0, 0) };
        up.Click += (_, _) =>
        {
            var parent = Directory.GetParent(folder.Text);
            if (parent != null) ShowFolder(parent.FullName);
        };
        var refresh = new Button { Content = "รีเฟรช", Margin = new Thickness(4, 0, 0, 0) };
        refresh.Click += (_, _) => { LoadDrives(); if (folder.Text.Length > 0) ShowFolder(folder.Text); };

        var open = new Button { Content = "📂 เปิดไฟล์ที่เลือก (DIRLOAD)", Margin = new Thickness(0, 0, 6, 0) };
        open.Click += (_, _) => OpenSelected();
        var save = new Button { Content = "💾 บันทึกลายปัจจุบันลงโฟลเดอร์นี้ (DIRSAVE)" };
        save.Click += (_, _) => SaveHere();
        var close = new Button { Content = "ปิด", Width = 80, IsCancel = true };

        saveName.Text = Path.GetFileName(editor.Doc.Settings.PatternName);

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(refresh, Dock.Right);
        DockPanel.SetDock(browse, Dock.Right);
        DockPanel.SetDock(up, Dock.Right);
        top.Children.Add(refresh);
        top.Children.Add(browse);
        top.Children.Add(up);
        top.Children.Add(folder);

        var bottom = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(close, Dock.Right);
        bottom.Children.Add(close);
        bottom.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { open, save, new TextBlock { Text = "  ชื่อ:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 4, 0) }, saveName },
        });

        var right = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        DockPanel.SetDock(status, Dock.Bottom);
        right.Children.Add(top);
        right.Children.Add(bottom);
        right.Children.Add(status);
        right.Children.Add(files);

        var left = new DockPanel { Margin = new Thickness(0, 0, 8, 0) };
        var leftLabel = new TextBlock { Text = "ไดรฟ์", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(leftLabel, Dock.Top);
        left.Children.Add(leftLabel);
        left.Children.Add(drives);

        var root = new DockPanel { Margin = new Thickness(8) };
        DockPanel.SetDock(left, Dock.Left);
        root.Children.Add(left);
        root.Children.Add(right);
        Content = root;

        LoadDrives();
        Loaded += (_, _) => SelectStartFolder();
    }

    void LoadDrives()
    {
        drives.Items.Clear();
        foreach (var d in DriveInfo.GetDrives())
        {
            if (!d.IsReady) continue;
            string label;
            try { label = string.IsNullOrEmpty(d.VolumeLabel) ? "" : $" {d.VolumeLabel}"; } catch (IOException) { label = ""; }
            bool usb = d.DriveType == DriveType.Removable;
            drives.Items.Add(new ListBoxItem
            {
                Content = $"{(usb ? "🔌 USB" : "💽")} {d.Name}{label}",
                Tag = d.RootDirectory.FullName,
                FontWeight = usb ? FontWeights.Bold : FontWeights.Normal,
            });
        }
    }

    void SelectStartFolder()
    {
        if (lastFolder != null && Directory.Exists(lastFolder)) { ShowFolder(lastFolder); return; }
        var usb = DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady && d.DriveType == DriveType.Removable);
        if (usb != null) ShowFolder(usb.RootDirectory.FullName);
        else if (editor.FilePath != null) ShowFolder(Path.GetDirectoryName(editor.FilePath)!);
        else status.Text = "ไม่พบแฟลชไดรฟ์ — เสียบ USB แล้วกดรีเฟรช หรือเลือกโฟลเดอร์เอง";
    }

    void ShowFolder(string path)
    {
        files.Items.Clear();
        folder.Text = path;
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var info = new DirectoryInfo(dir);
                if (info.Attributes.HasFlag(FileAttributes.Hidden)) continue;
                files.Items.Add(new FileRow($"📁 {info.Name}", "", info.LastWriteTime.ToString("yyyy-MM-dd HH:mm"), dir));
            }
            int count = 0;
            foreach (var f in Directory.EnumerateFiles(path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                if (!PatternExts.Contains(Path.GetExtension(f).ToLowerInvariant())) continue;
                var info = new FileInfo(f);
                files.Items.Add(new FileRow(info.Name, $"{info.Length:N0} B", info.LastWriteTime.ToString("yyyy-MM-dd HH:mm"), f));
                count++;
            }
            AppSettings.Current.LastUsbFolder = path; AppSettings.Current.Save();
            status.Text = $"{count} ไฟล์ลาย (.MD / .WAC / .BMP / .PCX) ใน {path}";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            status.Text = $"อ่านโฟลเดอร์ไม่ได้: {e.Message}";
        }
    }

    void OpenSelected()
    {
        if (files.SelectedItem is not FileRow row) return;
        if (Directory.Exists(row.Path)) { ShowFolder(row.Path); return; }
        main.OpenPath(row.Path);
        DialogResult = true;
    }

    void SaveHere()
    {
        if (folder.Text.Length == 0 || !Directory.Exists(folder.Text))
        {
            status.Text = "เลือกไดรฟ์หรือโฟลเดอร์ก่อน";
            return;
        }
        string name = saveName.Text.Trim();
        if (name.Length == 0) name = "PATTERN.MD";
        if (!name.EndsWith(".MD") && !name.EndsWith(".WAC")) name = Path.GetFileNameWithoutExtension(name) + ".MD";
        if (name.Length > 11 || name.Any(c => c > 0x7e))
        {
            MessageBox.Show(this, "ชื่อไฟล์ต้องเป็นภาษาอังกฤษ/ตัวเลข และยาวไม่เกิน 11 ตัวอักษรรวม .MD", "ชื่อไฟล์");
            return;
        }
        string path = Path.Combine(folder.Text, name);
        if (File.Exists(path) && MessageBox.Show(this, $"มีไฟล์ {name} อยู่แล้ว ต้องการเขียนทับหรือไม่?", "DIRSAVE",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        // A copy for the machine: the working file on the PC stays the one Ctrl+S saves to.
        if (main.SaveMachineFile(path, asCopy: true))
        {
            ShowFolder(folder.Text);
            status.Text = $"✔ บันทึกสำเนา {name} ลง {folder.Text} แล้ว (เขียนลงไดรฟ์และตรวจไฟล์แล้ว) — ไฟล์งานในเครื่องยังเป็นไฟล์เดิม";
        }
    }
}
