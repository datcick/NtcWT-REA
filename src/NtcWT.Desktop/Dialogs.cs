using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using NtcWT.Core;

namespace NtcWT.Desktop;

/// <summary>Small helpers to build dark-themed modal dialog forms consistently across Windows and Linux.</summary>
static class Ui
{
    public static Window Dialog(Window w, string title, double width)
    {
        w.Title = title;
        w.Width = width;
        w.SizeToContent = SizeToContent.Height;
        w.CanResize = false;
        w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        w.ShowInTaskbar = false;
        return w;
    }

    public static Border Group(string header, Control body)
    {
        var title = new TextBlock
        {
            Text = header,
            Foreground = AppTheme.TextSecondary,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(10, 7, 10, 2),
        };
        DockPanel.SetDock(title, Dock.Top);

        var contentWrap = new Border
        {
            Padding = new Thickness(10, 4, 10, 8),
            Child = body,
        };

        return new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = AppTheme.Bar,
            BorderBrush = AppTheme.Border,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 8),
            Child = new DockPanel { Children = { title, contentWrap } },
        };
    }

    public static Grid Form(params (string Label, Control Field)[] rows)
    {
        var g = new Grid { Margin = new Thickness(4) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        for (int i = 0; i < rows.Length; i++)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock
            {
                Text = rows[i].Label,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 3, 10, 3),
            };
            Grid.SetRow(l, i);
            g.Children.Add(l);
            rows[i].Field.Margin = new Thickness(0, 3, 0, 3);
            Grid.SetRow(rows[i].Field, i);
            Grid.SetColumn(rows[i].Field, 1);
            g.Children.Add(rows[i].Field);
        }
        return g;
    }

    public static StackPanel Buttons(Window w, Func<bool> onOk, string okText = "ตกลง") =>
        ButtonsAsync(w, () => Task.FromResult(onOk()), okText);

    public static StackPanel ButtonsAsync(Window w, Func<Task<bool>> onOkAsync, string okText = "ตกลง")
    {
        var ok = new Button { Content = okText, Width = 96, IsDefault = true };
        ok.Classes.Add("default");
        var cancel = new Button { Content = "ยกเลิก", Width = 90, IsCancel = true };
        ok.Click += async (_, _) =>
        {
            if (await onOkAsync()) w.Close(true);
        };
        cancel.Click += (_, _) => w.Close(false);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 6,
            Margin = new Thickness(8),
            Children = { ok, cancel },
        };
    }

    public static (Grid Container, TextBox Box) EditableChoice(int value, params int[] options)
    {
        var box = new TextBox { Text = value.ToString() };
        var menu = new MenuFlyout();
        foreach (int o in options)
        {
            string s = o.ToString();
            var item = new MenuItem { Header = s };
            item.Click += (_, _) => box.Text = s;
            menu.Items.Add(item);
        }
        var drop = new Button
        {
            Content = Icons.Make("chevron", 12),
            Width = 28,
            Padding = new Thickness(0),
            Margin = new Thickness(4, 0, 0, 0),
            Flyout = menu,
        };
        var g = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Star },
                new ColumnDefinition { Width = GridLength.Auto },
            },
        };
        Grid.SetColumn(box, 0);
        Grid.SetColumn(drop, 1);
        g.Children.Add(box);
        g.Children.Add(drop);
        return (g, box);
    }

    public static ComboBox Choice(int selected, params string[] items)
    {
        var c = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var i in items) c.Items.Add(new ComboBoxItem { Content = i });
        c.SelectedIndex = Math.Clamp(selected, 0, items.Length - 1);
        return c;
    }

    public static void MakeUpperCase(TextBox tb)
    {
        bool updating = false;
        tb.TextChanged += (_, _) =>
        {
            if (updating) return;
            string cur = tb.Text ?? "";
            string upper = cur.ToUpperInvariant();
            if (cur == upper) return;
            updating = true;
            int caret = tb.CaretIndex;
            tb.Text = upper;
            tb.CaretIndex = Math.Min(caret, upper.Length);
            updating = false;
        };
    }

    public static async Task<(bool Ok, int Value)> ReadIntAsync(Window owner, string? text, int min, int max, string what)
    {
        if (int.TryParse((text ?? "").Trim(), out int value) && value >= min && value <= max)
            return (true, value);
        await Msg.ShowAsync(owner, $"{what} ต้องเป็นตัวเลข {min:N0}..{max:N0}", "ค่าไม่ถูกต้อง", MsgButtons.OK, MsgIcon.Warning);
        return (false, 0);
    }

    public static IBrush CodeBrush(byte code)
    {
        var (r, g, b) = Palette.Rgb(code);
        return new SolidColorBrush(Color.FromRgb(r, g, b));
    }
}

