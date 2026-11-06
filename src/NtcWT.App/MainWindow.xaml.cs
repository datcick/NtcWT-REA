using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using NtcWT.Core;
using ValidationResult = NtcWT.Core.ValidationResult;

namespace NtcWT.App;

public partial class MainWindow : Window
{
    const int AutoCompileMaxCells = 400_000;

    readonly Editor editor = new();
    readonly PatternCanvas canvas;
    readonly PreviewPane preview = new();
    readonly RulerControl topRuler;
    readonly RulerControl leftRuler;

    CompiledPattern? compiled;
    string? compileError;

    static readonly (Tool Tool, string Icon, string Name, string Key, string FullName)[] Tools =
    [
        (Tool.Pencil, "pencil", "ดินสอ", "B", "ดินสอ"),
        (Tool.Eraser, "eraser", "ยางลบ", "E", "ยางลบ"),
        (Tool.Dither, "dither", "Dither", "D", "Dither"),
        (Tool.Fill, "fill", "เทสี", "G", "เทสี"),
        (Tool.Replace, "fill", "เทสีทั้งผืน", "A", "เทสีทั้งผืน"),
        (Tool.Line, "line", "เส้นตรง", "L", "เส้นตรง"),
        (Tool.Rect, "rect", "สี่เหลี่ยม", "R", "สี่เหลี่ยม"),
        (Tool.RectFill, "rect-fill", "สี่เหลี่ยมทึบ", "Shift+R", "สี่เหลี่ยมทึบ"),
        (Tool.Ellipse, "ellipse", "วงรี", "O", "วงรี"),
        (Tool.EllipseFill, "ellipse-fill", "วงรีทึบ", "Shift+O", "วงรีทึบ"),
        (Tool.Diamond, "diamond", "ข้าวหลาม", "K", "ข้าวหลามตัด"),
        (Tool.Select, "select", "เลือก", "M", "เลือกบล็อก"),
        (Tool.Picker, "picker", "ดูดสี", "I", "ดูดสี"),
        (Tool.Pan, "pan", "เลื่อนจอ", "H / Space", "เลื่อนจอ"),
    ];

    /// <summary>
    /// Buttons of the tool strip. Variants of one tool share a button (outline/filled shape, fill area/whole board);
    /// the options bar switches between them and the button shows the last one used. Gap starts a new group.
    /// </summary>
    static readonly (string Name, string Keys, Tool[] Variants, bool Gap)[] ToolGroups =
    [
        ("ดินสอ", "B", [Tool.Pencil], false),
        ("ยางลบ", "E", [Tool.Eraser], false),
        ("Dither", "D", [Tool.Dither], false),
        ("เทสี / ลวดลาย", "G • A = ทั้งผืน", [Tool.Fill, Tool.Replace], false),
        ("เส้นตรง", "L", [Tool.Line], true),
        ("สี่เหลี่ยม", "R • Shift+R = ทึบ", [Tool.Rect, Tool.RectFill], false),
        ("วงรี", "O • Shift+O = ทึบ", [Tool.Ellipse, Tool.EllipseFill], false),
        ("ข้าวหลามตัด", "K", [Tool.Diamond], false),
        ("เลือกบล็อก", "M", [Tool.Select], true),
        ("ดูดสี", "I", [Tool.Picker], false),
        ("เลื่อนจอ", "H / Space", [Tool.Pan], false),
    ];

    static string IconOf(Tool t) => Tools.First(x => x.Tool == t).Icon;

    const string PlaceHint = "คลิกจุดแรก → เลื่อน/ซูมได้อิสระ (ล้อเมาส์, Space+ลาก, ลูกศร, ชี้ขอบจอ) → คลิกจุดที่สอง • Shift = จัตุรัส/แนวตรง • Esc/คลิกขวา = ยกเลิก";

    static string ToolHint(Tool t) => t switch
    {
        Tool.Pencil => "ดินสอ: คลิกค้างแล้วลากเพื่อวาด • [ ] เปลี่ยนขนาดแปรง • คลิกขวา = ดูดสีเป็นสีลบ",
        Tool.Eraser => "ยางลบ: ลากเพื่อลบเป็นสีลบ (ปกติ MISS) • [ ] เปลี่ยนขนาดแปรง",
        Tool.Dither => "Dither: ลากเพื่อวาดสลับเข็มตามลาย Dither ที่เลือกในแถบด้านบน • [ ] เปลี่ยนขนาดแปรง",
        Tool.Fill => "เทสี: คลิกพื้นที่เพื่อเทสีวาดหรือลวดลาย (เลือกที่แถบด้านบน) เฉพาะพื้นที่สีเดียวกันที่ติดกัน",
        Tool.Replace => "เทสีทั้งผืน: คลิกสีใดก็ได้ ทุกจุดที่เป็นสีนั้นทั้งผืนจะเปลี่ยนเป็นสีวาดหรือลวดลาย",
        Tool.Picker => "ดูดสี: คลิกเพื่อใช้สีนั้นเป็นสีวาด แล้วกลับไปใช้เครื่องมือเดิมทันที (คลิกขวาบนกระดานด้วยเครื่องมือใดก็ได้ = ดูดเป็นสีลบ)",
        Tool.Pan => "เลื่อนจอ: ลากเพื่อเลื่อน (ใช้ Space ค้างหรือปุ่มกลางเมาส์ได้ในทุกเครื่องมือ)",
        Tool.Select => "เลือกบล็อก: " + PlaceHint + " • ลากจุดที่มุม/ขอบกรอบ = ย่อ-ขยาย • Ctrl+A เลือกทั้งผืน",
        _ => $"{ToolNames.Name(t)}: " + PlaceHint,
    };

    readonly Dictionary<Tool, RadioButton> toolButtons = [];
    readonly List<RadioButton> brushButtons = [];
    readonly List<Border> colorChips = [];
    static readonly int[] BrushSizes = [1, 3, 5, 7];

    public MainWindow()
    {
        InitializeComponent();

        canvas = new PatternCanvas(editor);
        CanvasHost.Child = canvas;

        topRuler = new RulerControl(canvas, RulerOrientation.Horizontal);
        leftRuler = new RulerControl(canvas, RulerOrientation.Vertical);
        TopRulerHost.Child = topRuler;
        LeftRulerHost.Child = leftRuler;
        canvas.ViewChanged += () =>
        {
            topRuler.InvalidateVisual();
            leftRuler.InvalidateVisual();
            UpdateZoomUi();
        };
        ZoomSlider.ValueChanged += (_, e) =>
        {
            if (syncingZoom) return;
            // The slider walks the zoom steps (1/16 … 40 px per stitch), so it reaches the zoomed-out views too.
            canvas.SetZoom(PatternCanvas.ZoomLevels[(int)Math.Round(e.NewValue)]);
            UpdateZoomUi();
        };

        PreviewHost.Child = preview;
        preview.SizeChanged += (_, _) => RefreshPreview();

        BuildToolButtons();
        BuildBrushButtons();
        BuildColorStrip();
        BuildTileStrip();
        ShowToolOptions(editor.Tool);
        RestoreLayout();
        if (ScreenshotPath != null) PrepareScreenshotWindow();
        // The pattern strip scrolls sideways with the mouse wheel (its scroll bar is hidden to fit the bar).
        TileScroll.PreviewMouseWheel += (_, e) =>
        {
            TileScroll.ScrollToHorizontalOffset(TileScroll.HorizontalOffset - e.Delta / 3.0);
            e.Handled = true;
        };

        editor.Changed += () => { compiled = null; Refresh(); };
        canvas.CursorMoved += (x, y) => StatusCoord.Text = $"X {x} · Y {y}";
        canvas.Message += Say;
        canvas.ColorsPicked += () =>
        {
            byte picked = editor.ActiveCode, pickedErase = editor.EraseCode;
            UpdateSwatches(); // swaps out colours Mode 1 can't knit
            if (editor.ActiveCode != picked || editor.EraseCode != pickedErase)
                Say($"สีที่ดูดมา (รหัส {(editor.ActiveCode != picked ? picked : pickedErase)}) ใช้ใน Mode 1 ไม่ได้ เครื่องจะถักเป็น MISS — " +
                    $"ใช้สีวาด {editor.ActiveCode} / สีลบ {editor.EraseCode} แทน");

            // One pick with the eyedropper tool, then straight back to the tool that was drawing.
            if (editor.Tool == Tool.Picker)
            {
                string pickMessage = StatusMessage.Text;
                SelectTool(toolBeforePicker);
                Say($"{pickMessage} • กลับไปใช้{Tools.First(t => t.Tool == toolBeforePicker).Name}");
            }
        };
        SwatchFg.MouseLeftButtonDown += (_, _) => SwapColors();
        SwatchBg.MouseLeftButtonDown += (_, _) => SwapColors();

        // Tabs and the session on disk (replaces the old one-pattern autosave; see MainWindow.Tabs.cs)
        InitTabs();

        Loaded += OnLoaded;
        Closing += OnClosing;
        PreviewKeyDown += OnKey;
        PreviewTextInput += OnTextInput;
        PreviewKeyUp += (_, e) =>
        {
            if (e.Key == Key.Space) canvas.SetSpace(false);
            if (e.Key is Key.LeftShift or Key.RightShift) canvas.RefreshPlacement();
        };
    }

    // ---- window / panel layout memory and short notices --------------------------------------

    (string Name, Expander Panel)[] PanelExpanders() =>
        [("preview", PreviewPanel), ("colors", ColorsPanel), ("info", InfoPanel), ("view", ViewPanel)];

