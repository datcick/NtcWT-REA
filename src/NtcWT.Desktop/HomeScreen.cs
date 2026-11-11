using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace NtcWT.Desktop;

/// <summary>
/// Start page over the drawing area: new pattern, open, samples, and recent files with a picture of each.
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
        Foreground = AppTheme.TextMuted,
        Margin = new Thickness(0, 4, 0, 0),
    };
    int generation;

    public HomeScreen()
    {
        Background = AppTheme.Back;

        var actions = new WrapPanel { Margin = new Thickness(0, 22, 0, 0) };
        actions.Children.Add(Action("new", "ลายใหม่", "กำหนดขนาดแล้วเริ่มวาด", () => NewPattern?.Invoke()));
        actions.Children.Add(Action("open", "เปิดไฟล์", ".MD .WAC หรือรูปภาพ (รวมจาก USB)", () => OpenFile?.Invoke()));
        actions.Children.Add(Action("image", "เปิดรูปภาพเป็นลาย", "PNG, JPG, BMP … ลายใหม่ขนาดเท่ารูป", () => ImportImage?.Invoke()));
        actions.Children.Add(Action("dither", "ลายตัวอย่าง", "Jacquard, Argyle, Houndstooth ...", () => Samples?.Invoke()));
        actions.Children.Add(Action("pencil", "วาดบนกระดานเลย", "ใช้ลายตัวอย่างที่เปิดอยู่", () => Continue?.Invoke()));

        var body = new StackPanel
        {
            MaxWidth = 980,
            Margin = new Thickness(40, 36),
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "NtcWT Pattern Studio", FontSize = 26, FontWeight = FontWeight.SemiBold, Foreground = AppTheme.Text },
                new TextBlock { Text = $"ออกแบบลายและบันทึกไฟล์สำหรับเครื่องทอ PaiLung NTC • เวอร์ชัน {AppTheme.Version} ({AppTheme.PlatformLabel})", Foreground = AppTheme.TextSecondary, Margin = new Thickness(0, 4, 0, 0) },
                actions,
                new TextBlock { Text = "ไฟล์ล่าสุด", FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = AppTheme.Text, Margin = new Thickness(0, 28, 0, 10) },
                recentsEmpty,
                recents,
            },
        };
        Child = new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
    }

    static Button Action(string icon, string title, string detail, Action click)
    {
        var iconView = Icons.Make(icon, 22, AppTheme.Accent);
        iconView.Margin = new Thickness(0, 0, 12, 0);
        iconView.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(iconView, Dock.Left);

        var b = new Button
        {
            Width = 220,
            Height = 74,
            Margin = new Thickness(0, 0, 12, 12),
            Padding = new Thickness(14, 10),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = AppTheme.Panel,
            Content = new DockPanel
            {
                Children =
                {
                    iconView,
                    new StackPanel
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, FontSize = 13.5 },
                            new TextBlock { Text = detail, Foreground = AppTheme.TextSecondary, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) },
                        },
                    },
                },
            },
        };
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Rebuilds the recent-file cards; pictures load in the background (a USB stick may be slow or gone).</summary>
    public async void ShowRecent(IReadOnlyList<string> files)
    {
        int gen = ++generation;
        recents.Children.Clear();
        recentsEmpty.IsVisible = files.Count == 0;
        var pending = new List<(string Path, Image Image, Grid Holder, TextBlock Mark)>();
        foreach (var path in files)
        {
            bool exists = File.Exists(path);
            var image = new Image { Width = Thumb, Height = Thumb, Stretch = Stretch.None };
            RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
            var mark = new TextBlock
            {
                Text = exists ? "…" : "ไม่พบไฟล์",
                Foreground = exists ? AppTheme.TextMuted : AppTheme.Warning,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var holder = new Grid { Children = { mark, image } };
            string folder = Path.GetDirectoryName(path) ?? "";
            var card = new Button
            {
                Width = Thumb + 22,
                Margin = new Thickness(0, 0, 12, 12),
                Padding = new Thickness(10),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Top,
                Background = AppTheme.Panel,
                Opacity = exists ? 1 : 0.6,
                Content = new StackPanel
                {
                    Children =
                    {
                        new Border
                        {
                            Width = Thumb,
                            Height = Thumb,
                            Background = AppTheme.Back,
                            CornerRadius = new CornerRadius(4),
                            Child = holder,
                        },
                        new TextBlock { Text = Path.GetFileName(path), FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = folder, Foreground = AppTheme.TextMuted, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis },
                    },
                },
            };
            ToolTip.SetTip(card, path);
            string p = path;
            card.Click += (_, _) => OpenRecent?.Invoke(p);
            recents.Children.Add(card);
            if (exists) pending.Add((path, image, holder, mark));
        }

        foreach (var (path, image, holder, mark) in pending)
        {
            var thumb = await Task.Run(() => PatternBrowser.Thumbnail(path, Thumb));
            if (gen != generation) return;
            image.Source = thumb.Image;
            if (thumb.Ok)
            {
                mark.IsVisible = false;
            }
            else
            {
                mark.IsVisible = false;
                var warn = Icons.Make("warning", 22, AppTheme.Warning);
                warn.HorizontalAlignment = HorizontalAlignment.Center;
                warn.VerticalAlignment = VerticalAlignment.Center;
                holder.Children.Insert(0, warn);
            }
        }
    }
}