public sealed class SizeDialog : Window
{
    public int W { get; private set; }
    public int H { get; private set; }

    public SizeDialog(string title, int width, int height)
    {
        Ui.Dialog(this, title, 310);
        var tw = new TextBox { Text = width.ToString() };
        var th = new TextBox { Text = height.ToString() };
        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                Ui.Form(("ความกว้าง (เข็ม):", tw), ("ความสูง (แถว):", th)),
                Ui.ButtonsAsync(this, async () =>
                {
                    var (okW, w) = await Ui.ReadIntAsync(this, tw.Text, 1, MdCodec.MaxWidth, "ความกว้าง");
                    if (!okW) return false;
                    var (okH, h) = await Ui.ReadIntAsync(this, th.Text, 1, MdCodec.MaxHeight, "ความสูง");
                    if (!okH) return false;
                    W = w;
                    H = h;
                    return true;
                }),
            },
        };
        Opened += (_, _) => { tw.Focus(); tw.SelectAll(); };
    }
}

/// <summary>One line of text (e.g. a fill pattern's name).</summary>
public sealed class TextDialog : Window
{
    public string Value { get; private set; } = "";

    public TextDialog(string title, string label, string value)
    {
        Ui.Dialog(this, title, 350);
        var box = new TextBox { Text = value, MaxLength = 40 };
        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                Ui.Form((label, box)),
                Ui.ButtonsAsync(this, async () =>
                {
                    Value = (box.Text ?? "").Trim();
                    if (Value.Length > 0) return true;
                    await Msg.ShowAsync(this, "ใส่ชื่อก่อน", title, MsgButtons.OK, MsgIcon.Warning);
                    return false;
                }),
            },
        };
        Opened += (_, _) => { box.Focus(); box.SelectAll(); };
    }
}

public sealed class ListDialog : Window
{
    public int SelectedIndex { get; private set; }

    public ListDialog(string title, string prompt, IEnumerable<string> items)
    {
        Ui.Dialog(this, title, 390);
        var list = new ListBox { Height = 150, Margin = new Thickness(0, 4, 0, 0) };
        foreach (var i in items) list.Items.Add(i);
        list.SelectedIndex = 0;
        list.DoubleTapped += (_, _) =>
        {
            if (list.SelectedIndex >= 0) { SelectedIndex = list.SelectedIndex; Close(true); }
        };
        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                new TextBlock { Text = prompt },
                list,
                Ui.Buttons(this, () => { SelectedIndex = list.SelectedIndex; return SelectedIndex >= 0; }, "เปิด"),
            },
        };
    }
}

/// <summary>Dialog to view and edit the 11-byte ASCII header name shown on the knitting machine.</summary>
public sealed class HeaderNameDialog : Window
{
    public string HeaderName { get; private set; } = "";

    public HeaderNameDialog(string currentName, string fileName)
    {
        Ui.Dialog(this, "ชื่อลายในเครื่องทอ (Header Name)", 440);
        var txtName = new TextBox
        {
            Text = currentName,
            MaxLength = 11,
            FontSize = 13,
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 4, 0, 4),
        };
        Ui.MakeUpperCase(txtName);

        var txtFile = new TextBlock
        {
            Text = fileName,
            Foreground = AppTheme.TextSecondary,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var note = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Foreground = AppTheme.TextSecondary,
            FontSize = 11.5,
            Margin = new Thickness(4, 6, 4, 6),
            Text = "เครื่องทอ PaiLung จะแสดงชื่อนี้บนหน้าจอด้านหน้าเครื่อง (ไม่ใช่ชื่อไฟล์บน USB)\n" +
                   "จำกัดเฉพาะตัวอักษรภาษาอังกฤษและตัวเลข สูงสุด 11 ตัวอักษร เช่น PATTERN.MD",
        };

