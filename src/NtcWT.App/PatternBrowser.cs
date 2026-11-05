using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using NtcWT.Core;

namespace NtcWT.App;

/// <summary>
/// Folder view with a picture of every pattern file, used by the open dialog (Ctrl+O; USB sticks are in its drive list): .MD/.WAC are
/// decoded by NtcWT.Core (files without an extension are recognised by content), .PCX through the NTC palette, other
/// images by Windows. Pictures load in the background one file at a time — gentle on USB sticks — and are cached by
/// path, size and date. The selected file gets a larger picture and its details.
/// </summary>
public sealed class PatternBrowser : DockPanel
{
    const int TileSize = 112, LargeSize = 280;
    const long MaxPreviewBytes = 64L << 20;
    static readonly string[] PatternExts = [".md", ".wac", ".bmp", ".pcx", ".png", ".jpg", ".jpeg", ".gif", ".tif", ".tiff"];
    // Frozen (Theme brushes are): this class's statics may first be touched on a background thread (Thumbnail),
    // and an unfrozen brush made there can't be drawn on the UI thread.
    static readonly Brush TileBack = Theme.Back;

    sealed record Entry(string Path, string Name, bool IsFolder);
    sealed record Preview(BitmapSource? Image, string Info, bool Ok);

    static readonly Dictionary<(string, long, DateTime, int), Preview> Cache = new();

