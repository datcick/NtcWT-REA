using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NtcWT.Core;

namespace NtcWT.App;

/// <summary>Small helpers to lay out classic dialog windows in code.</summary>
static class Ui
{
    public static Window Dialog(Window w, string title, double width)
    {
        w.Title = title;
        w.Width = width;
        w.SizeToContent = SizeToContent.Height;
        w.ResizeMode = ResizeMode.NoResize;
        w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        w.ShowInTaskbar = false;
        w.Style = (Style)Application.Current.FindResource("ClassicWindow");
        return w;
    }

    public static Grid Form(params (string Label, UIElement Field)[] rows)
    {
        var g = new Grid { Margin = new Thickness(4) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < rows.Length; i++)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock { Text = rows[i].Label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 10, 3) };
            Grid.SetRow(l, i);
            g.Children.Add(l);
            if (rows[i].Field is FrameworkElement f) f.Margin = new Thickness(0, 3, 0, 3);
            Grid.SetRow(rows[i].Field, i);
            Grid.SetColumn(rows[i].Field, 1);
            g.Children.Add(rows[i].Field);
        }
        return g;
    }

    public static StackPanel Buttons(Window w, Func<bool> onOk, string okText = "ตกลง")
    {
        var ok = new Button { Content = okText, Width = 90, IsDefault = true, Margin = new Thickness(0, 0, 6, 0) };
        var cancel = new Button { Content = "ยกเลิก", Width = 90, IsCancel = true };
        ok.Click += (_, _) => { if (onOk()) w.DialogResult = true; };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8), Children = { ok, cancel },
        };
    }

    public static ComboBox Editable(int value, params int[] options)
    {
        var c = new ComboBox { IsEditable = true, Text = value.ToString() };
        foreach (int o in options) c.Items.Add(o.ToString());
        c.Text = value.ToString();
        return c;
    }

    public static ComboBox Choice(int selected, params string[] items)
    {
        var c = new ComboBox();
        foreach (var i in items) c.Items.Add(i);
        c.SelectedIndex = Math.Clamp(selected, 0, items.Length - 1);
        return c;
    }

    public static bool ReadInt(string text, int min, int max, string what, out int value)
    {
        if (int.TryParse(text.Trim(), out value) && value >= min && value <= max) return true;
        MessageBox.Show($"{what} ต้องเป็นตัวเลข {min:N0}..{max:N0}", "ค่าไม่ถูกต้อง", MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
    }

    public static Brush CodeBrush(byte code)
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
        Ui.Dialog(this, title, 300);
        var tw = new TextBox { Text = width.ToString() };
        var th = new TextBox { Text = height.ToString() };
        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                Ui.Form(("ความกว้าง (เข็ม):", tw), ("ความสูง (แถว):", th)),
                Ui.Buttons(this, () =>
                {
                    if (!Ui.ReadInt(tw.Text, 1, 16384, "ความกว้าง", out int w) || !Ui.ReadInt(th.Text, 1, 65535, "ความสูง", out int h)) return false;
                    W = w; H = h;
                    return true;
                }),
            },
        };
        Loaded += (_, _) => { tw.Focus(); tw.SelectAll(); };
    }
}

public sealed class ListDialog : Window
{
    public int SelectedIndex { get; private set; }

    public ListDialog(string title, string prompt, IEnumerable<string> items)
    {
        Ui.Dialog(this, title, 380);
        var list = new ListBox { Height = 140, Margin = new Thickness(0, 4, 0, 0) };
        foreach (var i in items) list.Items.Add(i);
        list.SelectedIndex = 0;
        list.MouseDoubleClick += (_, _) => { SelectedIndex = list.SelectedIndex; DialogResult = true; };
        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                new TextBlock { Text = prompt }, list,
                Ui.Buttons(this, () => { SelectedIndex = list.SelectedIndex; return SelectedIndex >= 0; }, "เปิด"),
            },
        };
    }
}