        Content = new StackPanel
        {
            Margin = new Thickness(10),
            Children =
            {
                Ui.Form(
                    ("ชื่อไฟล์บนดิสก์:", txtFile),
                    ("ชื่อในเครื่องทอ (≤ 11 ตัว):", txtName)),
                note,
                Ui.ButtonsAsync(this, async () =>
                {
                    string n = (txtName.Text ?? "").Trim();
                    if (string.IsNullOrEmpty(n)) n = "PATTERN.MD";
                    if (n.Any(c => c > 0x7e || c < 0x20))
                    {
                        await Msg.ShowAsync(this, "ชื่อลายต้องเป็นตัวอักษรภาษาอังกฤษ/ตัวเลขเท่านั้น (เครื่องอ่านภาษาไทยไม่ได้)", "ค่าไม่ถูกต้อง");
                        return false;
                    }
                    HeaderName = MdSettings.ToHeaderName(n);
                    return true;
                }, "บันทึกชื่อ"),
            },
        };
        Opened += (_, _) => { txtName.Focus(); txtName.SelectAll(); };
    }
}

/// <summary>Options for importing external images (asking dimensions, scaling mode, and allowed palette codes).</summary>
public sealed class ImportImageDialog : Window
{
    public int TargetW { get; private set; }
    public int TargetH { get; private set; }
    public bool SmoothScaling { get; private set; }
    public List<byte> AllowedCodes { get; } = [];

    const int PreviewSize = 300;

