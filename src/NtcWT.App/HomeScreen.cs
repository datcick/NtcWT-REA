using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NtcWT.App;

/// <summary>
/// Start page over the drawing area: new pattern, open, samples, and the recent files with a picture of each.
/// Shown when the program starts without a file; any document opened or created hides it.
/// </summary>
public sealed class HomeScreen : Border
{
    const int Thumb = 132;

    public event Action<string>? OpenRecent;
    public event Action? NewPattern;
    public event Action? OpenFile;
    public event Action? Samples;
    public event Action? ImportImage;
    public event Action? Continue;

    readonly WrapPanel recents = new();
    readonly TextBlock recentsEmpty = new()
    {
        Text = "ยังไม่มีไฟล์ล่าสุด — เปิดไฟล์หรือเริ่มลายใหม่ด้านบน",
        Foreground = Theme.TextMuted, Margin = new Thickness(0, 4, 0, 0),
    };
    int generation;

    public HomeScreen()
    {
        Background = Theme.Back;

        var actions = new WrapPanel { Margin = new Thickness(0, 22, 0, 0) };
        actions.Children.Add(Action("new", "ลายใหม่", "กำหนดขนาดแล้วเริ่มวาด", () => NewPattern?.Invoke()));
        actions.Children.Add(Action("open", "เปิดไฟล์", ".MD .WAC หรือรูปภาพ (รวมจาก USB)", () => OpenFile?.Invoke()));
        actions.Children.Add(Action("image", "เปิดรูปภาพเป็นลาย", "PNG, JPG, BMP … ลายใหม่ขนาดเท่ารูป", () => ImportImage?.Invoke()));
        actions.Children.Add(Action("dither", "ลายตัวอย่าง", "Jacquard, Argyle, Houndstooth ...", () => Samples?.Invoke()));
        actions.Children.Add(Action("pencil", "วาดบนกระดานเลย", "ใช้ลายตัวอย่างที่เปิดอยู่", () => Continue?.Invoke()));

        var body = new StackPanel
        {
            MaxWidth = 980, Margin = new Thickness(40, 36, 40, 36), HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "NtcWT Pattern Studio", FontSize = 26, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text },
                new TextBlock { Text = $"ออกแบบลายและบันทึกไฟล์สำหรับเครื่องทอ PaiLung NTC • เวอร์ชัน {Theme.Version}", Foreground = Theme.TextSecondary, Margin = new Thickness(0, 4, 0, 0) },
                actions,
                new TextBlock { Text = "ไฟล์ล่าสุด", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, Margin = new Thickness(0, 28, 0, 10) },
                recentsEmpty,
                recents,
            },
        };
        Child = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }

    static Button Action(string icon, string title, string detail, Action click)
    {
        var b = new Button
        {
            Width = 220, Height = 74, Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(14, 10, 14, 10),
            HorizontalContentAlignment = HorizontalAlignment.Left, Background = Theme.Panel,
            Content = new DockPanel
            {
                Children =
                {
                    Docked(new ContentControl { Content = Icons.Make(icon, 22), Foreground = Theme.Accent, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center }, Dock.Left),
                    new StackPanel
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 13.5 },
                            new TextBlock { Text = detail, Foreground = Theme.TextSecondary, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) },
                        },
                    },
                },
            },
        };
        b.Click += (_, _) => click();
        return b;
    }

    static T Docked<T>(T e, Dock dock) where T : UIElement { DockPanel.SetDock(e, dock); return e; }

    /// <summary>Rebuilds the recent-file cards; pictures load in the background (a USB stick may be slow or gone).</summary>
    public async void ShowRecent(IReadOnlyList<string> files)
    {
        int gen = ++generation;
        recents.Children.Clear();
        recentsEmpty.Visibility = files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var pending = new List<(string Path, Image Image, TextBlock Mark)>();
        foreach (var path in files)
        {
            bool exists = File.Exists(path);
            var image = new Image { Width = Thumb, Height = Thumb, Stretch = Stretch.None };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
            var mark = new TextBlock
            {
                Text = exists ? "…" : "ไม่พบไฟล์", Foreground = exists ? Theme.TextMuted : Theme.Warning,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            string folder = Path.GetDirectoryName(path) ?? "";
            var card = new Button
            {
                Width = Thumb + 22, Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(10),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top,
                Background = Theme.Panel, Opacity = exists ? 1 : 0.6, ToolTip = path,
                Content = new StackPanel
                {
                    Children =
                    {
                        new Border
                        {
                            Width = Thumb, Height = Thumb, Background = Theme.Back, CornerRadius = new CornerRadius(4),
                            Child = new Grid { Children = { mark, image } },
                        },
                        new TextBlock { Text = Path.GetFileName(path), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = folder, Foreground = Theme.TextMuted, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis },
                    },
                },
            };
            string p = path;
            card.Click += (_, _) => OpenRecent?.Invoke(p);
            recents.Children.Add(card);
            if (exists) pending.Add((path, image, mark));
        }

        foreach (var (path, image, mark) in pending)
        {
            var thumb = await Task.Run(() => PatternBrowser.Thumbnail(path, Thumb));
            if (gen != generation) return; // shown again with a newer list
            image.Source = thumb.Image;
            mark.Text = thumb.Ok ? "" : "⚠";
        }
    }
}