    readonly ListBox drives = new() { Width = 150 };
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
        tiles.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));
        ScrollViewer.SetHorizontalScrollBarVisibility(tiles, ScrollBarVisibility.Disabled);
        tiles.MouseDoubleClick += (_, _) => ActivateSelected();
        tiles.SelectionChanged += (_, _) => ShowSelected();
        tiles.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { ActivateSelected(); e.Handled = true; }
            else if (e.Key == Key.Back) { GoUp(); e.Handled = true; }
        };
        RenderOptions.SetBitmapScalingMode(large, BitmapScalingMode.NearestNeighbor);

        drives.SelectionChanged += (_, _) =>
        {
            if (drives.SelectedItem is ListBoxItem { Tag: string root }) ShowFolder(root);
        };

        var up = new Button { Content = "↑ ขึ้น", Margin = new Thickness(4, 0, 0, 0), ToolTip = "โฟลเดอร์แม่ (Backspace)" };
        up.Click += (_, _) => GoUp();
        var browse = new Button { Content = "เลือกโฟลเดอร์...", Margin = new Thickness(4, 0, 0, 0) };
        browse.Click += (_, _) =>
        {
            var dlg = new OpenFolderDialog { Title = "เลือกโฟลเดอร์ลาย" };
            if (CurrentFolder != null && Directory.Exists(CurrentFolder)) dlg.InitialDirectory = CurrentFolder;
            if (dlg.ShowDialog(Window.GetWindow(this)) == true) ShowFolder(dlg.FolderName);
        };
        var refresh = new Button { Content = "รีเฟรช", Margin = new Thickness(4, 0, 0, 0), ToolTip = "อ่านไดรฟ์และโฟลเดอร์ใหม่ (เช่น หลังเสียบ USB)" };
        refresh.Click += (_, _) => { LoadDrives(); if (CurrentFolder != null) ShowFolder(CurrentFolder); };

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        foreach (var b in new[] { refresh, browse, up }) { DockPanel.SetDock(b, Dock.Right); top.Children.Add(b); }
        top.Children.Add(folderBox);

        var largeBox = new Border
        {
            Background = TileBack, Width = LargeSize + 8, Height = LargeSize + 8,
            Child = large, Style = (Style)Application.Current.FindResource("Sunken"),
        };
        var side = new StackPanel { Margin = new Thickness(8, 0, 0, 0), Children = { largeBox, details } };

        var left = new DockPanel { Margin = new Thickness(0, 0, 8, 0) };
        var leftLabel = new TextBlock { Text = "ไดรฟ์", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(leftLabel, Dock.Top);
        left.Children.Add(leftLabel);
        left.Children.Add(drives);

        SetDock(left, Dock.Left);
        SetDock(top, Dock.Top);
        SetDock(status, Dock.Bottom);
        SetDock(side, Dock.Right);
        Children.Add(left);
        Children.Add(top);
        Children.Add(status);
        Children.Add(side);
        Children.Add(tiles);

        LoadDrives();
    }

    public void LoadDrives()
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
        var pending = new List<(Entry Entry, Image Image, TextBlock Mark)>();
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
        // No extension: a pattern copied or renamed without ".MD" is still recognised by its header.
        try
        {
            using var fs = File.OpenRead(path);
            var head = new byte[MdCodec.HeaderSize];
            return fs.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length && PatternThumbnail.LooksLikePattern(head);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    (Entry, Image, TextBlock) AddTile(Entry entry)
    {
        var image = new Image { Width = TileSize, Height = TileSize, Stretch = Stretch.None };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        var mark = new TextBlock
        {
            Text = entry.IsFolder ? "📁" : "…", FontSize = entry.IsFolder ? 40 : 20, Foreground = Brushes.Gray,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var box = new Grid
        {
            Width = TileSize, Height = TileSize,
            Background = entry.IsFolder ? Brushes.Transparent : TileBack,
            Children = { mark, image },
        };
        var name = new TextBlock
        {
            Text = entry.Name, Width = TileSize, TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0),
        };
        tiles.Items.Add(new ListBoxItem
        {
            Content = new StackPanel { Margin = new Thickness(3), Children = { box, name } },
            Tag = entry, ToolTip = entry.Name,
        });
        return (entry, image, mark);
    }

    async Task LoadTilesAsync(int generation, List<(Entry Entry, Image Image, TextBlock Mark)> pending)
    {
        foreach (var (entry, image, mark) in pending)
        {
            var preview = await Task.Run(() => Load(entry.Path, TileSize));
            if (generation != folderGeneration) return; // another folder is shown now
            image.Source = preview.Image;
            mark.Text = preview.Ok ? "" : "⚠";
            ((FrameworkElement)image.Parent).ToolTip = $"{entry.Name}\n{preview.Info}";
        }
    }

    async void ShowSelected()
    {
        int generation = ++selectionGeneration;
        large.Source = null;
        if (tiles.SelectedItem is not ListBoxItem { Tag: Entry e }) { details.Text = ""; return; }
        if (e.IsFolder) { details.Text = $"📁 {e.Name}\nดับเบิลคลิกหรือกด Enter เพื่อเข้าโฟลเดอร์"; return; }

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

    /// <summary>Picture and one-line details of a pattern or image file (cached; safe on any thread, never throws).</summary>
    public static (BitmapSource? Image, string Info, bool Ok) Thumbnail(string path, int size)
    {
        var p = Load(path, size);
        return (p.Image, p.Info, p.Ok);
    }

    static Preview Load(string path, int size)
    {
        try
        {
            var info = new FileInfo(path);
            var key = (path.ToUpperInvariant(), info.Length, info.LastWriteTimeUtc, size);
            lock (Cache) { if (Cache.TryGetValue(key, out var hit)) return hit; }
            var preview = info.Length > MaxPreviewBytes
                ? new Preview(null, $"ไฟล์ใหญ่เกินกว่าจะแสดงภาพ ({info.Length:N0} bytes)", false)
                : Decode(path, size);
            lock (Cache) { Cache[key] = preview; }
            return preview;
        }
        catch (MdFormatException e)
        {
            return new Preview(null, $"⚠ ไม่ใช่ไฟล์ลาย NTC หรือไฟล์เสีย ({e.Message})", false);
        }
        // A damaged or unreadable file must show as a warning tile, never break the browser (any decoder error lands here).
        catch (Exception e)
        {
            return new Preview(null, $"⚠ เปิดไม่ได้: {e.Message}", false);
        }
    }

    static Preview Decode(string path, int size)
    {
        byte[] bytes = File.ReadAllBytes(path);
        string ext = Path.GetExtension(path).ToLowerInvariant();

        if (ext is ".md" or ".wac" || (ext.Length == 0 && PatternThumbnail.LooksLikePattern(bytes)))
        {
            var doc = PatternFile.Open(bytes);
            var s = doc.Settings;
            int mode = s.Mode == 0 ? 1 : s.Mode;
            string what = doc.RawRows
                ? $"แถวเครื่อง {doc.Design.Width}×{doc.Design.Height} • Mode {mode}"
                : $"{doc.Design.Width}×{doc.Design.Height} เข็ม • Mode {mode}" + (mode == 1 ? $" • {s.FeederCount} Feeder" : "");
            return new Preview(ToBitmap(PatternThumbnail.Render(doc.Design, size, size)),
                $"{what}\nชื่อในเครื่อง: {s.PatternName}" + (s.Needles > 0 ? $" • {s.Gauge}G {s.Needles} เข็ม" : ""), true);
        }
        if (ext == ".pcx")
        {
            var d = ImageCodecs.DecodePcx(bytes);
            return new Preview(ToBitmap(PatternThumbnail.Render(d, size, size)), $"รูปภาพ PCX {d.Width}×{d.Height} px", true);
        }

        using var ms = new MemoryStream(bytes);
        var frame = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        int w = frame.PixelWidth, h = frame.PixelHeight;
        double scale = Math.Min(1.0, Math.Min((double)size / w, (double)size / h));
        BitmapSource scaled = scale < 1 ? new TransformedBitmap(frame, new ScaleTransform(scale, scale)) : frame;
        // Copy into plain pixels: the picture is made on a background thread and shown on the UI thread.
        var bgr = new FormatConvertedBitmap(scaled, PixelFormats.Bgr32, null, 0);
        var px = new int[bgr.PixelWidth * bgr.PixelHeight];
        bgr.CopyPixels(px, bgr.PixelWidth * 4, 0);
        return new Preview(ToBitmap(new Thumbnail(bgr.PixelWidth, bgr.PixelHeight, px)),
            $"รูปภาพ {w}×{h} px — เปิดแล้วจะถามขนาดและแปลงเป็นสี NTC", true);
    }

    static BitmapSource ToBitmap(Thumbnail t)
    {
        var b = BitmapSource.Create(t.Width, t.Height, 96, 96, PixelFormats.Bgr32, null, t.Pixels, t.Width * 4);
        b.Freeze();
        return b;
    }
}