    public ImportImageDialog(string imagePath, int origW, int origH, MdSettings settings, byte[] bgra,
        (int Width, int Height, int AtX, int AtY)? placeOn = null)
    {
        Ui.Dialog(this, placeOn != null ? "นำเข้ารูปภาพลงในลายนี้ (ขนาดจริง)" : "เปิดรูปภาพเป็นลายใหม่", 850);
        string fileName = Path.GetFileName(imagePath);

        int initW = origW;
        if (settings.Needles > 0 && initW > settings.Needles) initW = settings.Needles;
        int initH = Math.Max(1, (int)Math.Round((double)initW * origH / origW));

        var txtW = new TextBox { Text = initW.ToString(), Width = 84 };
        var txtH = new TextBox { Text = initH.ToString(), Width = 84 };
        var chkAspect = new CheckBox { Content = "คงอัตราส่วนเดิม", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        var chkSmooth = new CheckBox { Content = "เกลี่ยภาพเรียบเนียน (Bilinear) — เหมาะกับภาพถ่าย/ภาพวาดทั่วไป", IsChecked = true, Margin = new Thickness(0, 6, 0, 4) };

        bool updating = false;
        txtW.TextChanged += (_, _) =>
        {
            if (updating || chkAspect.IsChecked != true) return;
            if (int.TryParse((txtW.Text ?? "").Trim(), out int w) && w > 0)
            {
                updating = true;
                txtH.Text = Math.Max(1, (int)Math.Round((double)w * origH / origW)).ToString();
                updating = false;
            }
        };
        txtH.TextChanged += (_, _) =>
        {
            if (updating || chkAspect.IsChecked != true) return;
            if (int.TryParse((txtH.Text ?? "").Trim(), out int h) && h > 0)
            {
                updating = true;
                txtW.Text = Math.Max(1, (int)Math.Round((double)h * origW / origH)).ToString();
                updating = false;
            }
        };

        var btnFitNeedles = new Button
        {
            Content = $"พอดีจำนวนเข็มเครื่อง ({settings.Needles} เข็ม)",
            Margin = new Thickness(0, 6, 0, 0),
            Padding = new Thickness(8, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        btnFitNeedles.Click += (_, _) =>
        {
            if (settings.Needles > 0) txtW.Text = settings.Needles.ToString();
        };

        var usableInMode = Validator.UsableCodes(settings);
        var colorBoxes = new CheckBox[16];
        var colorGrid = new UniformGrid { Columns = 4, Margin = new Thickness(2) };

        for (int c = 0; c < 16; c++)
        {
            byte code = (byte)c;
            var (r, g, b) = Palette.Rgb(code);
            var swatch = new Border
            {
                Width = 14,
                Height = 14,
                Background = new SolidColorBrush(Color.FromRgb(r, g, b)),
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { swatch, new TextBlock { Text = $"{code}: {Palette.Codes[code].Short}", VerticalAlignment = VerticalAlignment.Center } },
            };

            bool isChecked = settings.Mode != 1 || usableInMode.Contains(code);
            var cb = new CheckBox { Content = panel, IsChecked = isChecked, Margin = new Thickness(2, 3) };
            if (settings.Mode == 1 && !usableInMode.Contains(code))
            {
                ToolTip.SetTip(cb, $"รหัส {code} ({Palette.Codes[code].Name})\nใน Mode 1 สีนี้จะกลายเป็น MISS (ลอยเข็ม)");
                cb.Opacity = 0.55;
            }
            colorBoxes[c] = cb;
            colorGrid.Children.Add(cb);
        }

        var btnAllColors = new Button { Content = "ทุกสี (16)", Padding = new Thickness(8, 3) };
        btnAllColors.Click += (_, _) => { foreach (var cb in colorBoxes) cb.IsChecked = true; };

        var btnMode1Colors = new Button { Content = "เฉพาะสี Mode 1", Padding = new Thickness(8, 3) };
        btnMode1Colors.Click += (_, _) =>
        {
            for (int c = 0; c < 16; c++) colorBoxes[c].IsChecked = usableInMode.Contains((byte)c);
        };

        var btnMono = new Button
        {
            Content = "2 สี (พื้น MISS + ด้าย C1)",
            Padding = new Thickness(8, 3),
        };
        ToolTip.SetTip(btnMono, "ส่วนมืดของภาพ = พื้น MISS (รหัส 9) • ส่วนสว่าง = ด้าย C1 (รหัส 1)");
        btnMono.Click += (_, _) =>
        {
            for (int c = 0; c < 16; c++) colorBoxes[c].IsChecked = c == Palette.Miss || c == 1;
        };

        var colorActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 4, 0, 6),
            Children = { btnAllColors, btnMode1Colors, btnMono },
        };

        var sizeContent = new StackPanel
        {
            Margin = new Thickness(4),
            Children =
            {
                new TextBlock { Text = $"ขนาดภาพต้นฉบับ: {origW} × {origH} พิกเซล", Foreground = AppTheme.TextSecondary, Margin = new Thickness(0, 0, 0, 6) },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 4,
                    Children =
                    {
                        new TextBlock { Text = "กว้าง:", VerticalAlignment = VerticalAlignment.Center },
                        txtW,
                        new TextBlock { Text = " สูง:", VerticalAlignment = VerticalAlignment.Center },
                        txtH,
                        chkAspect,
                    },
                },
                btnFitNeedles,
                chkSmooth,
            },
        };
        var sizeGroup = Ui.Group("ขนาดลาย (เข็ม × แถว)", sizeContent);

        var colorGroup = Ui.Group("สี NTC ที่อนุญาตให้ใช้", new StackPanel
        {
            Margin = new Thickness(4),
            Children = { colorActions, colorGrid },
        });

        var previewImage = new Image { Width = PreviewSize, Height = PreviewSize, Stretch = Stretch.None };
        RenderOptions.SetBitmapInterpolationMode(previewImage, BitmapInterpolationMode.None);
        var previewNote = new TextBlock
        {
            Foreground = AppTheme.TextSecondary,
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
            Width = PreviewSize,
        };

        var previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        void UpdatePreview()
        {
            previewTimer.Stop();
            if (!int.TryParse((txtW.Text ?? "").Trim(), out int w) || !int.TryParse((txtH.Text ?? "").Trim(), out int h)
                || w < 1 || h < 1 || w > MdCodec.MaxWidth || h > MdCodec.MaxHeight)
            {
                previewNote.Text = $"ใส่ขนาด 1–{MdCodec.MaxWidth:N0} × 1–{MdCodec.MaxHeight:N0}";
                return;
            }
            var allowed = colorBoxes.Select((cb, i) => (cb, i)).Where(x => x.cb.IsChecked == true).Select(x => (byte)x.i).ToList();
            if (allowed.Count == 0) { previewNote.Text = "เลือกสีอย่างน้อย 1 สี"; return; }

            double fit = Math.Min(1.0, Math.Min((double)PreviewSize / w, (double)PreviewSize / h));
            int pw = Math.Max(1, (int)(w * fit)), ph = Math.Max(1, (int)(h * fit));
            var cells = ImageCodecs.FromBgra(pw, ph, ImageCodecs.ResizeBgra(origW, origH, bgra, pw, ph, chkSmooth.IsChecked == true), allowed);
            int k = Math.Max(1, Math.Min(PreviewSize / pw, PreviewSize / ph));
            previewImage.Source = BitmapHelper.ToBitmap(PatternThumbnail.Render(cells, pw * k, ph * k));
            previewNote.Text = fit < 1
                ? $"ลาย {w:N0} × {h:N0} เข็ม — ภาพนี้ย่อให้ดู (1 จุด ≈ {1 / fit:0.#} เข็ม)"
                : $"ลาย {w:N0} × {h:N0} เข็ม" + (k > 1 ? $" — ขยาย {k} เท่าให้เห็นแต่ละเข็ม" : "");
        }

        previewTimer.Tick += (_, _) => UpdatePreview();
        void Later() { previewTimer.Stop(); previewTimer.Start(); }
        txtW.TextChanged += (_, _) => Later();
        txtH.TextChanged += (_, _) => Later();
        chkSmooth.IsCheckedChanged += (_, _) => Later();
        foreach (var cb in colorBoxes) cb.IsCheckedChanged += (_, _) => Later();
        Opened += (_, _) => UpdatePreview();

        var previewGroup = Ui.Group("ตัวอย่างผลลัพธ์", new StackPanel
        {
            Margin = new Thickness(4),
            Children =
            {
                new Border
                {
                    Width = PreviewSize + 2,
                    Height = PreviewSize + 2,
                    Background = AppTheme.Back,
                    BorderBrush = AppTheme.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Child = previewImage,
                },
                previewNote,
            },
        });
        previewGroup.Margin = new Thickness(10, 0, 0, 8);

        if (placeOn is { } p)
        {
            txtW.Text = origW.ToString();
            txtH.Text = origH.ToString();
            txtW.IsEnabled = txtH.IsEnabled = false;
            chkAspect.IsVisible = btnFitNeedles.IsVisible = chkSmooth.IsVisible = false;
            chkSmooth.IsChecked = false;
            bool bigger = origW > p.Width || origH > p.Height;
            sizeGroup = Ui.Group("ขนาดจริง (1 พิกเซล = 1 เข็ม)", new StackPanel
            {
                Margin = new Thickness(4),
                Children =
                {
                    new TextBlock { Text = $"ขนาดภาพต้นฉบับ: {origW} × {origH} พิกเซล", Foreground = AppTheme.TextSecondary, Margin = new Thickness(0, 0, 0, 6) },
                    new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = bigger ? AppTheme.Warning : AppTheme.TextSecondary,
                        Text = $"วางลงในลายปัจจุบัน ({p.Width:N0} × {p.Height:N0} เข็ม — ขนาดลายไม่เปลี่ยน)\n" +
                               "กด \"วางลงในลาย\" แล้วรูปจะติดกับเมาส์ — คลิกบนลายตรงจุดที่จะวาง (Esc = ยกเลิก)\n" +
                               (bigger ? "รูปใหญ่กว่าลาย ส่วนที่เกินขอบจะถูกตัด\n" : "") +
                               "ส่วนโปร่งใสของรูปไม่ทับลายเดิม • ต้องการลายใหม่ขนาดเท่ารูป: ใช้ ไฟล์ › เปิด (Ctrl+O) แทน",
                    },
                },
            });
        }

