using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using NtcWT.Core;

namespace NtcWT.Desktop;

/// <summary>
/// Folder view with a picture of every pattern file, used by the open dialog (Ctrl+O; USB sticks are in its drive list):
/// .MD/.WAC are decoded by NtcWT.Core (files without an extension are recognised by content), .PCX through the NTC palette,
/// other raster images by Skia. Pictures load in the background one file at a time — gentle on USB sticks — and are cached
/// by path, size and date.
/// </summary>
public sealed class PatternBrowser : DockPanel
{
    const int TileSize = 112, LargeSize = 280;
    const long MaxPreviewBytes = 64L << 20;
    static readonly string[] PatternExts = [".md", ".wac", ".bmp", ".pcx", ".png", ".jpg", ".jpeg", ".gif", ".webp"];
    static readonly IBrush TileBack = AppTheme.Back;

    sealed record Entry(string Path, string Name, bool IsFolder);

    static readonly Dictionary<(string, long, DateTime, int), BitmapHelper.PreviewResult> Cache = new();

    readonly ListBox drives = new() { Width = 160 };
    readonly TextBox folderBox = new() { IsReadOnly = true };
    readonly ListBox tiles = new();
    readonly Image large = new() { Width = LargeSize, Height = LargeSize, Stretch = Stretch.None };
    readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), Width = LargeSize };
    readonly TextBlock status = new() { Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
    int folderGeneration, selectionGeneration;

    /// <summary>A file was double-clicked or Enter was pressed on it.</summary>
    public event Action<string>? FileActivated;
    public event Action? FolderChanged;

    public string? CurrentFolder { get; private set; }
    public string? SelectedFile => tiles.SelectedItem is ListBoxItem { Tag: Entry { IsFolder: false } e } ? e.Path : null;
    public string Status { set => status.Text = value; }

    public PatternBrowser()
    {
        tiles.ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel());
        ScrollViewer.SetHorizontalScrollBarVisibility(tiles, ScrollBarVisibility.Disabled);
        tiles.DoubleTapped += (_, _) => ActivateSelected();
        tiles.SelectionChanged += (_, _) => ShowSelected();
        tiles.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { ActivateSelected(); e.Handled = true; }
            else if (e.Key == Key.Back) { GoUp(); e.Handled = true; }
        };
        RenderOptions.SetBitmapInterpolationMode(large, BitmapInterpolationMode.None);

        drives.SelectionChanged += (_, _) =>
        {
            if (drives.SelectedItem is ListBoxItem { Tag: string root }) ShowFolder(root);
        };

        var up = new Button { Content = "↑ ขึ้น", Margin = new Thickness(4, 0, 0, 0) };
        ToolTip.SetTip(up, "โฟลเดอร์แม่ (Backspace)");
        up.Click += (_, _) => GoUp();

        var browse = new Button { Content = "เลือกโฟลเดอร์...", Margin = new Thickness(4, 0, 0, 0) };
        browse.Click += async (_, _) =>
        {
            var top = TopLevel.GetTopLevel(this);
            if (top == null) return;
            IStorageFolder? start = null;
            if (CurrentFolder != null && Directory.Exists(CurrentFolder))
                start = await top.StorageProvider.TryGetFolderFromPathAsync(CurrentFolder);
            var picked = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "เลือกโฟลเดอร์ลาย",
                SuggestedStartLocation = start,
                AllowMultiple = false,
            });
            if (picked.FirstOrDefault()?.TryGetLocalPath() is { } folder) ShowFolder(folder);
        };

        var refresh = new Button { Content = "รีเฟรช", Margin = new Thickness(4, 0, 0, 0) };
        ToolTip.SetTip(refresh, "อ่านไดรฟ์และโฟลเดอร์ใหม่ (เช่น หลังเสียบ USB)");
        refresh.Click += (_, _) => { LoadDrives(); if (CurrentFolder != null) ShowFolder(CurrentFolder); };

        var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        foreach (var b in new[] { refresh, browse, up }) { DockPanel.SetDock(b, Dock.Right); topBar.Children.Add(b); }
        topBar.Children.Add(folderBox);

        var largeBox = new Border
        {
            Background = TileBack,
            Width = LargeSize + 8,
            Height = LargeSize + 8,
            Child = large,
        };
        largeBox.Classes.Add("sunken");
        var side = new StackPanel { Margin = new Thickness(8, 0, 0, 0), Children = { largeBox, details } };

        var left = new DockPanel { Margin = new Thickness(0, 0, 8, 0) };
        var leftLabel = new TextBlock { Text = "ไดรฟ์ / อุปกรณ์", FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(leftLabel, Dock.Top);
        left.Children.Add(leftLabel);
        left.Children.Add(drives);

        SetDock(left, Dock.Left);
        SetDock(topBar, Dock.Top);
        SetDock(status, Dock.Bottom);
        SetDock(side, Dock.Right);
        Children.Add(left);
        Children.Add(topBar);
        Children.Add(status);
        Children.Add(side);
        Children.Add(tiles);

        LoadDrives();
    }

    public void LoadDrives()
    {
        drives.Items.Clear();
        foreach (var d in SystemRemovableDrives.Instance.ListDrives())
        {
            var icon = Icons.Make(d.IsRemovable ? "usb" : "drive", 14, d.IsRemovable ? AppTheme.Accent : AppTheme.TextSecondary);
            var lbl = new TextBlock
            {
                Text = d.IsRemovable ? $"USB {d.Label}" : d.Label,
                FontWeight = d.IsRemovable ? FontWeight.Bold : FontWeight.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            drives.Items.Add(new ListBoxItem
            {
                Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { icon, lbl } },
                Tag = d.RootPath,
            });
        }
    }

    public void ActivateSelected()
    {
        if (tiles.SelectedItem is not ListBoxItem { Tag: Entry e }) return;
        if (e.IsFolder) ShowFolder(e.Path);
        else FileActivated?.Invoke(e.Path);
    }

    void GoUp()
    {
        if (CurrentFolder != null && Directory.GetParent(CurrentFolder) is { } parent) ShowFolder(parent.FullName);
    }

    public void ShowFolder(string path)
    {
        int generation = ++folderGeneration;
        tiles.Items.Clear();
        folderBox.Text = path;
        var pending = new List<(Entry Entry, Image Image, Border Box, Control Mark)>();
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var info = new DirectoryInfo(dir);
                if (info.Attributes.HasFlag(FileAttributes.Hidden)) continue;
                AddTile(new Entry(dir, info.Name, true));
            }
            foreach (var f in Directory.EnumerateFiles(path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                if (!IsPatternFile(f)) continue;
                pending.Add(AddTile(new Entry(f, Path.GetFileName(f), false)));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            status.Text = $"อ่านโฟลเดอร์ไม่ได้: {e.Message}";
            return;
        }
        CurrentFolder = path;
        status.Text = pending.Count == 0
            ? $"ไม่มีไฟล์ลายใน {path}"
            : $"{pending.Count} ไฟล์ลาย (.MD / .WAC / รูปภาพ) — ดับเบิลคลิกหรือกด Enter เพื่อเปิด";
        FolderChanged?.Invoke();
        _ = LoadTilesAsync(generation, pending);
    }

    static bool IsPatternFile(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (PatternExts.Contains(ext)) return true;
        if (ext.Length > 0) return false;
        try
        {
            using var fs = File.OpenRead(path);
            var head = new byte[MdCodec.HeaderSize];
            return fs.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length && PatternThumbnail.LooksLikePattern(head);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    (Entry Entry, Image Image, Border Box, Control Mark) AddTile(Entry entry)
    {
        var image = new Image { Width = TileSize, Height = TileSize, Stretch = Stretch.None };
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);

        Control mark = entry.IsFolder
            ? Icons.Make("folder", 36, AppTheme.TextSecondary)
            : new TextBlock
            {
                Text = "…",
                FontSize = 18,
                Foreground = AppTheme.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        if (entry.IsFolder)
        {
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            mark.VerticalAlignment = VerticalAlignment.Center;
        }

        var box = new Border
        {
            Width = TileSize,
            Height = TileSize,
            Background = entry.IsFolder ? Brushes.Transparent : TileBack,
            CornerRadius = new CornerRadius(4),
            Child = new Grid { Children = { mark, image } },
        };
        var name = new TextBlock
        {
            Text = entry.Name,
            Width = TileSize,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 3, 0, 0),
        };
        var item = new ListBoxItem
        {
            Content = new StackPanel { Margin = new Thickness(3), Children = { box, name } },
            Tag = entry,
        };
        ToolTip.SetTip(item, entry.Name);
        tiles.Items.Add(item);
        return (entry, image, box, mark);
    }

    async Task LoadTilesAsync(int generation, List<(Entry Entry, Image Image, Border Box, Control Mark)> pending)
    {
        foreach (var (entry, image, box, mark) in pending)
        {
            var preview = await Task.Run(() => Load(entry.Path, TileSize));
            if (generation != folderGeneration) return;
            image.Source = preview.Image;
            if (preview.Ok)
            {
                mark.IsVisible = false;
            }
            else if (box.Child is Grid g)
            {
                g.Children.Remove(mark);
                var warn = Icons.Make("warning", 22, AppTheme.Warning);
                warn.HorizontalAlignment = HorizontalAlignment.Center;
                warn.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Insert(0, warn);
            }
            ToolTip.SetTip(box, $"{entry.Name}\n{preview.Info}");
        }
    }

    async void ShowSelected()
    {
        int generation = ++selectionGeneration;
        large.Source = null;
        if (tiles.SelectedItem is not ListBoxItem { Tag: Entry e }) { details.Text = ""; return; }
        if (e.IsFolder) { details.Text = $"โฟลเดอร์: {e.Name}\nดับเบิลคลิกหรือกด Enter เพื่อเข้าโฟลเดอร์"; return; }

        details.Text = $"{e.Name}\nกำลังโหลด...";
        var preview = await Task.Run(() => Load(e.Path, LargeSize));
        if (generation != selectionGeneration) return;
        large.Source = preview.Image;
        string file = "";
        try
        {
            var info = new FileInfo(e.Path);
            file = $"\n{info.Length:N0} bytes • แก้ไขล่าสุด {info.LastWriteTime:yyyy-MM-dd HH:mm}";
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        details.Text = $"{e.Name}\n{preview.Info}{file}";
    }

    // ---- decoding (runs on a background thread) ----------------------------------------------

    public static BitmapHelper.PreviewResult Thumbnail(string path, int size) => Load(path, size);

    static BitmapHelper.PreviewResult Load(string path, int size)
    {
        try
        {
            var info = new FileInfo(path);
            var key = (PathComparer.Key(path), info.Length, info.LastWriteTimeUtc, size);
            lock (Cache) { if (Cache.TryGetValue(key, out var hit)) return hit; }
            var preview = info.Length > MaxPreviewBytes
                ? new BitmapHelper.PreviewResult(null, $"ไฟล์ใหญ่เกินกว่าจะแสดงภาพ ({info.Length:N0} bytes)", false)
                : BitmapHelper.DecodeThumbnail(path, size);
            lock (Cache) { Cache[key] = preview; }
            return preview;
        }
        catch (MdFormatException e)
        {
            return new BitmapHelper.PreviewResult(null, $"ไม่ใช่ไฟล์ลาย NTC หรือไฟล์เสีย ({e.Message})", false);
        }
        catch (Exception e)
        {
            return new BitmapHelper.PreviewResult(null, $"เปิดไม่ได้: {e.Message}", false);
        }
    }
}