/// <summary>Machine parameters, laid out like NtcMach's MacChild settings window.</summary>
public sealed class MachineWindow : Window
{
    public MachineWindow(Editor editor)
    {
        Ui.Dialog(this, "ตั้งค่าเครื่องทอ", 460);
        var s = editor.Doc.Settings;

        var preset = new ComboBox();
        preset.Items.Add("— เลือกค่าสำเร็จรูป —");
        foreach (var p in MachinePreset.All) preset.Items.Add(p.Label);
        preset.SelectedIndex = 0;

        var name = new TextBox { Text = s.PatternName, MaxLength = 11, CharacterCasing = CharacterCasing.Upper };
        var mode = Ui.Choice(s.Mode - 1, "Mode 1 — Feeder / Tuck mask (Jacquard)", "Mode 2 — Direct (แถวตามที่วาด)", "Mode 3 — SLV");
        var gauge = Ui.Editable(s.Gauge, 14, 16, 18, 20, 22, 24, 28);
        var needles = Ui.Editable(s.Needles, 1480, 1656, 1872, 1920, 2640);
        var feeders = new TextBox { Text = s.FeederCount.ToString() };
        var knitTran = Ui.Choice(s.KnitTran == 2 ? 1 : 0, "1: ถักปกติ (Single pass)", "2: ขอบ / ทำซ้ำ 30,000 รอบ");
        var fourWay = Ui.Choice(s.ThreeFourWay == 2 ? 1 : 0, "3 ทาง (9 แถวขอบ)", "4 ทาง (12 แถวขอบ)");
        var slv = new CheckBox { Content = "เปิด SLV (Mode 3)", IsChecked = s.SlvEnabled };
        var slvValue = new TextBox { Text = s.SlvValue.ToString(), Width = 70, Margin = new Thickness(10, 0, 0, 0) };
        var width = new TextBox { Text = editor.Width.ToString() };
        var height = new TextBox { Text = editor.Height.ToString() };

        preset.SelectionChanged += (_, _) =>
        {
            if (preset.SelectedIndex <= 0) return;
            var p = MachinePreset.All[preset.SelectedIndex - 1];
            mode.SelectedIndex = p.Mode - 1;
            gauge.Text = p.Gauge.ToString();
            needles.Text = p.Needles.ToString();
            feeders.Text = p.FeederCount.ToString();
            fourWay.SelectedIndex = p.ThreeFourWay == 2 ? 1 : 0;
            slv.IsChecked = p.SlvEnabled;
            slvValue.Text = p.SlvValue.ToString();
        };

        var note = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, FontSize = 11, Margin = new Thickness(4, 6, 4, 0),
            Text = editor.Doc.RawRows
                ? "ไฟล์นี้เปิดแบบแถวเครื่อง: ความสูง = จำนวนแถวที่เครื่องถักจริง"
                : "Mode 1: แต่ละแถวที่วาดจะถูกขยายเป็น 1 แถวต่อ Feeder ตามตาราง KNIT/TUCK (F3)",
        };

        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                Ui.Form(
                    ("ค่าสำเร็จรูป:", preset),
                    ("ชื่อลาย (≤ 11 ตัว):", name),
                    ("โหมดคอมไพล์:", mode),
                    ("Gauge (G):", gauge),
                    ("จำนวนเข็ม (Needles):", needles),
                    ("จำนวน Feeder (1..24):", feeders),
                    ("Knit Tran:", knitTran),
                    ("กลุ่ม Feeder ขอบ:", fourWay),
                    ("SLV:", new StackPanel { Orientation = Orientation.Horizontal, Children = { slv, slvValue } }),
                    ("ความกว้างลาย (เข็ม):", width),
                    ("ความสูงลาย (แถว):", height)),
                note,
                Ui.Buttons(this, () =>
                {
                    if (!Ui.ReadInt(gauge.Text, 0, 99, "Gauge", out int g) ||
                        !Ui.ReadInt(needles.Text, 0, 65535, "จำนวนเข็ม", out int n) ||
                        !Ui.ReadInt(feeders.Text, 1, 24, "จำนวน Feeder", out int f) ||
                        !Ui.ReadInt(slvValue.Text, 0, 65535, "ค่า SLV", out int sv) ||
                        !Ui.ReadInt(width.Text, 1, 16384, "ความกว้าง", out int w) ||
                        !Ui.ReadInt(height.Text, 1, 65535, "ความสูง", out int h)) return false;
                    string pn = name.Text.Trim();
                    if (pn.Length == 0) pn = "PATTERN.MD";
                    if (pn.Any(c => c > 0x7e || c < 0x20))
                    {
                        MessageBox.Show(this, "ชื่อลายต้องเป็นตัวอักษรภาษาอังกฤษ/ตัวเลขเท่านั้น (เครื่องอ่านภาษาไทยไม่ได้)", "ค่าไม่ถูกต้อง");
                        return false;
                    }
                    s.PatternName = pn;
                    s.Mode = mode.SelectedIndex + 1;
                    s.Gauge = g;
                    s.Needles = n;
                    if (s.FeederCount != f) s.HeaderCField = 0;
                    s.FeederCount = f;
                    s.KnitTran = knitTran.SelectedIndex + 1;
                    s.ThreeFourWay = fourWay.SelectedIndex + 1;
                    s.SlvEnabled = slv.IsChecked == true;
                    s.SlvValue = sv;
                    if (w != editor.Width || h != editor.Height) editor.Resize(w, h);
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
            // A zero entry (files saved without a c_table) maps to no yarn: label it by bit number instead of "C0".
            bool mapped = cTable[b] != 0 && code < 16;
            var head = new Border
            {
                Background = mapped ? Ui.CodeBrush(code) : Brushes.DimGray, Margin = new Thickness(1), BorderBrush = Brushes.Black, BorderThickness = new Thickness(1),
                ToolTip = mapped ? $"บิต {b} = สีรหัส {code} ({Palette.Codes[code].Name})" : $"บิต {b} — ไฟล์นี้ไม่ได้กำหนดสีให้บิตนี้ใน c_table",
                Child = new TextBlock { Text = mapped ? Palette.Codes[code].Short : $"b{b}", Foreground = Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            Grid.SetColumn(head, b + 1);
            grid.Children.Add(head);
        }

        for (int f = 0; f < feeders; f++)
        {
            var label = new TextBlock { Text = $"F{f + 1}", FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            Grid.SetRow(label, f + 1);
            grid.Children.Add(label);
            for (int b = 0; b < bits; b++)
            {
                int ff = f;
                uint bit = 1u << b;
                var btn = new Button { Margin = new Thickness(1), Padding = new Thickness(0), FontWeight = FontWeights.Bold };
                void Show()
                {
                    bool k = (knit[ff] & bit) != 0, t = (tuck[ff] & bit) != 0;
                    btn.Content = k ? "K" : t ? "T" : "·";
                    btn.Background = k ? new SolidColorBrush(Color.FromRgb(0x9B, 0xE0, 0x9B)) : t ? new SolidColorBrush(Color.FromRgb(0xF5, 0xD7, 0x7A)) : Brushes.Gainsboro;
                    btn.ToolTip = $"Feeder {ff + 1}, บิต {b}: {(k ? "KNIT (ถัก)" : t ? "TUCK (คล้อง)" : "MISS (ลอย)")} — คลิกเพื่อสลับ K → T → ·";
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

        var quick = new Button { Content = "ตั้งแบบ Jacquard มาตรฐาน (F แต่ละตัวถักสีของตัวเอง)", Margin = new Thickness(4, 6, 4, 0), HorizontalAlignment = HorizontalAlignment.Left };
        quick.Click += (_, _) =>
        {
            for (int f = 0; f < feeders; f++) { knit[f] = 1u << (f % bits); tuck[f] = 0; }
            s.KnitMasks = knit; s.TuckMasks = tuck;
            DialogResult = true;
        };

        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 0, 4, 6),
                    Text = editor.Doc.RawRows
                        ? "ไฟล์นี้เปิดแบบแถวเครื่อง ค่าในตารางจะถูกเก็บลงไฟล์ แต่ไม่ใช้คำนวณแถว (แถวถูกบันทึกตามที่วาด)"
                        : "K = ถัก (KNIT), T = คล้อง (TUCK), · = ลอยเข็ม (MISS) — ทุกแถวที่วาดจะถักครั้งละ 1 Feeder ตามตารางนี้",
                },
                new ScrollViewer { Content = grid, MaxHeight = 520, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                quick,
                Ui.Buttons(this, () =>
                {
                    s.KnitMasks = knit;
                    s.TuckMasks = tuck;
                    return true;
                }),
            },
        };
    }
}