        var leftColumn = new StackPanel { Width = 470, Children = { sizeGroup, colorGroup } };
        Content = new StackPanel
        {
            Margin = new Thickness(10),
            Children =
            {
                new TextBlock { Text = $"นำเข้ารูป: {fileName}", FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 0, 6) },
                new StackPanel { Orientation = Orientation.Horizontal, Children = { leftColumn, previewGroup } },
                Ui.ButtonsAsync(this, async () =>
                {
                    var (okW, w) = await Ui.ReadIntAsync(this, txtW.Text, 1, MdCodec.MaxWidth, "ความกว้าง");
                    if (!okW) return false;
                    var (okH, h) = await Ui.ReadIntAsync(this, txtH.Text, 1, MdCodec.MaxHeight, "ความสูง");
                    if (!okH) return false;

                    AllowedCodes.Clear();
                    for (byte c = 0; c < 16; c++)
                        if (colorBoxes[c].IsChecked == true) AllowedCodes.Add(c);

                    if (AllowedCodes.Count == 0)
                    {
                        await Msg.ShowAsync(this, "ต้องเลือกอย่างน้อย 1 สี", "ไม่มีสีที่เลือก", MsgButtons.OK, MsgIcon.Warning);
                        return false;
                    }

                    TargetW = w;
                    TargetH = h;
                    SmoothScaling = chkSmooth.IsChecked == true;
                    return true;
                }, placeOn != null ? "วางลงในลาย" : "สร้างลาย"),
            },
        };
    }
}