    void RestoreLayout()
    {
        var s = AppSettings.Current;
        MenuRuler.IsChecked = s.ShowRulers;
        MenuPanels.IsChecked = s.ShowPanels;
        foreach (var (name, panel) in PanelExpanders())
            if (s.Panels.TryGetValue(name, out bool open)) panel.IsExpanded = open;

        if (s.WindowLeft is double l && s.WindowTop is double t && s.WindowWidth is double w && s.WindowHeight is double h &&
            w >= MinWidth && h >= MinHeight)
        {
            // Only where the title bar is still on a screen (a second monitor may have been unplugged since).
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (screen.Contains(new Point(l + 40, t + 10)) && screen.Contains(new Point(l + w - 40, t + 10)))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = l; Top = t; Width = w; Height = h;
            }
        }
        if (s.WindowMaximized) WindowState = WindowState.Maximized;
    }

    void SaveLayout()
    {
        var s = AppSettings.Current;
        var r = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        if (!r.IsEmpty && r.Width > 0)
        {
            s.WindowLeft = r.Left; s.WindowTop = r.Top; s.WindowWidth = r.Width; s.WindowHeight = r.Height;
        }
        s.WindowMaximized = WindowState == WindowState.Maximized;
        s.ShowPanels = MenuPanels.IsChecked;
        s.ShowRulers = MenuRuler.IsChecked;
        foreach (var (name, panel) in PanelExpanders()) s.Panels[name] = panel.IsExpanded;
        s.Save();
    }

    int toastGeneration;

    /// <summary>A short notice over the board that fades out by itself (the status bar keeps the full message).</summary>
    void ShowToast(string text, bool ok = true)
    {
        int gen = ++toastGeneration;
        ToastText.Text = text;
        ToastText.Foreground = Theme.Text;
        ToastIcon.Content = Icons.Make(ok ? "saved" : "unsaved", 15);
        ToastIcon.Foreground = ok ? Theme.Success : Theme.Warning;
        Toast.Visibility = Visibility.Visible;
        var fade = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(150)));
        fade.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(2600)));
        fade.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(3100)));
        fade.Completed += (_, _) => { if (gen == toastGeneration) Toast.Visibility = Visibility.Collapsed; };
        Toast.BeginAnimation(OpacityProperty, fade);
    }

    bool syncingZoom;

    void UpdateZoomUi()
    {
        syncingZoom = true;
        ZoomSlider.Maximum = PatternCanvas.ZoomLevels.Length - 1;
        ZoomSlider.Value = canvas.ZoomIndex;
        syncingZoom = false;
        double pct = canvas.Zoom * 100 / 12;
        StatusZoom.Text = pct >= 10 ? $"{pct:0}%" : $"{pct:0.#}%";
        ZoomSlider.ToolTip = $"ซูม {canvas.ZoomText} (ล้อเมาส์ หรือ + / -)";
    }

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        var args = Environment.GetCommandLineArgs();
        string ready = "พร้อมใช้งาน — คลิกซ้ายวาด • คลิกขวาดูดสีลบ • ล้อเมาส์ซูม • Space+ลาก หรือลูกศร เลื่อนจอ • F1 ดูปุ่มลัดทั้งหมด";
        // The work that was open last time (closed, crashed or power cut) comes back as tabs, without a question.
        // A screenshot run neither restores nor saves a session.
        bool restored = ScreenshotPath == null && RestoreSession();
        bool hasFileArg = args.Length > 1 && File.Exists(args[1]);
        if (!restored) LoadInitialSample();
        if (hasFileArg) OpenPath(args[1]); // a file double-clicked in Explorer: its own tab (or the tab it is already in)

        if (restored && !hasFileArg) ApplyView(ActiveDoc); else canvas.FitView();
        ApplyViewOptions();
        Refresh();
        BuildTabStrip();
        Say(restoreNote ?? ready);
        if (startedWithSample && !hasFileArg) ShowHome();
        if (ScreenshotPath != null) StartScreenshot();
    }

    bool startedWithSample;

    void LoadInitialSample()
    {
        editor.LoadSample("jacquard-3c");
        editor.Dirty = false;
        startedWithSample = true;
        ActiveDoc.Pristine = true;
    }

    // ---- home screen ---------------------------------------------------------------------

    HomeScreen? home;

    void ShowHome()
    {
        if (home == null)
        {
            home = new HomeScreen();
            home.NewPattern += () => OnNew(null, null);
            home.OpenFile += () => OnOpen(null, null);
            home.Samples += () => OnSamples(this, new RoutedEventArgs());
            home.ImportImage += OnOpenImage; // from the start page a picture makes a new pattern (there is nothing to import into)
            home.Continue += HideHome;
            home.OpenRecent += path =>
            {
                if (!File.Exists(path))
                {
                    Msg.Show(this, $"ไม่พบไฟล์ {path}\n(ไฟล์ถูกย้าย/ลบ หรือแฟลชไดรฟ์ไม่ได้เสียบอยู่)", "เปิดไฟล์ไม่สำเร็จ",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                OpenPath(path);
            };
            HomeHost.Child = home;
            // Anything that puts a new document on the board (open, new, sample, drop, recovery) leaves the start page.
            editor.DesignReplaced += HideHome;
        }
        home.ShowRecent(AppSettings.Current.RecentFiles);
        HomeHost.Visibility = Visibility.Visible;
        Say("หน้าแรก — เลือกไฟล์ล่าสุด เปิดไฟล์ หรือเริ่มลายใหม่ • Esc = ไปที่กระดานวาด");
    }

    void HideHome()
    {
        if (HomeHost.Visibility != Visibility.Visible) return;
        HomeHost.Visibility = Visibility.Collapsed;
        canvas.Focus();
        canvas.FitView();
        Refresh();
    }

    void OnShowHome(object sender, RoutedEventArgs e) => ShowHome();

    /// <summary>Writes the session right away (after an unexpected error); true if the open work was kept.</summary>
    public bool EmergencyBackup()
    {
        if (!tabs.Any(t => TabInfo(t).Dirty)) return false;
        // The error may have left the document half-changed; whatever can be written beats losing the work.
        try { return SaveSession(); }
        catch (Exception) { return false; }
    }

    // ---- building the panels -----------------------------------------------------------

    void BuildToolButtons()
    {
        foreach (var (name, keys, variants, gap) in ToolGroups)
        {
            if (gap) ToolGrid.Children.Add(new Border { Height = 1, Width = 24, Margin = new Thickness(0, 6, 0, 6), Background = Theme.Border });
            var tip = new StackPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Inlines =
                        {
                            new Run(name) { FontWeight = FontWeights.SemiBold },
                            new Run($"   {keys}") { Foreground = Theme.TextMuted },
                        },
                    },
                    new TextBlock { Text = ToolDescription(variants[0]), Foreground = Theme.TextSecondary, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 320 },
                },
            };
            var b = new RadioButton
            {
                Content = Icons.Make(IconOf(variants[0]), 18),
                Style = (Style)FindResource("ToolButton"),
                ToolTip = tip,
                IsChecked = variants.Contains(editor.Tool),
            };
            var group = variants;
            b.Checked += (_, _) => { if (!selectingTool) SelectTool(lastVariant.GetValueOrDefault(group[0], group[0])); };
            foreach (var v in variants) toolButtons[v] = b;
            ToolGrid.Children.Add(b);
        }
    }

    /// <summary>Last variant used per tool button (keyed by the button's first variant).</summary>
    readonly Dictionary<Tool, Tool> lastVariant = [];
    bool selectingTool;

    static Tool[] GroupOf(Tool t) => ToolGroups.First(g => g.Variants.Contains(t)).Variants;

    /// <summary>The tool's hint without its leading name ("ดินสอ: ...").</summary>
    static string ToolDescription(Tool tool)
    {
        string hint = ToolHint(tool);
        return hint[(hint.IndexOf(": ", StringComparison.Ordinal) + 2)..];
    }

    void BuildBrushButtons()
    {
        foreach (int size in BrushSizes)
        {
            var b = new RadioButton
            {
                Content = $"{size}", GroupName = "brush", Style = (Style)FindResource("RaisedButton"),
                Width = 30, Padding = new Thickness(0), Margin = new Thickness(0, 0, 3, 0), IsChecked = size == 1,
                ToolTip = $"แปรง {size}×{size} เข็ม  ( [ เล็กลง • ] ใหญ่ขึ้น )",
            };
            b.Checked += (_, _) => { if (!syncingBrush) SetBrushSize(size); };
            brushButtons.Add(b);
            BrushGrid.Children.Add(b);
        }

        // Any size can be typed: Enter or leaving the box applies it, Esc puts the current size back.
        var minus = new Button { Content = "−", Width = 26, Padding = new Thickness(0), Margin = new Thickness(0, 0, 3, 0), ToolTip = "เล็กลง 1 ( [ )" };
        var plus = new Button { Content = "+", Width = 26, Padding = new Thickness(0), Margin = new Thickness(3, 0, 6, 0), ToolTip = "ใหญ่ขึ้น 1 ( ] )" };
        minus.Click += (_, _) => SetBrushSize(editor.BrushSize - 1);
        plus.Click += (_, _) => SetBrushSize(editor.BrushSize + 1);
        brushSizeBox.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsAsciiDigit);
        DataObject.AddPastingHandler(brushSizeBox, (_, e) =>
        {
            if (e.DataObject.GetData(typeof(string)) is not string s || !s.Trim().All(char.IsAsciiDigit)) e.CancelCommand();
        });
        brushSizeBox.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            if (e.Key == Key.Enter) ApplyTypedBrushSize(); else ShowBrushSize();
            canvas.Focus(); // back to drawing, so the tool keys work again
            e.Handled = true;
        };
        brushSizeBox.LostKeyboardFocus += (_, _) => ApplyTypedBrushSize();
        brushSizeBox.GotKeyboardFocus += (_, _) => brushSizeBox.SelectAll();

        BrushPanel.Children.Add(minus);
        BrushPanel.Children.Add(brushSizeBox);
        BrushPanel.Children.Add(plus);
        BrushPanel.Children.Add(new TextBlock { Text = "เข็ม", VerticalAlignment = VerticalAlignment.Center, Foreground = Theme.TextSecondary });
        ShowBrushSize();
    }

    const int MaxBrushSize = 99;
    readonly TextBox brushSizeBox = new()
    {
        Width = 42, MinHeight = 26, MaxLength = 2, TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
        ToolTip = $"พิมพ์ขนาดแปรง 1–{MaxBrushSize} เข็ม แล้วกด Enter",
    };
    bool syncingBrush;

    void SetBrushSize(int size)
    {
        size = Math.Clamp(size, 1, MaxBrushSize);
        editor.BrushSize = size;
        ShowBrushSize();
        canvas.InvalidateVisual();
        Say($"ขนาดแปรง {size}×{size} เข็ม");
    }

    /// <summary>Puts the current size in the box and lights the matching quick button (none for other sizes).</summary>
    void ShowBrushSize()
    {
        syncingBrush = true;
        for (int i = 0; i < brushButtons.Count; i++) brushButtons[i].IsChecked = BrushSizes[i] == editor.BrushSize;
        brushSizeBox.Text = editor.BrushSize.ToString(CultureInfo.InvariantCulture);
        syncingBrush = false;
    }

    void ApplyTypedBrushSize()
    {
        if (int.TryParse(brushSizeBox.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int size) && size >= 1)
        {
            if (size != editor.BrushSize || size > MaxBrushSize) SetBrushSize(size); else ShowBrushSize();
        }
        else
        {
            ShowBrushSize();
            Say($"ขนาดแปรงต้องเป็นตัวเลข 1–{MaxBrushSize}");
        }
    }

    void StepBrush(int delta) => SetBrushSize(editor.BrushSize + delta);

    /// <summary>The options bar shows only what the selected tool uses.</summary>
    void ShowToolOptions(Tool tool)
    {
        var entry = Tools.First(t => t.Tool == tool);
        static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        bool rect = tool is Tool.Rect or Tool.RectFill, ellipse = tool is Tool.Ellipse or Tool.EllipseFill;
        BrushOptions.Visibility = Show(tool is Tool.Pencil or Tool.Eraser or Tool.Dither);
        DitherOptions.Visibility = Show(tool == Tool.Dither);
        ShapeOptions.Visibility = Show(rect || ellipse);
        FillSourceOptions.Visibility = Show(tool is Tool.Fill or Tool.Replace or Tool.RectFill or Tool.EllipseFill or Tool.Diamond or Tool.Select);
        ContiguousOptions.Visibility = Show(tool is Tool.Fill or Tool.Replace);
        SelectOptions.Visibility = Show(tool == Tool.Select);
        WrapOptions.Visibility = Show(tool is not (Tool.Select or Tool.Picker or Tool.Pan));
        if (rect || ellipse)
        {
            ShapeOutline.Content = Icons.Make(rect ? "rect" : "ellipse", 15);
            ShapeFilled.Content = Icons.Make(rect ? "rect-fill" : "ellipse-fill", 15);
            ShapeOutline.IsChecked = tool is Tool.Rect or Tool.Ellipse;
            ShapeFilled.IsChecked = !ShapeOutline.IsChecked;
        }
        ChkContiguous.IsChecked = tool != Tool.Replace;
        UpdateTileBarVisibility();
        OptionsToolIcon.Content = Icons.Make(entry.Icon, 18);
        OptionsToolName.Text = entry.FullName;
        OptionsToolName.ToolTip = ToolDescription(tool);
    }

    void OnShapeStyle(object sender, RoutedEventArgs e)
    {
        bool filled = ShapeFilled.IsChecked == true;
        SelectTool(editor.Tool is Tool.Rect or Tool.RectFill
            ? filled ? Tool.RectFill : Tool.Rect
            : filled ? Tool.EllipseFill : Tool.Ellipse);
    }

    void OnContiguousChanged(object sender, RoutedEventArgs e) => SelectTool(ChkContiguous.IsChecked == true ? Tool.Fill : Tool.Replace);

    // ---- fill patterns ----------------------------------------------------------------------

    readonly PatternTileLibrary tileLibrary = new(PatternTileLibrary.DefaultPath);
    int selectedTile = -1;
    bool fillWithTile;
    readonly List<Border> tileChips = [];

    void OnFillSource(object sender, RoutedEventArgs e)
    {
        fillWithTile = FillWithTile.IsChecked == true;
        if (fillWithTile && selectedTile < 0)
        {
            if (tileLibrary.Tiles.Count > 0) selectedTile = 0;
            else
            {
                fillWithTile = false;
                Say("ยังไม่มีลวดลาย — ใช้เครื่องมือเลือกบล็อก (M) ลากเลือกพื้นที่บนกระดาน แล้วกด + ที่แถบลวดลาย");
            }
        }
        ApplyFillSource();
    }

    /// <summary>
    /// The pattern strip belongs to the fill tool (user request: other tools stay uncluttered). Filled shapes and the
    /// select tool show it only while "เติมด้วย: ลวดลาย" is chosen, so a pattern can still be picked for them.
    /// </summary>
    void UpdateTileBarVisibility()
    {
        bool fillTool = editor.Tool is Tool.Fill or Tool.Replace;
        bool usesPattern = fillWithTile && editor.Tool is Tool.RectFill or Tool.EllipseFill or Tool.Diamond or Tool.Select;
        TileBar.Visibility = fillTool || usesPattern ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Hands the chosen source to the editor and shows it on the options bar and the strip.</summary>
    void ApplyFillSource()
    {
        UpdateTileBarVisibility();
        if (selectedTile >= tileLibrary.Tiles.Count) selectedTile = tileLibrary.Tiles.Count - 1;
        if (selectedTile < 0) fillWithTile = false;
        editor.FillTile = fillWithTile ? tileLibrary.Tiles[selectedTile] : null;
        FillWithTile.IsChecked = fillWithTile;
        FillWithColor.IsChecked = !fillWithTile;
        for (int i = 0; i < tileChips.Count; i++)
        {
            bool on = i == selectedTile;
            tileChips[i].BorderBrush = on && fillWithTile ? Theme.Accent : on ? Theme.TextSecondary : Theme.Border;
            tileChips[i].BorderThickness = new Thickness(on ? 2 : 1);
        }
    }

    void BuildTileStrip()
    {
        TileStrip.Children.Clear();
        tileChips.Clear();
        if (tileLibrary.Tiles.Count == 0)
        {
            TileStrip.Children.Add(new TextBlock
            {
                Text = "ยังไม่มี — เลือกพื้นที่ด้วยเครื่องมือเลือกบล็อก แล้วกด +",
                Foreground = Theme.TextMuted, VerticalAlignment = VerticalAlignment.Center,
            });
            ApplyFillSource();
            return;
        }
        for (int i = 0; i < tileLibrary.Tiles.Count; i++)
        {
            var tile = tileLibrary.Tiles[i];
            int index = i;
            var image = new Image { Source = TileBitmap(tile, 30), Width = 30, Height = 30, Stretch = Stretch.None };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
            var big = new Image { Source = TileBitmap(tile, 120), Width = 120, Height = 120, Stretch = Stretch.None, Margin = new Thickness(0, 6, 0, 0) };
            var chip = new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 4, 0),
                Background = Theme.Back, BorderBrush = Theme.Border, BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                Child = new Border { CornerRadius = new CornerRadius(3), ClipToBounds = true, Child = image },
                ToolTip = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = tile.Name, FontWeight = FontWeights.SemiBold },
                        new TextBlock { Text = $"{tile.Width} × {tile.Height} เข็ม • คลิก = ใช้เทสี • คลิกขวา = เปลี่ยนชื่อ / ลบ", Foreground = Theme.TextSecondary },
                        big,
                    },
                },
            };
            chip.MouseLeftButtonDown += (_, _) => UseTile(index);
            chip.ContextMenu = TileMenu(index);
            tileChips.Add(chip);
            TileStrip.Children.Add(chip);
        }
        ApplyFillSource();
    }

    ContextMenu TileMenu(int index)
    {
        var use = new MenuItem { Header = "ใช้ลวดลายนี้เทสี" };
        use.Click += (_, _) => UseTile(index);
        var rename = new MenuItem { Header = "เปลี่ยนชื่อ..." };
        rename.Click += (_, _) =>
        {
            var dlg = new TextDialog("เปลี่ยนชื่อลวดลาย", "ชื่อลวดลาย:", tileLibrary.Tiles[index].Name) { Owner = this };
            if (dlg.ShowDialog() != true) return;
            tileLibrary.Rename(index, dlg.Value);
            BuildTileStrip();
        };
        var delete = new MenuItem { Header = "ลบลวดลาย" };
        delete.Click += (_, _) =>
        {
            string name = tileLibrary.Tiles[index].Name;
            if (Msg.Show(this, $"ลบลวดลาย \"{name}\"?\n(ลายที่เทไปแล้วบนกระดานไม่เปลี่ยน)", "ลบลวดลาย",
                    MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            tileLibrary.Remove(index);
            if (selectedTile == index) selectedTile = tileLibrary.Tiles.Count > 0 ? Math.Min(index, tileLibrary.Tiles.Count - 1) : -1;
            else if (selectedTile > index) selectedTile--;
            BuildTileStrip();
            Say($"ลบลวดลาย \"{name}\" แล้ว");
        };
        return new ContextMenu { Items = { use, rename, new Separator(), delete } };
    }

    /// <summary>Picks a pattern from the strip: fill with it from now on (switches to the fill tool).</summary>
    void UseTile(int index)
    {
        selectedTile = index;
        fillWithTile = true;
        ApplyFillSource();
        // Tools that fill an area keep going with the pattern; any other tool switches to the fill tool.
        bool fillsArea = editor.Tool is Tool.Fill or Tool.Replace or Tool.RectFill or Tool.EllipseFill or Tool.Diamond or Tool.Select;
        if (!fillsArea) SelectTool(lastVariant.GetValueOrDefault(Tool.Fill, Tool.Fill));
        var t = tileLibrary.Tiles[index];
        string how = editor.Tool switch
        {
            Tool.Select => "กด เติมส่วนที่เลือก เพื่อเติมพื้นที่ที่เลือกด้วยลวดลายนี้",
            Tool.RectFill or Tool.EllipseFill or Tool.Diamond => "วาดรูปทรงทึบ ข้างในจะเป็นลวดลายนี้",
            _ => "คลิกพื้นที่บนกระดานเพื่อเท",
        };
        Say($"ใช้ลวดลาย \"{t.Name}\" ({t.Width}×{t.Height}) — {how}");
    }

    void OnSaveSelectionAsTile(object? sender, RoutedEventArgs? e)
    {
        // A selection still waiting for its second corner follows the mouse: saving it would take whatever size it
        // had when the pointer left the board, and the half-made selection would stay stuck on the next click.
        if (canvas.Anchor != null && editor.Tool == Tool.Select)
        {
            canvas.Focus();
            Say("คลิกมุมที่สองบนกระดานให้การเลือกเสร็จก่อน แล้วกด + อีกครั้ง (Esc = ยกเลิก)");
            return;
        }
        var tile = editor.SelectionAsTile(tileLibrary.NextName());
        if (tile == null)
        {
            SelectTool(Tool.Select);
            Say("ลากเลือกพื้นที่ที่จะเป็นลวดลายบนกระดาน (คลิกมุมหนึ่ง แล้วคลิกอีกมุม) แล้วกด + ที่แถบลวดลายอีกครั้ง");
            return;
        }
        if (tileLibrary.Add(tile) is { } problem)
        {
            Msg.Show(this, problem, "บันทึกลวดลายไม่ได้", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        selectedTile = tileLibrary.Tiles.Count - 1;
        fillWithTile = true;
        BuildTileStrip();
        TileScroll.ScrollToRightEnd();
        // The saved area is done with: clear it and stay on the select tool, so the next drag starts a new pattern.
        editor.Selection = null;
        SelectTool(Tool.Select);
        canvas.Render();
        canvas.Focus();
        ShowToast($"บันทึกลวดลาย \"{tile.Name}\" ({tile.Width}×{tile.Height}) แล้ว");
        Say($"บันทึก \"{tile.Name}\" ({tile.Width}×{tile.Height} เข็ม) แล้ว — เลือกพื้นที่ใหม่เพื่อสร้างลวดลายต่อได้เลย • " +
            "คลิกลวดลายที่แถบเพื่อเทสี • คลิกขวาที่ลวดลายเพื่อเปลี่ยนชื่อ/ลบ");
    }

    /// <summary>
    /// Small picture of a tile: shown twice across when it is small (so the repeat is visible), else once,
    /// stitch-for-stitch nearest, on a square of <paramref name="px"/> pixels.
    /// </summary>
    static BitmapSource TileBitmap(PatternTile t, int px)
    {
        int side = Math.Max(t.Width, t.Height);
        double cellPx = side * 2 <= px ? px / (side * 2.0) : px / (double)side;
        var pixels = new int[px * px];
        for (int y = 0; y < px; y++)
            for (int x = 0; x < px; x++)
            {
                var (r, g, b) = Palette.Rgb(t.At((int)(x / cellPx), (int)(y / cellPx)));
                pixels[y * px + x] = (r << 16) | (g << 8) | b;
            }
        var bmp = BitmapSource.Create(px, px, 96, 96, PixelFormats.Bgr32, null, pixels, px * 4);
        bmp.Freeze();
        return bmp;
    }

    void PickCodeKey(int code)
    {
        // Mode 1 hides colours the machine would knit as MISS; a number key must not select them either.
        if (!PatternFile.SurvivingCodes(editor.Doc).Contains((byte)code))
        {
            Say(code == Palette.Tuck
                ? "Mode 1 วาด TUCK (8) ไม่ได้ — ให้ตั้ง T ที่ตาราง Feeder (F3) แทน"
                : $"Mode 1 ใช้สีรหัส {code} ไม่ได้ (เครื่องจะถักเป็น MISS) — ใช้สีที่แสดงในจานสี");
            return;
        }
        editor.ActiveCode = (byte)code;
        UpdateSwatches();
        canvas.RefreshPlacement();
        Say($"สีวาด: รหัส {code} — {Palette.Codes[code].Name}");
    }

    /// <summary>
    /// Digits that arrive as text instead of key presses (some keyboard layouts and input tools); a normal key
    /// press is already handled in OnKey and marked handled, so this only catches the leftovers.
    /// </summary>
    void OnTextInput(object sender, TextCompositionEventArgs e)
    {
        if (e.OriginalSource is TextBox || e.Text.Length != 1 || e.Text[0] is < '0' or > '9') return;
        if (e.Text[0] == '0') OnFit(null, null); else PickCodeKey(e.Text[0] - '0');
        e.Handled = true;
    }

    void SwapColors()
    {
        (editor.ActiveCode, editor.EraseCode) = (editor.EraseCode, editor.ActiveCode);
        UpdateSwatches();
        Say($"สลับสี: สีวาด {editor.ActiveCode} • สีลบ {editor.EraseCode}");
    }

    void OnSwapColorsClick(object sender, RoutedEventArgs e) => SwapColors();

    static SolidColorBrush BrushFor(byte code)
    {
        var (r, g, b) = Palette.Rgb(code);
        return new SolidColorBrush(Color.FromRgb(r, g, b));
    }

    void BuildColorStrip()
    {
        foreach (var info in Palette.Codes)
        {
            byte code = info.Code;
            bool light = info.R * 0.3 + info.G * 0.59 + info.B * 0.11 > 150;

            var txt = new TextBlock
            {
                Text = code.ToString(), FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = light ? Brushes.Black : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };

            var chip = new Border
            {
                Width = 34, Height = 28, Margin = new Thickness(0, 0, 4, 4), Background = BrushFor(code), CornerRadius = new CornerRadius(5),
                BorderBrush = Theme.Border, BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                ToolTip = $"รหัส {code}: {info.Name}\nคลิกซ้าย = สีวาด • คลิกขวา = สีลบ",
                Child = txt,
            };
            chip.MouseLeftButtonDown += (_, _) => PickCodeKey(code);
            chip.MouseRightButtonDown += (_, _) => { editor.EraseCode = code; UpdateSwatches(); Say($"สีลบ: รหัส {code} — {info.Name}"); };
            colorChips.Add(chip); // indexed by code, so MISS keeps its slot even though it isn't shown here
            // MISS has its own button (MissChip) below the colour swatches.
            if (code != Palette.Miss) ColorStrip.Children.Add(chip);
        }
    }

    void OnMissChipLeft(object sender, MouseButtonEventArgs e) => PickCodeKey(Palette.Miss);

    void OnMissChipRight(object sender, MouseButtonEventArgs e)
    {
        editor.EraseCode = Palette.Miss;
        UpdateSwatches();
        Say("สีลบ: MISS (รหัส 9)");
    }

    /// <summary>Tool the eyedropper returns to after one pick.</summary>
    Tool toolBeforePicker = Tool.Pencil;

    void SelectTool(Tool tool)
    {
        if (tool == Tool.Picker && editor.Tool != Tool.Picker) toolBeforePicker = editor.Tool;
        bool selectionDropped = false;
        if (editor.Tool != tool)
        {
            canvas.CancelPlacement();
            // Changing tool ends the selection, finished or still being made (user request): an outline left
            // on the board under another tool looks like it is still in use.
            selectionDropped = editor.Selection != null;
            editor.Selection = null;
        }
        editor.Tool = tool;
        var group = GroupOf(tool);
        lastVariant[group[0]] = tool;
        if (toolButtons.TryGetValue(tool, out var b))
        {
            if (group.Length > 1) b.Content = Icons.Make(IconOf(tool), 18); // the button shows the variant in use
            selectingTool = true;
            b.IsChecked = true;
            selectingTool = false;
        }
        canvas.Cursor = tool == Tool.Pan ? HandCursors.Open : Cursors.Cross;
        canvas.InvalidateVisual();
        ShowToolOptions(tool);
        Say((selectionDropped ? "ยกเลิกส่วนที่เลือกแล้ว • " : "") + ToolHint(tool));
    }

    // ---- refresh ---------------------------------------------------------------------------

    void Say(string message) => StatusMessage.Text = message;

    void UpdateSwatches()
    {
        // Raw machine rows are written as drawn, so only a Mode 1 logical design has colours that turn into MISS.
        // Those are hidden so MISS (9) is the only colour that leaves a needle empty.
        var usable = PatternFile.SurvivingCodes(editor.Doc);
        bool dropsCodes = PatternFile.DropsCodes(editor.Doc);

        // After switching to Mode 1 (or opening a Mode 1 file) the current colours may be hidden ones.
        if (!usable.Contains(editor.ActiveCode)) editor.ActiveCode = usable.FirstOrDefault(c => c != Palette.Miss, Palette.Miss);
        if (!usable.Contains(editor.EraseCode)) editor.EraseCode = Palette.Miss;

        SwatchFg.Background = BrushFor(editor.ActiveCode);
        FillColorChip.Background = SwatchFg.Background;
        SwatchBg.Background = BrushFor(editor.EraseCode);
        SwatchFgText.Text = $"สีวาด  {editor.ActiveCode} · {Palette.Codes[editor.ActiveCode].Name}";
        SwatchBgText.Text = $"สีลบ  {editor.EraseCode} · {Palette.Codes[editor.EraseCode].Name}";

        // Drawing colour: white ring • erase colour: accent ring (the same pairing as the two swatches)
        Brush Ring(int code, Brush normal) => code == editor.ActiveCode ? Theme.Text : code == editor.EraseCode ? Theme.Accent : normal;
        Thickness RingWidth(int code) => new(code == editor.ActiveCode || code == editor.EraseCode ? 2 : 1);
        for (int i = 0; i < colorChips.Count; i++)
        {
            colorChips[i].BorderBrush = Ring(i, Theme.Border);
            colorChips[i].BorderThickness = RingWidth(i);
            colorChips[i].Visibility = usable.Contains((byte)i) ? Visibility.Visible : Visibility.Collapsed;
        }
        MissChip.BorderBrush = Ring(Palette.Miss, Theme.BorderStrong);
        MissChip.BorderThickness = RingWidth(Palette.Miss);
        SwatchBg.BorderBrush = Theme.Accent;

        if (dropsCodes)
        {
            PaletteModeNote.Text = "Mode 1: แสดงเฉพาะสีด้ายที่เครื่องถักได้ — TUCK ตั้งที่ตาราง Feeder (F3)";
            PaletteModeNote.Visibility = Visibility.Visible;
        }
        else
        {
            PaletteModeNote.Text = "";
            PaletteModeNote.Visibility = Visibility.Collapsed;
        }
    }

    public string GetDisplayFileName() =>
        editor.FilePath != null ? Path.GetFileName(editor.FilePath) : editor.Doc.Settings.PatternName;

    public void UpdateTitleAndInfo()
    {
        var s = editor.Doc.Settings;
        string name = GetDisplayFileName();
        Title = $"{(editor.Dirty ? "*" : "")}{name} — NtcWT Pattern Studio";
        StatusSize.Text = $"{editor.Width} × {editor.Height} เข็ม";
        UpdateZoomUi();
        StatusFile.Text = compiled != null ? $".MD {compiled.FileBytes.Length:N0} bytes" : "ยังไม่คอมไพล์";
        RawRowsNote.Visibility = editor.Doc.RawRows ? Visibility.Visible : Visibility.Collapsed;

        UpdateTabLabels();
        SavedIcon.Content = Icons.Make(editor.Dirty ? "unsaved" : "saved", 13);
        SavedText.Text = editor.Dirty ? "ยังไม่บันทึก" : "บันทึกแล้ว";
        SavedState.SetValue(TextElement.ForegroundProperty, editor.Dirty ? Theme.Warning : Theme.Success);

        var rows = new List<(string Key, string Value, Brush? Color)>
        {
            ("ไฟล์", name, null),
            ("ชื่อในเครื่อง", s.PatternName, null),
            ("ขนาด", $"{editor.Width} × {editor.Height} เข็ม", null),
            ("Mode", $"{s.Mode}{(editor.Doc.RawRows ? " · แถวเครื่อง" : "")}", null),
            ("Gauge", $"{s.Gauge}G", null),
            ("Needles", $"{s.Needles:N0}", null),
            ("Feeder", $"{s.FeederCount}", null),
        };
        if (compiled != null)
        {
            rows.Add(("ในเครื่อง", $"{compiled.Width} × {compiled.Height}", null));
            rows.Add(("ขนาดไฟล์", $"{compiled.FileBytes.Length:N0} ไบต์", null));
        }
        else if (compileError != null) rows.Add(("คอมไพล์", compileError, Theme.Danger));

        InfoGrid.Children.Clear();
        InfoGrid.RowDefinitions.Clear();
        for (int i = 0; i < rows.Count; i++)
        {
            InfoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var key = new TextBlock { Text = rows[i].Key, Style = (Style)FindResource("InfoKey") };
            var value = new TextBlock { Text = rows[i].Value, Margin = new Thickness(0, 2, 0, 2), TextWrapping = TextWrapping.Wrap };
            if (rows[i].Color is { } c) value.Foreground = c;
            Grid.SetRow(key, i);
            Grid.SetRow(value, i);
            Grid.SetColumn(value, 1);
            InfoGrid.Children.Add(key);
            InfoGrid.Children.Add(value);
        }
    }

    void Refresh()
    {
        canvas.Render();
        topRuler.InvalidateVisual();
        leftRuler.InvalidateVisual();
        UpdateSwatches();

        if (editor.Width * editor.Height <= AutoCompileMaxCells) EnsureCompiled();
        UpdateTitleAndInfo();
        RefreshPreview();
    }

    void EnsureCompiled()
    {
        if (compiled != null) return;
        try
        {
            compiled = PatternFile.Compile(editor.Doc);
            compileError = null;
        }
        catch (Exception e) when (e is MdFormatException or ArgumentException)
        {
            compileError = e.Message;
        }
    }

    void RefreshPreview()
    {
        if (RightDock.Visibility != Visibility.Visible || !PreviewPanel.IsExpanded) return;
        preview.MachineView = PreviewMode.SelectedIndex == 1;
        preview.Repeat = PreviewRepeat.SelectedIndex == 1 ? 5 : 3;
        PreviewRepeat.IsEnabled = !preview.MachineView;
        if (preview.MachineView) EnsureCompiled();
        preview.Show(editor.D, compiled);
        PreviewLabel.Text = preview.MachineView
            ? compiled != null ? $"แถวเครื่อง {compiled.Height:N0} แถว (กลับด้าน)" : "แถวเครื่อง"
            : $"พรีวิวต่อลาย {preview.Repeat}×{preview.Repeat}";
    }

    // ---- Jump to location from Pre-flight ---------------------------------------------------

    public void JumpTo(int x, int y)
    {
        canvas.CenterOn(x, y);
        canvas.HighlightPoint(x, y);
        StatusCoord.Text = $"X {x} · Y {y}";
        Say($"กระโดดไปยังพิกัด X={x}, Y={y}");
    }

    // ---- files & Drag-and-Drop -------------------------------------------------------------

    internal const string OpenFilter ="ไฟล์ลายทั้งหมด|*.md;*.wac;*.bmp;*.pcx;*.png;*.jpg;*.jpeg;*.gif;*.tif;*.tiff|" +
                              "ไฟล์เครื่องทอ (*.md;*.wac)|*.md;*.wac|รูปภาพ|*.bmp;*.pcx;*.png;*.jpg;*.jpeg;*.gif;*.tif;*.tiff|ทุกไฟล์|*.*";

    void OnWindowDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    void OnWindowDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            // Every dropped file opens in its own tab
            foreach (var f in files.Where(File.Exists)) OpenPath(f);
        }
    }

    void OnRecentFilesSubmenuOpened(object sender, RoutedEventArgs e)
    {
        MenuRecentFiles.Items.Clear();
        var recents = AppSettings.Current.RecentFiles;
        if (recents.Count == 0)
        {
            MenuRecentFiles.Items.Add(new MenuItem { Header = "(ไม่มีประวัติไฟล์ล่าสุด)", IsEnabled = false });
            return;
        }

        int index = 1;
        foreach (var path in recents)
        {
            string p = path;
            var item = new MenuItem
            {
                Header = $"_{index++}. {Path.GetFileName(p)}",
                ToolTip = p,
            };
            item.Click += (_, _) =>
            {
                if (!File.Exists(p))
                {
                    Msg.Show(this, $"ไม่พบไฟล์ {p}", "เปิดไฟล์ไม่สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                OpenPath(p);
            };
            MenuRecentFiles.Items.Add(item);
        }

        MenuRecentFiles.Items.Add(new Separator());
        var clearItem = new MenuItem { Header = "ล้างประวัติไฟล์ล่าสุด" };
        clearItem.Click += (_, _) => AppSettings.Current.ClearRecentFiles();
        MenuRecentFiles.Items.Add(clearItem);
    }

    bool ConfirmDiscard()
    {
        if (!editor.Dirty) return true;
        var r = Msg.Show(this, "ลายนี้ยังไม่ได้บันทึก ต้องการบันทึกก่อนหรือไม่?", "NtcWT",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return r switch { MessageBoxResult.Yes => Save(editor.FilePath), MessageBoxResult.No => true, _ => false };
    }

    internal const string ImageFilter = "รูปภาพ|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.pcx|ทุกไฟล์|*.*";

    /// <summary>Picture → a new pattern in its own tab, sized to the picture to start with (same as opening it).</summary>
    void OnOpenImage()
    {
        string? start = AppSettings.Current.LastImageFolder;
        if (start == null || !Directory.Exists(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var dlg = new OpenFileDialog { Title = "เปิดรูปภาพเป็นลายใหม่", Filter = ImageFilter, InitialDirectory = start };
        if (dlg.ShowDialog(this) != true) return;
        AppSettings.Current.LastImageFolder = Path.GetDirectoryName(dlg.FileName);
        AppSettings.Current.Save();
        OpenPath(dlg.FileName);
    }

    /// <summary>Pixels of a picture file as BGRA (PCX through our decoder, everything else through Windows).</summary>
    static (int Width, int Height, byte[] Bgra) DecodePicture(string ext, byte[] bytes)
    {
        if (ext == ".pcx")
        {
            var pcx = ImageCodecs.DecodePcx(bytes);
            var px = new byte[pcx.Width * pcx.Height * 4];
            for (int i = 0; i < pcx.Cells.Length; i++)
            {
                var (r, g, b) = Palette.Rgb(pcx.Cells[i]);
                px[i * 4] = b; px[i * 4 + 1] = g; px[i * 4 + 2] = r; px[i * 4 + 3] = 255;
            }
            return (pcx.Width, pcx.Height, px);
        }
        using var ms = new MemoryStream(bytes);
        var frame = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
        bgra.CopyPixels(pixels, bgra.PixelWidth * 4, 0);
        return (bgra.PixelWidth, bgra.PixelHeight, pixels);
    }

    /// <summary>
    /// Picture onto the current pattern at its own size (1 pixel = 1 stitch): the pattern keeps its size, the picture
    /// goes at the top-left of what is on screen, transparent pixels leave the stitches under them, and anything past
    /// the pattern's edge is cut off. Ctrl+Z undoes it; Ctrl+V puts another copy at the mouse.
    /// (To make a new pattern the size of a picture, open the picture instead: Ctrl+O.)
    /// </summary>
    void OnImportImage(object? sender, RoutedEventArgs? e)
    {
        string? start = AppSettings.Current.LastImageFolder;
        if (start == null || !Directory.Exists(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var dlg = new OpenFileDialog { Title = "นำเข้ารูปภาพลงในลายนี้ (ขนาดจริง)", Filter = ImageFilter, InitialDirectory = start };
        if (dlg.ShowDialog(this) != true) return;
        AppSettings.Current.LastImageFolder = Path.GetDirectoryName(dlg.FileName);
        AppSettings.Current.Save();
        string path = dlg.FileName, ext = Path.GetExtension(path).ToLowerInvariant();
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (ext is ".md" or ".wac" || (ext.Length == 0 && PatternThumbnail.LooksLikePattern(bytes)))
            {
                OpenPath(path); // a pattern file picked here (ทุกไฟล์) simply opens in its own tab
                return;
            }
            var (w, h, bgra) = DecodePicture(ext, bytes);

            var importDlg = new ImportImageDialog(path, w, h, editor.Doc.Settings, bgra, placeOn: (editor.Width, editor.Height, 0, 0)) { Owner = this };
            if (importDlg.ShowDialog() != true) return;

            var picture = ImageCodecs.FromBgra(w, h, bgra, importDlg.AllowedCodes);
            // Mostly transparent pixels (PNG/GIF) leave the pattern under them as it is.
            var keep = new bool[w * h];
            bool anyTransparent = false;
            for (int i = 0; i < keep.Length; i++) { keep[i] = bgra[i * 4 + 3] >= 128; anyTransparent |= !keep[i]; }

            // The picture now follows the mouse; a click on the board puts it there (see PatternCanvas.BeginPlacePicture).
            HideHome();
            string name = Path.GetFileName(path);
            canvas.BeginPlacePicture(picture, anyTransparent ? keep : null, (x, y, written) =>
            {
                bool cut = x < 0 || y < 0 || x + w > editor.Width || y + h > editor.Height;
                Say($"วาง {name} ขนาดจริง {w}×{h} เข็ม ที่ X {x}, Y {y} ({written:N0} เข็ม)" +
                    (cut ? " — ส่วนที่เกินขอบลายถูกตัด" : "") + " • Ctrl+Z = ยกเลิก • Ctrl+V = วางอีกครั้งที่ตำแหน่งเมาส์");
                ShowToast($"วาง {name} แล้ว");
            });
            Say($"{name} {w}×{h} เข็ม ติดอยู่กับเมาส์ — คลิกบนลายตรงจุดที่จะวาง (มุมซ้ายบนของรูปอยู่ที่ปลายเมาส์) • " +
                "ล้อเมาส์ซูม / Space+ลาก เลื่อนจอได้ • Esc หรือคลิกขวา = ยกเลิก");
        }
        catch (Exception ex) when (ex is IOException or MdFormatException or NotSupportedException or ArgumentException
                                       or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or OverflowException)
        {
            Msg.Show(this, $"นำเข้า {Path.GetFileName(path)} ไม่ได้:\n\n{ex.Message}", "NtcWT", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    void OnOpen(object? sender, RoutedEventArgs? e)
    {
        // Opens in a new tab: the work on the board stays open.
        // Start where the work is: the open file's folder, else the last folder opened from, else Documents.
        string? start = editor.FilePath != null ? Path.GetDirectoryName(editor.FilePath) : null;
        if (start == null || !Directory.Exists(start)) start = AppSettings.Current.LastOpenFolder;
        if (start == null || !Directory.Exists(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        var dlg = new PatternOpenWindow(start) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.FileName == null) return;
        AppSettings.Current.LastOpenFolder = Path.GetDirectoryName(dlg.FileName);
        AppSettings.Current.Save();
        OpenPath(dlg.FileName);
    }

    public void OpenPath(string path)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            string ext = Path.GetExtension(path).ToLowerInvariant();
            string baseName = Path.GetFileNameWithoutExtension(path).ToUpperInvariant();

            // A pattern saved without its extension is recognised by its header, the same rule the open window uses
            // to show it (otherwise it was previewed there but then handed to the picture importer and refused).
            if (ext is ".md" or ".wac" || (ext.Length == 0 && PatternThumbnail.LooksLikePattern(bytes)))
            {
                if (ActivateTabFor(path))
                {
                    Say($"{Path.GetFileName(path)} เปิดอยู่แล้วในแท็บนี้");
                    return;
                }
                var doc = PatternFile.Open(bytes);
                PrepareNewTab();
                editor.ReplaceDocument(doc, path);
                AppSettings.Current.AddRecentFile(path);
                Say(doc.RawRows
                    ? $"เปิด {Path.GetFileName(path)} แบบแถวเครื่อง {doc.Design.Width}×{doc.Design.Height} (ไฟล์นี้แปลงกลับเป็นลายออกแบบไม่ได้ครบ จึงเปิดแบบแถวเครื่องเพื่อไม่ให้ข้อมูลหาย)"
                    : $"เปิด {Path.GetFileName(path)}: {doc.Design.Width}×{doc.Design.Height}, Mode {doc.Settings.Mode}, {doc.Settings.FeederCount} Feeder");
            }
            else
            {
                // Opening a picture = a new pattern the size the user chooses (the picture's size to start with).
                // (Importing instead places it on the current pattern at its own size: OnImportImage.)
                var s = editor.Doc.Settings.CloneForNewDesign();
                var (origW, origH, bgraBytes) = DecodePicture(ext, bytes);

                // Show Import Options dialog (asking dimensions, scaling, and allowed palette codes)
                var importDlg = new ImportImageDialog(path, origW, origH, s, bgraBytes) { Owner = this };
                if (importDlg.ShowDialog() != true) return;

                byte[] scaledBgra = ImageCodecs.ResizeBgra(origW, origH, bgraBytes, importDlg.TargetW, importDlg.TargetH, importDlg.SmoothScaling);
                var design = ImageCodecs.FromBgra(importDlg.TargetW, importDlg.TargetH, scaledBgra, importDlg.AllowedCodes);

                s.PatternName = MdSettings.ToHeaderName(baseName + ".MD");
                s.WacFormat = false;
                PrepareNewTab();
                editor.ReplaceDocument(new PatternDocument { Design = design, Settings = s }, null);
                editor.Dirty = true;
                AppSettings.Current.AddRecentFile(path);
                Say($"นำเข้ารูป {Path.GetFileName(path)}: {design.Width}×{design.Height} เข็ม ({importDlg.AllowedCodes.Count} สี)");
            }
            canvas.FitView();
            Refresh();
        }
        // Damaged pictures make the Windows image decoder throw COMException, and huge ones overflow the pixel buffer.
        catch (Exception ex) when (ex is IOException or MdFormatException or NotSupportedException or ArgumentException
                                       or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or OverflowException)
        {
            Msg.Show(this, $"เปิดไฟล์ {Path.GetFileName(path)} ไม่ได้:\n\n{ex.Message}", "NtcWT", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    void OnSave(object? sender, RoutedEventArgs? e) => Save(editor.FilePath);
    void OnSaveAs(object? sender, RoutedEventArgs? e) => Save(null);

    public void OnEditHeaderNameQuick(object sender, RoutedEventArgs e)
    {
        var dlg = new HeaderNameDialog(editor.Doc.Settings.PatternName, GetDisplayFileName()) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            SetHeaderName(dlg.HeaderName);
            Say($"เปลี่ยนชื่อในเครื่องทอเป็น {dlg.HeaderName}");
        }
    }

    /// <summary>
    /// The one place a user-chosen header name is applied: marks it explicit (so saving won't replace it with the
    /// file name) and, when it actually changed, marks the pattern unsaved so the change can't be lost on close.
    /// </summary>
    public void SetHeaderName(string name)
    {
        editor.HeaderNameExplicit = true;
        if (editor.Doc.Settings.PatternName == name) return;
        editor.Doc.Settings.PatternName = name;
        editor.NotifyChanged();
    }

    /// <summary>Header name a save to <paramref name="path"/> would use: the explicit one, else one made from the file name.</summary>
    string HeaderNameFor(string path) =>
        editor.HeaderNameExplicit ? editor.Doc.Settings.PatternName : MdSettings.ToHeaderName(Path.GetFileName(path));

    /// <summary>Saves .MD/.WAC after pre-flight check and header name verification. Returns false if cancelled or failed.</summary>
    public bool Save(string? path, bool askOnWarnings = true)
    {
        bool isNew = path == null || !(path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".wac", StringComparison.OrdinalIgnoreCase));
        if (isNew)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "ไฟล์เครื่องทอ .MD|*.MD|ไฟล์เครื่องทอ .WAC|*.WAC",
                FileName = Path.GetFileNameWithoutExtension(editor.Doc.Settings.PatternName),
                Title = "บันทึกไฟล์เครื่องทอ",
            };
            if (editor.FilePath != null) dlg.InitialDirectory = Path.GetDirectoryName(editor.FilePath);
            if (dlg.ShowDialog(this) != true) return false;
            path = dlg.FileName;
            if (!ConfirmUsbFileName(path)) return false;

            // First save / Save As: confirm the name the machine will show. A new pattern starts from the file name
            // (not its "NEW.MD" placeholder); an opened file or a name the user typed keeps that name.
            var nameDlg = new HeaderNameDialog(HeaderNameFor(path), Path.GetFileName(path)) { Owner = this };
            if (nameDlg.ShowDialog() != true) return false;
            SetHeaderName(nameDlg.HeaderName);
        }

        return SaveMachineFile(path!, askOnWarnings);
    }

    /// <summary>
    /// On a flash drive, a file name longer than 8 letters + .MD, or with non-English letters, may not show on the
    /// machine (the rule the old USB save enforced). Warns and lets the user go back and pick another name.
    /// </summary>
    bool ConfirmUsbFileName(string path)
    {
        bool removable;
        try { removable = new DriveInfo(Path.GetPathRoot(path)!).DriveType == DriveType.Removable; }
        catch (ArgumentException) { return true; } // network paths and the like
        string name = Path.GetFileName(path);
        if (!removable || (name.Length <= 11 && name.All(c => c is > ' ' and <= '~'))) return true;
        return Msg.Show(this,
            $"กำลังบันทึกลงแฟลชไดรฟ์ด้วยชื่อ {name}\n\n" +
            "ชื่อไฟล์สำหรับเครื่องทอควรเป็นภาษาอังกฤษ/ตัวเลข ไม่มีช่องว่าง และยาวไม่เกิน 11 ตัวอักษรรวม .MD (เช่น ARGYLE01.MD) " +
            "ไม่เช่นนั้นเครื่องอาจอ่านชื่อไฟล์ไม่ได้\n\nบันทึกด้วยชื่อนี้ต่อหรือไม่?",
            "ชื่อไฟล์บน USB", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
    }

    /// <summary>
    /// Writes the pattern as a machine file. With <paramref name="asCopy"/> (.WAC export) the working file,
    /// its path and its unsaved state are left as they were, so the next Ctrl+S still goes to the working file.
    /// </summary>
    public bool SaveMachineFile(string path, bool askOnWarnings = true, bool asCopy = false)
    {
        if (!RunPreflight(askOnWarnings)) return false;
        var doc = editor.Doc;
        var s = doc.Settings.Clone();
        s.WacFormat = path.EndsWith(".wac", StringComparison.OrdinalIgnoreCase);

        // .WAC exports skip the name dialog: a pattern whose name was never chosen takes the file name.
        s.PatternName = HeaderNameFor(path);
        string nameNote = $" • ชื่อในเครื่องทอ: {s.PatternName}";

        // An edited or brand-new pattern gets today's date; an unchanged opened file keeps its original header bytes.
        // (New patterns used to keep the date of whatever was open before, or the built-in 2026-10-22.)
        if (s.NeedsDateStamp(editor.Dirty)) s.StampToday();

        try
        {
            var result = PatternFile.Compile(new PatternDocument { Design = doc.Design, Settings = s, RawRows = doc.RawRows });
            WriteVerified(path, result.FileBytes);
            if (!asCopy)
            {
                doc.Settings = s;
                editor.FilePath = path;
                editor.HeaderNameExplicit = true;
                editor.Dirty = false;
                compiled = result;
                AppSettings.Current.AddRecentFile(path);
                Refresh();
                SaveSession(); // saved: the session no longer needs to keep this tab's stitches
            }
            Say($"{(asCopy ? "บันทึกสำเนา" : "บันทึก")} {Path.GetFileName(path)} แล้ว ({result.FileBytes.Length:N0} bytes, " +
                $"เขียนลงไดรฟ์และตรวจไฟล์แล้ว) → {Path.GetDirectoryName(path)}{nameNote}");
            ShowToast($"{(asCopy ? "บันทึกสำเนา" : "บันทึก")} {Path.GetFileName(path)} แล้ว");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or MdFormatException or ArgumentException)
        {
            Msg.Show(this, $"บันทึกไม่สำเร็จ (ไฟล์เดิมไม่ถูกแตะต้อง):\n\n{ex.Message}", "NtcWT", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    /// <summary>
    /// Writes to a temporary file next to the target, forces it out of the write cache, checks it reads back and
    /// decodes, and only then replaces the target. A pulled USB stick or full disk leaves the old file intact.
    /// </summary>
    static void WriteVerified(string path, byte[] bytes)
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
            if (!check.AsSpan().SequenceEqual(bytes)) throw new IOException("ไฟล์ที่อ่านกลับมาไม่ตรงกับที่เขียน");
            MdCodec.DecodeFile(check);
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    ValidationResult Validate()
    {
        var s = editor.Doc.Settings;
        if (!editor.Doc.RawRows) return Validator.Validate(editor.D, s);
        // Raw machine rows are written as-is: feeder masks and needle seams don't apply.
        var raw = s.Clone();
        raw.Mode = 3;
        raw.Needles = 0;
        return Validator.Validate(editor.D, raw);
    }

    bool RunPreflight(bool askOnWarnings)
    {
        var r = Validate();
        if (r.IsValid && (r.Warnings.Count == 0 || !askOnWarnings)) return true;

        var win = new PreflightWindow(this, editor, r, isSaveConfirmation: true);
        win.ShowDialog();
        return win.ProceedWithSave;
    }

    void OnValidate(object? sender, RoutedEventArgs? e)
    {
        var r = Validate();
        var win = new PreflightWindow(this, editor, r, isSaveConfirmation: false);
        win.ShowDialog();
    }

    void OnExport(object sender, RoutedEventArgs e)
    {
        string fmt = (string)((MenuItem)sender).Tag;
        string baseName = Path.GetFileNameWithoutExtension(editor.Doc.Settings.PatternName);
        var (filter, name) = fmt switch
        {
            "WAC" => ("ไฟล์ .WAC|*.WAC", baseName + ".WAC"),
            "BMP24" => ("ภาพ BMP|*.BMP", baseName + ".BMP"),
            "BMP8" => ("ภาพ BMP|*.BMP", baseName + "_8BIT.BMP"),
            "PNG" => ("ภาพ PNG|*.PNG", baseName + ".PNG"),
            "PNG3" => ("ภาพ PNG|*.PNG", baseName + "_3X3.PNG"),
            _ => ("ไฟล์ PCX|*.PCX", baseName + ".PCX"),
        };
        var dlg = new SaveFileDialog { Filter = filter, FileName = name, Title = "ส่งออก" };
        if (dlg.ShowDialog(this) != true) return;

        if (fmt == "WAC") { SaveMachineFile(dlg.FileName, asCopy: true); return; }
        try
        {
            byte[] bytes = fmt switch
            {
                "BMP24" => ImageCodecs.EncodeBmp24(editor.D),
                "BMP8" => ImageCodecs.EncodeBmp8(editor.D),
                "PNG" => EncodePng(1),
                "PNG3" => EncodePng(3),
                _ => ImageCodecs.EncodePcx(editor.D),
            };
            File.WriteAllBytes(dlg.FileName, bytes);
            Say($"ส่งออก {Path.GetFileName(dlg.FileName)} แล้ว ({bytes.Length:N0} bytes)");
            ShowToast($"ส่งออก {Path.GetFileName(dlg.FileName)} แล้ว");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Msg.Show(this, $"ส่งออกไม่สำเร็จ:\n\n{ex.Message}", "NtcWT", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    byte[] EncodePng(int repeat)
    {
        var d = editor.D;
        int w = d.Width * repeat, h = d.Height * repeat;
        var px = new int[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var (r, g, b) = Palette.Rgb(d.Cells[(y % d.Height) * d.Width + x % d.Width]);
                px[y * w + x] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
            }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    void OnNew(object? sender, RoutedEventArgs? e)
    {
        var dlg = new SizeDialog("ลายใหม่ (แท็บใหม่)", editor.Width, editor.Height) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        var s = editor.Doc.Settings.CloneForNewDesign();
        s.PatternName = "NEW.MD";
        s.WacFormat = false;
        PrepareNewTab();
        editor.ReplaceDocument(new PatternDocument { Design = Design.Blank(dlg.W, dlg.H), Settings = s }, null);
        canvas.FitView();
        Refresh();
        Say($"สร้างลายใหม่ {dlg.W}×{dlg.H} เข็ม");
    }

    void OnSamples(object sender, RoutedEventArgs e)
    {
        var dlg = new ListDialog("ลายตัวอย่าง (แท็บใหม่)", "เลือกลายตัวอย่าง:", Editor.Samples.Select(s => s.Label)) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        var (key, label) = Editor.Samples[dlg.SelectedIndex];
        PrepareNewTab();
        editor.LoadSample(key);
        canvas.FitView();
        Refresh();
        Say($"โหลด{label}");
    }

    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (ScreenshotPath != null) return; // a screenshot run keeps nothing: no session, and its size isn't the user's layout
        // Closing keeps every open tab, unsaved work included, and the next start opens them again — so nothing to
        // ask. Only if the disk refuses the session does it fall back to asking about unsaved work.
        if (!SaveSession() && tabs.Any(t => TabInfo(t).Dirty) &&
            Msg.Show(this, "เก็บงานที่ยังไม่ได้บันทึกไว้เปิดครั้งหน้าไม่ได้ (เขียนลงดิสก์ไม่ได้)\n\nปิดโปรแกรมต่อไหม? งานที่ยังไม่บันทึกจะหาย",
                "NtcWT", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        sessionTimer?.Stop();
        SaveLayout();
    }

    void OnExit(object sender, RoutedEventArgs e) => Close();

    // ---- edit / view -----------------------------------------------------------------------

    void OnUndo(object? sender, RoutedEventArgs? e)
    {
        if (canvas.CancelPlacement()) return;
        if (!editor.CanUndo) { Say("ไม่มีอะไรให้ย้อนกลับ"); return; }
        editor.Undo();
        Say("ย้อนกลับ");
    }

    void OnRedo(object? sender, RoutedEventArgs? e)
    {
        if (!editor.CanRedo) { Say("ไม่มีอะไรให้ทำซ้ำ"); return; }
        editor.Redo();
        Say("ทำซ้ำ");
    }

    void OnCopy(object? sender, RoutedEventArgs? e) =>
        Say(editor.Copy() ? "คัดลอกบล็อกแล้ว — กด Ctrl+V แล้วบล็อกจะติดกับเมาส์ คลิกตรงที่จะวาง" : "ยังไม่ได้เลือกบล็อก (ใช้เครื่องมือเลือกบล็อก M)");

    /// <summary>
    /// The copied block follows the mouse (held at its middle) until a click puts it down; it is then the selection,
    /// so it can be dragged somewhere else, resized, copied again or deleted. Esc / right click = don't paste.
    /// </summary>
    void OnPaste(object? sender, RoutedEventArgs? e)
    {
        if (editor.Clipboard is not { } block)
        {
            Say("ยังไม่มีบล็อกที่คัดลอก — เลือกพื้นที่ (M) แล้วกด Ctrl+C ก่อน");
            return;
        }
        HideHome();
        // The select tool, so the pasted block can be dragged further or resized right after it is placed.
        if (editor.Tool != Tool.Select) SelectTool(Tool.Select);
        canvas.BeginPlacePicture(block, null, (x, y, n) =>
                Say($"วาง {block.Width}×{block.Height} ที่ X {x}, Y {y} แล้ว — ยังเป็นส่วนที่เลือก: ลากข้างในกรอบเพื่อย้าย, ลากจุดจับเพื่อย่อ-ขยาย • Ctrl+Z = ยกเลิก"),
            grabX: block.Width / 2, grabY: block.Height / 2);
        Say($"บล็อก {block.Width}×{block.Height} ติดอยู่กับเมาส์ — คลิกตรงที่จะวาง • ล้อเมาส์ซูม / Space+ลาก เลื่อนจอ • Esc หรือคลิกขวา = ยกเลิก");
    }

    /// <summary>Typed new size for the selection (same as dragging its handles); the top-left corner stays.</summary>
    void OnResizeSelection(object? sender, RoutedEventArgs? e)
    {
        if (editor.Selection is not { } s)
        {
            SelectTool(Tool.Select);
            Say("เลือกพื้นที่ก่อน แล้วลากจุดที่มุม/ขอบกรอบ หรือกด ย่อ-ขยาย... เพื่อพิมพ์ขนาด");
            return;
        }
        var dlg = new SizeDialog("ย่อ-ขยายส่วนที่เลือก", s.W, s.H) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        if (editor.ResizeSelection(new SelectionRect(s.X, s.Y, dlg.W, dlg.H)))
            Say($"ย่อ-ขยายส่วนที่เลือก {s.W}×{s.H} → {dlg.W}×{dlg.H} เข็ม แล้ว • Ctrl+Z = ย้อนกลับ");
        canvas.Focus();
    }

    void OnFillSelection(object? sender, RoutedEventArgs? e)
    {
        if (!editor.FillSelection(editor.ActiveCode, usePattern: editor.FillTile != null))
        {
            SelectTool(Tool.Select);
            Say("เลือกพื้นที่ก่อน (คลิกมุมหนึ่ง แล้วคลิกอีกมุม) แล้วกด เติมส่วนที่เลือก");
            return;
        }
        canvas.Focus();
        Say(editor.FillTile is { } t ? $"เติมส่วนที่เลือกด้วยลวดลาย \"{t.Name}\" แล้ว" : $"เติมส่วนที่เลือกด้วยสีรหัส {editor.ActiveCode} แล้ว");
    }

    void OnDeleteSelection(object? sender, RoutedEventArgs? e)
    {
        if (editor.Selection == null) return;
        editor.FillSelection(editor.EraseCode);
        Say("ลบบล็อกที่เลือกแล้ว");
    }

    void OnShiftHalf(object sender, RoutedEventArgs e) { editor.Shift(editor.Width / 2, editor.Height / 2); Say("เลื่อนลายครึ่งผืนแล้ว — รอยต่อเดิมอยู่กลางจอ"); }
    void OnFlipH(object sender, RoutedEventArgs e) { editor.Flip(true); Say("กลับด้านซ้าย-ขวาแล้ว"); }
    void OnFlipV(object sender, RoutedEventArgs e) { editor.Flip(false); Say("กลับด้านบน-ล่างแล้ว"); }

    void OnResize(object sender, RoutedEventArgs e)
    {
        var dlg = new SizeDialog("ปรับขนาดลาย", editor.Width, editor.Height) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        editor.Resize(dlg.W, dlg.H);
        canvas.CenterView();
        Say($"ปรับขนาดเป็น {dlg.W}×{dlg.H}");
    }

    void OnClear(object sender, RoutedEventArgs e)
    {
        if (Msg.Show(this, "ล้างทั้งผืนเป็น MISS (รหัส 9)?", "NtcWT", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        editor.Clear();
        Say("ล้างกระดานแล้ว");
    }

    void OnZoomIn(object? sender, RoutedEventArgs? e)
    {
        canvas.ZoomBy(1, 4);
        UpdateZoomUi();
        Say($"ซูม {canvas.ZoomText}");
    }

    void OnZoomOut(object? sender, RoutedEventArgs? e)
    {
        canvas.ZoomBy(-1, 4);
        UpdateZoomUi();
        Say($"ซูม {canvas.ZoomText}" + (canvas.Zoom < 1 ? " — ย่อจนเห็นทั้งผืน (ไม่แสดงเส้นตาราง)" : ""));
    }

    void OnFit(object? sender, RoutedEventArgs? e)
    {
        canvas.FitView();
        UpdateZoomUi();
    }

    void OnCenter(object sender, RoutedEventArgs e) => canvas.CenterView();

    void OnRulerCornerClick(object sender, MouseButtonEventArgs e) => OnFit(null, null);

    void OnViewOption(object sender, RoutedEventArgs e)
    {
        ChkGrid.IsChecked = MenuGrid.IsChecked;
        ChkSurround.IsChecked = MenuSurround.IsChecked;
        ApplyViewOptions();
    }

    void OnPanelViewOption(object sender, RoutedEventArgs e)
    {
        MenuGrid.IsChecked = ChkGrid.IsChecked == true;
        MenuSurround.IsChecked = ChkSurround.IsChecked == true;
        ApplyViewOptions();
    }

    void ApplyViewOptions()
    {
        canvas.ShowGrid = MenuGrid.IsChecked;
        canvas.Surround = MenuSurround.IsChecked;
        canvas.DimSurround = MenuDim.IsChecked;
        RightDock.Visibility = MenuPanels.IsChecked ? Visibility.Visible : Visibility.Collapsed;

        bool showRulers = MenuRuler.IsChecked;
        TopRulerHost.Visibility = showRulers ? Visibility.Visible : Visibility.Collapsed;
        LeftRulerHost.Visibility = showRulers ? Visibility.Visible : Visibility.Collapsed;
        RulerCorner.Visibility = showRulers ? Visibility.Visible : Visibility.Collapsed;

        AppSettings.Current.ShowRulers = showRulers;
        AppSettings.Current.Save();

        canvas.Render();
        topRuler.InvalidateVisual();
        leftRuler.InvalidateVisual();
        RefreshPreview();
    }

    void OnWrapChanged(object sender, RoutedEventArgs e)
    {
        editor.WrapAround = ChkWrap.IsChecked == true;
        Say(editor.WrapAround ? "วาดทะลุขอบ: เปิด (ลายต่อเนื่องไร้รอยต่อ)" : "วาดทะลุขอบ: ปิด");
    }

    void OnDitherChanged(object sender, SelectionChangedEventArgs e) => editor.Dither = (DitherMode)Math.Max(0, DitherBox.SelectedIndex);

    void OnMachine(object? sender, RoutedEventArgs? e)
    {
        var dlg = new MachineWindow(editor) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            compiled = null;
            editor.NotifyChanged();
            canvas.CenterView();
            Refresh();
        }
    }

    void OnFeeders(object? sender, RoutedEventArgs? e)
    {
        var dlg = new FeederWindow(editor) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            compiled = null;
            editor.NotifyChanged();
            Refresh();
        }
    }

    void OnShortcuts(object sender, RoutedEventArgs e)
    {
        var sb = new StringBuilder("เครื่องมือ\n");
        foreach (var (_, _, _, key, fullName) in Tools) sb.AppendLine($"   {key,-10} {fullName}");
        sb.AppendLine("\nวาดรูปทรง (เส้นตรง สี่เหลี่ยม วงรี ข้าวหลามตัด เลือกบล็อก)");
        sb.AppendLine("   คลิกจุดแรก → เลื่อน/ซูมได้อิสระ → คลิกจุดที่สองเพื่อวาด");
        sb.AppendLine("   Shift        จัตุรัส / วงกลม / เส้นแนวตรง-45°");
        sb.AppendLine("   Esc, คลิกขวา  ยกเลิกรูปที่ยังไม่ได้วาด");
        sb.AppendLine("   ชี้เมาส์ที่ขอบจอ  จอเลื่อนตามเองระหว่างวาด");
        sb.AppendLine("\nเลื่อน / ซูม");
        sb.AppendLine("   ล้อเมาส์ ซูม • Shift+ล้อ ซ้ายขวา • Ctrl+ล้อ ขึ้นลง");
        sb.AppendLine("   ลูกศร เลื่อนจอ (Shift+ลูกศร เร็วขึ้น 10 เท่า)");
        sb.AppendLine("   Space ค้าง หรือปุ่มกลางเมาส์ + ลาก = เลื่อนจอ");
        sb.AppendLine("   + / - ซูม • 0 พอดีหน้าจอ");
        sb.AppendLine("\nสีและแปรง");
        sb.AppendLine("   1..9 สีวาดรหัสนั้น • X สลับสีวาด/สีลบ");
        sb.AppendLine($"   [ / ] แปรงเล็กลง / ใหญ่ขึ้นทีละ 1 (หรือพิมพ์ขนาด 1–{MaxBrushSize} ที่ช่องด้านซ้าย)");
        sb.AppendLine("   คลิกขวาบนกระดาน = ดูดสีเป็นสีลบ");
        sb.AppendLine("\nทั่วไป");
        sb.AppendLine("   Ctrl+N/O/S   ใหม่ / เปิด / บันทึก • Ctrl+Shift+S บันทึกเป็น (บันทึกลง USB: เลือกไดรฟ์ USB)");
        sb.AppendLine("   Ctrl+Z / Y   ย้อนกลับ / ทำซ้ำ");
        sb.AppendLine("   Ctrl+A / D   เลือกทั้งผืน / ยกเลิกการเลือก");
        sb.AppendLine("   Ctrl+C / V   คัดลอก / วางที่ตำแหน่งเมาส์ • Delete ลบบล็อก");
        sb.AppendLine("   F1 ปุ่มลัด • F2 ตั้งค่าเครื่อง • F3 Feeder • F4 ตรวจสอบ");
        sb.AppendLine("   USB: เปิด = Ctrl+O แล้วเลือกไดรฟ์ 🔌 USB • บันทึก = Ctrl+Shift+S แล้วเลือกไดรฟ์ USB");
        Msg.Show(this, sb.ToString(), "ปุ่มลัด", mono: true);
    }

    void OnAbout(object sender, RoutedEventArgs e) =>
        Msg.Show(this, $"NtcWT Pattern Studio สำหรับ Windows — เวอร์ชัน {Theme.Version}\n\n" +
                       "ออกแบบลายและส่งออกไฟล์ .MD / .WAC ให้เครื่องทอ PaiLung NTC\n" +
                       "ตัวเข้ารหัสไฟล์ตรวจสอบกับไฟล์ต้นฉบับแล้วตรงกันทุกไบต์\n\n" +
                       "แจ้งปัญหา: บอกเลขเวอร์ชันนี้ด้วย (กด Ctrl+C เพื่อคัดลอกข้อความนี้)", "เกี่ยวกับ NtcWT", MessageBoxButton.OK, MessageBoxImage.Information);

    // ---- keyboard ------------------------------------------------------------------------

    void OnKey(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox or ComboBox) return;
        var mods = Keyboard.Modifiers;
        bool ctrl = mods.HasFlag(ModifierKeys.Control), shift = mods.HasFlag(ModifierKeys.Shift);

        if (ctrl)
        {
            switch (e.Key)
            {
                case Key.N: OnNew(null, null); break;
                case Key.O: OnOpen(null, null); break;
                case Key.S when shift: OnSaveAs(null, null); break;
                case Key.S: OnSave(null, null); break;
                case Key.Z when shift: OnRedo(null, null); break;
                case Key.Z when canvas.CancelPlacement(): break;
                case Key.Z: OnUndo(null, null); break;
                case Key.Y: OnRedo(null, null); break;
                case Key.C: OnCopy(null, null); break;
                case Key.V: OnPaste(null, null); break;
                case Key.A:
                    canvas.CancelPlacement();
                    editor.Selection = new SelectionRect(0, 0, editor.Width, editor.Height);
                    canvas.InvalidateVisual();
                    Say("เลือกทั้งผืน — Ctrl+C คัดลอก • Delete ลบ • Esc ยกเลิก");
                    break;
                case Key.D:
                    editor.Selection = null;
                    canvas.InvalidateVisual();
                    Say("ยกเลิกการเลือก");
                    break;
                case Key.W: CloseTab(activeTab); break;
                case Key.I: OnImportImage(null, null); break;
                case Key.Tab when tabs.Count > 1:
                    SwitchToTab((activeTab + (shift ? tabs.Count - 1 : 1)) % tabs.Count);
                    break;
                default: return;
            }
            e.Handled = true;
            return;
        }

        int pan = shift ? 10 : 1;
        switch (e.Key)
        {
            case Key.LeftShift or Key.RightShift: canvas.RefreshPlacement(); return;
            case Key.Space: canvas.SetSpace(true); break;
            case Key.Left: canvas.PanBy(-pan, 0); break;
            case Key.Right: canvas.PanBy(pan, 0); break;
            case Key.Up: canvas.PanBy(0, -pan); break;
            case Key.Down: canvas.PanBy(0, pan); break;
            case Key.F1: OnShortcuts(this, new RoutedEventArgs()); break;
            case Key.F2: OnMachine(null, null); break;
            case Key.F3: OnFeeders(null, null); break;
            case Key.F4: OnValidate(null, null); break;
            case Key.Delete: OnDeleteSelection(null, null); break;
            case Key.Escape when HomeHost.Visibility == Visibility.Visible:
                HideHome();
                break;
            case Key.Escape:
                if (!canvas.CancelPlacement() && editor.Selection != null)
                {
                    editor.Selection = null;
                    canvas.InvalidateVisual();
                    Say("ยกเลิกการเลือก");
                }
                break;
            case Key.X: SwapColors(); break;
            case Key.OemOpenBrackets: StepBrush(-1); break;
            case Key.OemCloseBrackets: StepBrush(1); break;
            case Key.OemPlus or Key.Add: OnZoomIn(null, null); break;
            case Key.OemMinus or Key.Subtract: OnZoomOut(null, null); break;
            case Key.B: SelectTool(Tool.Pencil); break;
            case Key.E: SelectTool(Tool.Eraser); break;
            case Key.L: SelectTool(Tool.Line); break;
            case Key.R: SelectTool(shift ? Tool.RectFill : Tool.Rect); break;
            case Key.O: SelectTool(shift ? Tool.EllipseFill : Tool.Ellipse); break;
            case Key.K: SelectTool(Tool.Diamond); break;
            case Key.G: SelectTool(Tool.Fill); break;
            case Key.D: SelectTool(Tool.Dither); break;
            case Key.M: SelectTool(Tool.Select); break;
            case Key.I: SelectTool(Tool.Picker); break;
            case Key.A: SelectTool(Tool.Replace); break;
            case Key.H: SelectTool(Tool.Pan); break;
            case Key.D0 or Key.NumPad0: OnFit(null, null); break;
            case >= Key.D1 and <= Key.D9 when !shift: PickCodeKey(e.Key - Key.D0); break;
            case >= Key.NumPad1 and <= Key.NumPad9: PickCodeKey(e.Key - Key.NumPad0); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---- preview panel ---------------------------------------------------------------------

    // A collapsed preview isn't redrawn on every stroke; opening it catches up.
    void OnPreviewPanelToggled(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) RefreshPreview();
    }

    void OnPreviewModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RefreshPreview();
    }
}