/// <summary>Machine parameters, divided into Pattern Info and Knitting Machine Settings.</summary>
public sealed class MachineWindow : Window
{
    public MachineWindow(Editor editor)
    {
        Ui.Dialog(this, "ตั้งค่าเครื่องทอ (Machine Settings)", 510);
        var s = editor.Doc.Settings;
        int initialMode = s.Mode;

        var preset = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        preset.Items.Add(new ComboBoxItem { Content = "— เลือกค่าสำเร็จรูป —" });
        foreach (var p in MachinePreset.All) preset.Items.Add(new ComboBoxItem { Content = p.Label });
        preset.SelectedIndex = 0;

        var name = new TextBox { Text = s.PatternName, MaxLength = 11 };
        Ui.MakeUpperCase(name);

        var mode = Ui.Choice(s.Mode - 1, "Mode 1 — Feeder / Tuck mask (Jacquard)", "Mode 2 — Direct (แถวตามที่วาด)", "Mode 3 — SLV");
        var (gaugeHost, gaugeBox) = Ui.EditableChoice(s.Gauge, 14, 16, 18, 20, 22, 24, 28);
        var (needlesHost, needlesBox) = Ui.EditableChoice(s.Needles, 1480, 1656, 1872, 1920, 2640);
        var feeders = new TextBox { Text = s.FeederCount.ToString() };
        var knitTran = Ui.Choice(s.KnitTran == 2 ? 1 : 0, "1: ถักปกติ (Single pass)", "2: ขอบ / ทำซ้ำ 30,000 รอบ");
        var fourWay = Ui.Choice(s.ThreeFourWay == 2 ? 1 : 0, "3 ทาง (9 แถวขอบ)", "4 ทาง (12 แถวขอบ)");
        var slv = new CheckBox { Content = "เปิด SLV (Mode 3)", IsChecked = s.SlvEnabled };
        var slvValue = new TextBox { Text = s.SlvValue.ToString(), Width = 74, Margin = new Thickness(10, 0, 0, 0) };
        var width = new TextBox { Text = editor.Width.ToString() };
        var height = new TextBox { Text = editor.Height.ToString() };

        var note = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 11.5,
            Margin = new Thickness(10, 8),
        };
        var noteBorder = new Border
        {
            BorderBrush = AppTheme.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(0, 0, 0, 4),
            Child = note,
        };

        void UpdateModeNote()
        {
            int currentMode = mode.SelectedIndex + 1;
            bool changed = currentMode != initialMode;

            string explanation = editor.Doc.RawRows
                ? "ไฟล์นี้เปิดแบบ \"แถวเครื่อง\": 1 แถวที่เห็น = 1 แถวที่เครื่องถัก บันทึกตามที่วาดตรงๆ ทุกโหมด\n" +
                  "• ตาราง Feeder (F3) ไม่ถูกใช้คำนวณ และไม่มีสีใดกลายเป็น MISS\n" +
                  "• ความสูง = จำนวนแถวที่เครื่องถักจริง"
                : currentMode switch
                {
                    1 => "Mode 1 (Jacquard): แต่ละแถวที่วาดจะขยายเป็น 1 แถวต่อ Feeder ตามตาราง Feeder (F3)\n" +
                         "• สีที่ไม่มีบิตในตาราง Feeder จะกลายเป็น MISS ทั้งหมด\n" +
                         $"• ความสูงในเครื่อง = แถวที่วาด × จำนวน Feeder ({feeders.Text} แถวต่อรอบ)",
                    2 => "Mode 2 (Direct): 1 แถวที่วาด = 1 แถวของเครื่องโดยตรง (ไม่ขยายตาม Feeder)\n" +
                         "• ลายหน้าผ้าและแถว TUCK สลับตรงตามที่วาดในกระดาน",
                    _ => "Mode 3 (SLV / พิเศษ): 1 แถวที่วาด = 1 แถวของเครื่อง รองรับฟังก์ชัน SLV และคำสั่งวนซ้ำ",
                };

            if (changed)
            {
                note.Text = $"คำเตือน: โหมดเปลี่ยนจาก Mode {initialMode} → Mode {currentMode}! ความหมายของแถวในไฟล์จะเปลี่ยนไป\n\n{explanation}";
                note.Foreground = AppTheme.Warning;
                noteBorder.Background = AppTheme.WarningSoft;
            }
            else
            {
                note.Text = explanation;
                note.Foreground = AppTheme.TextSecondary;
                noteBorder.Background = AppTheme.Bar;
            }
        }

        mode.SelectionChanged += (_, _) => UpdateModeNote();
        feeders.TextChanged += (_, _) => UpdateModeNote();
        UpdateModeNote();

        preset.SelectionChanged += (_, _) =>
        {
            if (preset.SelectedIndex <= 0) return;
            var p = MachinePreset.All[preset.SelectedIndex - 1];
            mode.SelectedIndex = p.Mode - 1;
            gaugeBox.Text = p.Gauge.ToString();
            needlesBox.Text = p.Needles.ToString();
            feeders.Text = p.FeederCount.ToString();
            fourWay.SelectedIndex = p.ThreeFourWay == 2 ? 1 : 0;
            slv.IsChecked = p.SlvEnabled;
            slvValue.Text = p.SlvValue.ToString();
            UpdateModeNote();
        };

        var patternGroup = Ui.Group("ข้อมูลลาย (Pattern)", Ui.Form(
            ("ชื่อลายในเครื่อง (≤ 11 ตัว):", name),
            ("ความกว้างลาย (เข็ม):", width),
            ("ความสูงลาย (แถว):", height)));

        var machineGroup = Ui.Group("การตั้งค่าเครื่องทอ (Knitting Machine Settings)", Ui.Form(
            ("ค่าสำเร็จรูป:", preset),
            ("โหมดคอมไพล์:", mode),
            ("Gauge (G):", gaugeHost),
            ("จำนวนเข็ม (Needles):", needlesHost),
            ("จำนวน Feeder (1..24):", feeders),
            ("Knit Tran:", knitTran),
            ("กลุ่ม Feeder ขอบ:", fourWay),
            ("SLV:", new StackPanel { Orientation = Orientation.Horizontal, Children = { slv, slvValue } })));

        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                patternGroup,
                machineGroup,
                noteBorder,
                Ui.ButtonsAsync(this, async () =>
                {
                    var (okG, g) = await Ui.ReadIntAsync(this, gaugeBox.Text, 0, 99, "Gauge");
                    if (!okG) return false;
                    var (okN, n) = await Ui.ReadIntAsync(this, needlesBox.Text, 0, 65535, "จำนวนเข็ม");
                    if (!okN) return false;
                    var (okF, f) = await Ui.ReadIntAsync(this, feeders.Text, 1, 24, "จำนวน Feeder");
                    if (!okF) return false;
                    var (okSv, sv) = await Ui.ReadIntAsync(this, slvValue.Text, 0, 65535, "ค่า SLV");
                    if (!okSv) return false;
                    var (okW, w) = await Ui.ReadIntAsync(this, width.Text, 1, MdCodec.MaxWidth, "ความกว้าง");
                    if (!okW) return false;
                    var (okH, h) = await Ui.ReadIntAsync(this, height.Text, 1, MdCodec.MaxHeight, "ความสูง");
                    if (!okH) return false;

                    string pn = (name.Text ?? "").Trim();
                    if (pn.Length == 0) pn = "PATTERN.MD";
                    if (pn.Any(c => c > 0x7e || c < 0x20))
                    {
                        await Msg.ShowAsync(this, "ชื่อลายต้องเป็นตัวอักษรภาษาอังกฤษ/ตัวเลขเท่านั้น (เครื่องอ่านภาษาไทยไม่ได้)", "ค่าไม่ถูกต้อง");
                        return false;
                    }
                    if (pn != s.PatternName) editor.HeaderNameExplicit = true;
                    int newMode = mode.SelectedIndex + 1, newKnitTran = knitTran.SelectedIndex + 1, newFourWay = fourWay.SelectedIndex + 1;
                    bool newSlv = slv.IsChecked == true;
                    editor.ChangeSettings(st =>
                    {
                        st.PatternName = pn;
                        st.Mode = newMode;
                        st.Gauge = g;
                        st.Needles = n;
                        if (st.FeederCount != f) st.HeaderCField = 0;
                        st.FeederCount = f;
                        st.KnitTran = newKnitTran;
                        st.ThreeFourWay = newFourWay;
                        st.SlvEnabled = newSlv;
                        st.SlvValue = sv;
                    }, w, h);
                    return true;
                }),
            },
        };
    }
}

/// <summary>Feeder × yarn KNIT / TUCK matrix. Bits follow the header c_table, so column i is bit i.</summary>
public sealed class FeederWindow : Window
{
    public FeederWindow(Editor editor)
    {
        var s = editor.Doc.Settings;
        int feeders = Math.Clamp(s.FeederCount, 1, MdSettings.MaxFeeders);
        Ui.Dialog(this, "ตาราง Feeder KNIT / TUCK", 520);

        var knit = (uint[])s.KnitMasks.Clone();
        var tuck = (uint[])s.TuckMasks.Clone();
        var cTable = s.CTable ?? MdCodec.DefaultCTable();
        int bits = 0;
        while (bits < 8 && bits < cTable.Length && cTable[bits] != 0xff) bits++;
        if (bits == 0) bits = 7;

        var grid = new Grid { Margin = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Left };
        for (int c = 0; c <= bits; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(c == 0 ? 44 : 46) });
        for (int r = 0; r <= feeders; r++) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26) });

        for (int b = 0; b < bits; b++)
        {
            byte code = cTable[b] != 0xff ? MdCodec.RecolorTable[cTable[b]] : (byte)0;
            bool mapped = cTable[b] != 0 && code < 16;
            var head = new Border
            {
                Background = mapped ? Ui.CodeBrush(code) : AppTheme.Control,
                Margin = new Thickness(1),
                BorderBrush = AppTheme.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Child = new TextBlock
                {
                    Text = mapped ? Palette.Codes[code].Short : $"b{b}",
                    Foreground = Brushes.White,
                    FontWeight = FontWeight.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            ToolTip.SetTip(head, mapped ? $"บิต {b} = สีรหัส {code} ({Palette.Codes[code].Name})" : $"บิต {b} — ไฟล์นี้ไม่ได้กำหนดสีให้บิตนี้ใน c_table");
            Grid.SetColumn(head, b + 1);
            grid.Children.Add(head);
        }

        for (int f = 0; f < feeders; f++)
        {
            var label = new TextBlock
            {
                Text = $"F{f + 1}",
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0),
            };
            Grid.SetRow(label, f + 1);
            grid.Children.Add(label);
            for (int b = 0; b < bits; b++)
            {
                int ff = f;
                uint bit = 1u << b;
                var btn = new Button
                {
                    Margin = new Thickness(1),
                    Padding = new Thickness(0),
                    MinHeight = 22,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    FontWeight = FontWeight.Bold,
                };
                void Show()
                {
                    bool k = (knit[ff] & bit) != 0, t = (tuck[ff] & bit) != 0;
                    btn.Content = k ? "K" : t ? "T" : "·";
                    btn.Background = k ? AppTheme.SuccessSoft : t ? AppTheme.WarningSoft : AppTheme.Input;
                    btn.Foreground = k ? AppTheme.Success : t ? AppTheme.Warning : AppTheme.TextMuted;
                    btn.BorderBrush = k ? AppTheme.Success : t ? AppTheme.Warning : AppTheme.Border;
                    ToolTip.SetTip(btn, $"Feeder {ff + 1}, บิต {b}: {(k ? "KNIT (ถัก)" : t ? "TUCK (คล้อง)" : "MISS (ลอย)")} — คลิกเพื่อสลับ K → T → ·");
                }
                btn.Click += (_, _) =>
                {
                    if ((knit[ff] & bit) != 0) { knit[ff] &= ~bit; tuck[ff] |= bit; }
                    else if ((tuck[ff] & bit) != 0) tuck[ff] &= ~bit;
                    else knit[ff] |= bit;
                    Show();
                };
                Show();
                Grid.SetRow(btn, f + 1);
                Grid.SetColumn(btn, b + 1);
                grid.Children.Add(btn);
            }
        }

        var quick = new Button
        {
            Content = "ตั้งแบบ Jacquard มาตรฐาน (F แต่ละตัวถักสีของตัวเอง)",
            Margin = new Thickness(4, 6, 4, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        quick.Click += (_, _) =>
        {
            for (int f = 0; f < feeders; f++) { knit[f] = 1u << (f % bits); tuck[f] = 0; }
            editor.ChangeSettings(st => { st.KnitMasks = knit; st.TuckMasks = tuck; });
            Close(true);
        };

        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(4, 0, 4, 6),
                    Text = editor.Doc.RawRows
                        ? "ไฟล์นี้เปิดแบบแถวเครื่อง ค่าในตารางจะถูกเก็บลงไฟล์ แต่ไม่ใช้คำนวณแถว (แถวถูกบันทึกตามที่วาด)"
                        : "K = ถัก (KNIT), T = คล้อง (TUCK), · = ลอยเข็ม (MISS) — ทุกแถวที่วาดจะถักครั้งละ 1 Feeder ตามตารางนี้",
                },
                new ScrollViewer { Content = grid, MaxHeight = 520, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                quick,
                Ui.Buttons(this, () =>
                {
                    editor.ChangeSettings(st => { st.KnitMasks = knit; st.TuckMasks = tuck; });
                    return true;
                }),
            },
        };
    }
}
