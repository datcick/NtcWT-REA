using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NtcWT.Core;
using IOPath = System.IO.Path;
using ValidationResult = NtcWT.Core.ValidationResult;

namespace NtcWT.Desktop;

public partial class MainWindow : Window
{
    const int AutoCompileMaxCells = 400_000;
    const int MaxBrushSize = 99;

    internal static readonly IReadOnlyList<FilePickerFileType> OpenFileTypes =
    [
        new("ไฟล์ลายทั้งหมด")
        {
            Patterns =
            [
                "*.md", "*.MD", "*.wac", "*.WAC",
                "*.bmp", "*.BMP", "*.pcx", "*.PCX",
                "*.png", "*.PNG", "*.jpg", "*.JPG", "*.jpeg", "*.JPEG",
                "*.gif", "*.GIF", "*.webp", "*.WEBP",
            ],
        },
        new("ไฟล์เครื่องทอ (.MD / .WAC)") { Patterns = ["*.md", "*.MD", "*.wac", "*.WAC"] },
        new("รูปภาพ")
        {
            Patterns =
            [
                "*.bmp", "*.BMP", "*.pcx", "*.PCX",
                "*.png", "*.PNG", "*.jpg", "*.JPG", "*.jpeg", "*.JPEG",
                "*.gif", "*.GIF", "*.webp", "*.WEBP",
            ],
        },
        FilePickerFileTypes.All,
    ];

    internal static readonly IReadOnlyList<FilePickerFileType> ImageFileTypes =
    [
        new("รูปภาพ")
        {
            Patterns =
            [
                "*.png", "*.PNG", "*.jpg", "*.JPG", "*.jpeg", "*.JPEG",
                "*.bmp", "*.BMP", "*.gif", "*.GIF", "*.webp", "*.WEBP", "*.pcx", "*.PCX",
            ],
        },
        FilePickerFileTypes.All,
    ];

    static readonly IReadOnlyList<FilePickerFileType> SavePatternFileTypes =
    [
        new("ไฟล์เครื่องทอ .MD") { Patterns = ["*.md", "*.MD"] },
        new("ไฟล์เครื่องทอ .WAC") { Patterns = ["*.wac", "*.WAC"] },
    ];

    readonly Editor editor = new();
    readonly PatternCanvas canvas;
    readonly PreviewPane preview = new();
    readonly RulerControl topRuler;
    readonly RulerControl leftRuler;

    CompiledPattern? compiled;
    string? compileError;
    bool windowLoaded;
    bool closingConfirmed;
    PixelPoint? normalPosition;
    Size? normalSize;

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

    /// <remarks><c>--screenshot</c> is read once, in <see cref="ScreenshotPath"/> (MainWindow.Screenshot.cs).</remarks>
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
        // Dragged to a monitor with another scale (e.g. laptop 150% → external 100%): the size in DIPs may not change,
        // but the board and preview bitmaps must be redrawn at the new pixel count or the mouse no longer lines up.
        ScalingChanged += (_, _) =>
        {
            canvas.Render();
            RefreshPreview();
        };
        PreviewPanel.PropertyChanged += (_, e) =>
        {
            if (e.Property == Expander.IsExpandedProperty && windowLoaded) RefreshPreview();
        };

        BuildToolButtons();
        BuildBrushButtons();
        BuildColorStrip();
        BuildTileStrip();
        ShowToolOptions(editor.Tool);
        RestoreLayout();
        if (ScreenshotPath != null) PrepareScreenshotWindow();

        // Track normal window bounds so closing while Maximized still persists restore size/position.
        PositionChanged += (_, _) => TrackNormalBounds();
        Resized += (_, _) => TrackNormalBounds();

        // The pattern strip scrolls sideways with the mouse wheel (its scroll bar is hidden to fit the bar).
        TileScroll.AddHandler(PointerWheelChangedEvent, (_, e) =>
        {
            TileScroll.Offset = new Vector(Math.Max(0, TileScroll.Offset.X - e.Delta.Y * 40), TileScroll.Offset.Y);
            e.Handled = true;
        }, RoutingStrategies.Tunnel);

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
                string pickMessage = StatusMessage.Text ?? "";
                SelectTool(toolBeforePicker);
                Say($"{pickMessage} • กลับไปใช้{Tools.First(t => t.Tool == toolBeforePicker).Name}");
            }
        };
        SwatchFg.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(SwatchFg).Properties.IsLeftButtonPressed) SwapColors();
        };
        SwatchBg.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(SwatchBg).Properties.IsLeftButtonPressed) SwapColors();
        };

        // Tabs and the session on disk
        InitTabs();

        foreach (var mi in new[] { MenuRuler, MenuGrid, MenuSurround, MenuDim, MenuPanels })
        {
            mi.PropertyChanged += (_, e) =>
            {
                if (e.Property == MenuItem.IsCheckedProperty && windowLoaded && !syncingViewOptions)
                    OnViewOption(mi, new RoutedEventArgs());
            };
        }

        AddHandler(DragDrop.DragOverEvent, OnWindowDragOver);
        AddHandler(DragDrop.DropEvent, OnWindowDrop);

        Opened += OnLoaded;
        Closing += OnClosing;
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
    }

    // ---- window / panel layout memory and short notices --------------------------------------

    void TrackNormalBounds()
    {
        if (WindowState != WindowState.Normal) return;
        normalPosition = Position;
        if (ClientSize.Width >= MinWidth && ClientSize.Height >= MinHeight)
            normalSize = ClientSize;
    }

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
            w >= MinWidth && h >= MinHeight && Screens?.All is { Count: > 0 } screens)
        {
            // Only where the title bar is still visible on an attached display.
            var leftPt = new PixelPoint((int)l + 40, (int)t + 10);
            bool leftVisible = screens.Any(sc => sc.Bounds.Contains(leftPt));
            bool rightVisible = screens.Any(sc => sc.Bounds.Contains(new PixelPoint((int)(l + w * sc.Scaling) - 40, (int)t + 10)));
            if (leftVisible && rightVisible)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Position = new PixelPoint((int)l, (int)t);
                Width = w;
                Height = h;
                normalPosition = Position;
                normalSize = new Size(w, h);
            }
        }
        if (s.WindowMaximized) WindowState = WindowState.Maximized;
    }

    void SaveLayout()
    {
        var s = AppSettings.Current;
        var pos = WindowState == WindowState.Normal ? Position : normalPosition;
        var sz = WindowState == WindowState.Normal ? ClientSize : normalSize;
        if (pos is { } p && sz is { } z && z.Width >= MinWidth && z.Height >= MinHeight)
        {
            s.WindowLeft = p.X;
            s.WindowTop = p.Y;
            s.WindowWidth = z.Width;
            s.WindowHeight = z.Height;
        }
        s.WindowMaximized = WindowState == WindowState.Maximized;
        s.ShowPanels = MenuPanels.IsChecked == true;
        s.ShowRulers = MenuRuler.IsChecked == true;
        foreach (var (name, panel) in PanelExpanders()) s.Panels[name] = panel.IsExpanded;
        s.Save();
    }

    int toastGeneration;

    /// <summary>A short notice over the board that fades out by itself (the status bar keeps the full message).</summary>
    async void ShowToast(string text, bool ok = true)
    {
        int gen = ++toastGeneration;
        ToastText.Text = text;
        ToastText.Foreground = AppTheme.Text;
        ToastIcon.Content = Icons.Make(ok ? "saved" : "unsaved", 15);
        ToastIcon.Foreground = ok ? AppTheme.Success : AppTheme.Warning;
        Toast.IsVisible = true;
        await Dispatcher.UIThread.InvokeAsync(() => Toast.Opacity = 1, DispatcherPriority.Render);
        await Task.Delay(2500);
        if (gen != toastGeneration) return;
        Toast.Opacity = 0;
        await Task.Delay(400);
        if (gen == toastGeneration) Toast.IsVisible = false;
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
        ToolTip.SetTip(ZoomSlider, $"ซูม {canvas.ZoomText} (ล้อเมาส์ หรือ + / -)");
    }

    static string? FindFileArg(string[] args)
    {
        for (int i = 1; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--screenshot", StringComparison.OrdinalIgnoreCase))
            {
                i++;
                continue;
            }
            if (File.Exists(args[i])) return args[i];
        }
        return null;
    }

    async void OnLoaded(object? sender, EventArgs e)
    {
        windowLoaded = true;
        TrackNormalBounds();

        var args = Environment.GetCommandLineArgs();
        string ready = "พร้อมใช้งาน — คลิกซ้ายวาด • คลิกขวาดูดสีลบ • ล้อเมาส์ซูม • Space+ลาก หรือลูกศร เลื่อนจอ • F1 ดูปุ่มลัดทั้งหมด";
        // The work that was open last time (closed, crashed or power cut) comes back as tabs, without a question.
        // A screenshot run neither restores nor saves a session.
        bool restored = ScreenshotPath == null && RestoreSession();
        string? fileArg = FindFileArg(args);
        bool hasFileArg = fileArg != null;
        if (!restored) LoadInitialSample();
        if (fileArg != null) await OpenPathAsync(fileArg);

        if (restored && !hasFileArg) ApplyView(ActiveDoc); else canvas.FitView();
        ApplyViewOptions();
        Refresh();
        BuildTabStrip();
        Say(restoreNote ?? ready);
        if (startedWithSample && !hasFileArg) ShowHome();
        else canvas.Focus();

        if (ScreenshotPath != null) StartScreenshotAsync();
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
            home.ImportImage += () => _ = OnOpenImageAsync();
            home.Continue += HideHome;
            home.OpenRecent += async path =>
            {
                if (!File.Exists(path))
                {
                    await Msg.ShowAsync(this, $"ไม่พบไฟล์ {path}\n(ไฟล์ถูกย้าย/ลบ หรือแฟลชไดรฟ์ไม่ได้เสียบอยู่)", "เปิดไฟล์ไม่สำเร็จ",
                        MsgButtons.OK, MsgIcon.Warning);
                    return;
                }
                await OpenPathAsync(path);
            };
            HomeHost.Child = home;
            // Anything that puts a new document on the board (open, new, sample, drop, recovery) leaves the start page.
            editor.DesignReplaced += HideHome;
        }
        home.ShowRecent(AppSettings.Current.RecentFiles);
        HomeHost.IsVisible = true;
        Say("หน้าแรก — เลือกไฟล์ล่าสุด เปิดไฟล์ หรือเริ่มลายใหม่ • Esc = ไปที่กระดานวาด");
    }

    void HideHome()
    {
        if (!HomeHost.IsVisible) return;
        HomeHost.IsVisible = false;
        canvas.Focus();
        Dispatcher.UIThread.Post(() =>
        {
            canvas.FitView();
            Refresh();
        }, DispatcherPriority.Loaded);
    }

    void OnShowHome(object? sender, RoutedEventArgs e) => ShowHome();

    /// <summary>Writes the session right away (after an unexpected error); true if the open work was kept.</summary>
    public bool EmergencyBackup()
    {
        if (!tabs.Any(t => TabInfo(t).Dirty)) return false;
        try { return SaveSession(); }
        catch (Exception) { return false; }
    }

    // ---- building the panels -----------------------------------------------------------

    void BuildToolButtons()
    {
        foreach (var (name, keys, variants, gap) in ToolGroups)
        {
            if (gap) ToolGrid.Children.Add(new Border { Height = 1, Width = 24, Margin = new Thickness(0, 6, 0, 6), Background = AppTheme.Border });
            var tipText = new TextBlock();
            tipText.Inlines!.Add(new Run(name) { FontWeight = FontWeight.SemiBold });
            tipText.Inlines.Add(new Run($"   {keys}") { Foreground = AppTheme.TextSecondary });
            var tip = new StackPanel
            {
                Children =
                {
                    tipText,
                    new TextBlock
                    {
                        Text = ToolDescription(variants[0]),
                        Foreground = AppTheme.TextSecondary,
                        Margin = new Thickness(0, 3, 0, 0),
                        TextWrapping = TextWrapping.Wrap,
                        MaxWidth = 320,
                    },
                },
            };
            var b = new RadioButton
            {
                GroupName = "tools",
                Content = Icons.Make(IconOf(variants[0]), 18),
                IsChecked = variants.Contains(editor.Tool),
            };
            b.Classes.Add("tool");
            ToolTip.SetTip(b, tip);
            var group = variants;
            b.IsCheckedChanged += (_, _) =>
            {
                if (!selectingTool && b.IsChecked == true)
                    SelectTool(lastVariant.GetValueOrDefault(group[0], group[0]));
            };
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
                Content = $"{size}",
                GroupName = "brush",
                Width = 30,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 3, 0),
                IsChecked = size == 1,
            };
            b.Classes.Add("raised");
            ToolTip.SetTip(b, $"แปรง {size}×{size} เข็ม  ( [ เล็กลง • ] ใหญ่ขึ้น )");
            b.IsCheckedChanged += (_, _) =>
            {
                if (!syncingBrush && b.IsChecked == true) SetBrushSize(size);
            };
            brushButtons.Add(b);
            BrushGrid.Children.Add(b);
        }

        // Any size can be typed: Enter or leaving the box applies it, Esc puts the current size back.
        var minus = new Button { Content = "−", Width = 26, Padding = new Thickness(0), Margin = new Thickness(0, 0, 3, 0) };
        ToolTip.SetTip(minus, "เล็กลง 1 ( [ )");
        var plus = new Button { Content = "+", Width = 26, Padding = new Thickness(0), Margin = new Thickness(3, 0, 6, 0) };
        ToolTip.SetTip(plus, "ใหญ่ขึ้น 1 ( ] )");
        minus.Click += (_, _) => SetBrushSize(editor.BrushSize - 1);
        plus.Click += (_, _) => SetBrushSize(editor.BrushSize + 1);

        ToolTip.SetTip(brushSizeBox, $"พิมพ์ขนาดแปรง 1–{MaxBrushSize} เข็ม แล้วกด Enter");
        brushSizeBox.AddHandler(TextInputEvent, (_, e) =>
        {
            if (string.IsNullOrEmpty(e.Text) || !e.Text.All(char.IsAsciiDigit)) e.Handled = true;
        }, RoutingStrategies.Tunnel);
        brushSizeBox.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            if (e.Key == Key.Enter) ApplyTypedBrushSize(); else ShowBrushSize();
            canvas.Focus();
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        brushSizeBox.LostFocus += (_, _) => ApplyTypedBrushSize();
        brushSizeBox.GotFocus += (_, _) => Dispatcher.UIThread.Post(() => brushSizeBox.SelectAll());

        BrushPanel.Children.Add(minus);
        BrushPanel.Children.Add(brushSizeBox);
        BrushPanel.Children.Add(plus);
        BrushPanel.Children.Add(new TextBlock { Text = "เข็ม", VerticalAlignment = VerticalAlignment.Center, Foreground = AppTheme.TextSecondary });
        ShowBrushSize();
    }

    readonly TextBox brushSizeBox = new()
    {
        Width = 42,
        MinHeight = 26,
        MaxLength = 2,
        TextAlignment = TextAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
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
        string raw = (brushSizeBox.Text ?? "").Trim();
        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int size) && size >= 1)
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
        bool rect = tool is Tool.Rect or Tool.RectFill, ellipse = tool is Tool.Ellipse or Tool.EllipseFill;
        BrushOptions.IsVisible = tool is Tool.Pencil or Tool.Eraser or Tool.Dither;
        DitherOptions.IsVisible = tool == Tool.Dither;
        ShapeOptions.IsVisible = rect || ellipse;
        FillSourceOptions.IsVisible = tool is Tool.Fill or Tool.Replace or Tool.RectFill or Tool.EllipseFill or Tool.Diamond or Tool.Select;
        ContiguousOptions.IsVisible = tool is Tool.Fill or Tool.Replace;
        SelectOptions.IsVisible = tool == Tool.Select;
        WrapOptions.IsVisible = tool is not (Tool.Select or Tool.Picker or Tool.Pan);
        if (rect || ellipse)
        {
            ShapeOutline.Content = Icons.Make(rect ? "rect" : "ellipse", 15);
            ShapeFilled.Content = Icons.Make(rect ? "rect-fill" : "ellipse-fill", 15);
            ShapeOutline.IsChecked = tool is Tool.Rect or Tool.Ellipse;
            ShapeFilled.IsChecked = ShapeOutline.IsChecked != true;
        }
        ChkContiguous.IsChecked = tool != Tool.Replace;
        UpdateTileBarVisibility();
        OptionsToolIcon.Content = Icons.Make(entry.Icon, 18);
        OptionsToolName.Text = entry.FullName;
        ToolTip.SetTip(OptionsToolName, ToolDescription(tool));
    }

    void OnShapeStyle(object? sender, RoutedEventArgs e)
    {
        bool filled = ShapeFilled.IsChecked == true;
        SelectTool(editor.Tool is Tool.Rect or Tool.RectFill
            ? filled ? Tool.RectFill : Tool.Rect
            : filled ? Tool.EllipseFill : Tool.Ellipse);
    }

    void OnContiguousChanged(object? sender, RoutedEventArgs e)
    {
        bool contiguous = ChkContiguous.IsChecked == true;
        if (contiguous && editor.Tool == Tool.Replace) SelectTool(Tool.Fill);
        else if (!contiguous && editor.Tool == Tool.Fill) SelectTool(Tool.Replace);
    }

    // ---- fill patterns ----------------------------------------------------------------------

    readonly PatternTileLibrary tileLibrary = new(PatternTileLibrary.DefaultPath);
    int selectedTile = -1;
    bool fillWithTile;
    readonly List<Border> tileChips = [];

    void OnFillSource(object? sender, RoutedEventArgs e)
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
    /// The pattern strip belongs to the fill tool: filled shapes and the select tool show it only while
    /// "เติมด้วย: ลวดลาย" is chosen, so a pattern can still be picked for them.
    /// </summary>
    void UpdateTileBarVisibility()
    {
        bool fillTool = editor.Tool is Tool.Fill or Tool.Replace;
        bool usesPattern = fillWithTile && editor.Tool is Tool.RectFill or Tool.EllipseFill or Tool.Diamond or Tool.Select;
        TileBar.IsVisible = fillTool || usesPattern;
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
            tileChips[i].BorderBrush = on && fillWithTile ? AppTheme.Accent : on ? AppTheme.TextSecondary : AppTheme.Border;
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
                Foreground = AppTheme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
            });
            ApplyFillSource();
            return;
        }
        for (int i = 0; i < tileLibrary.Tiles.Count; i++)
        {
            var tile = tileLibrary.Tiles[i];
            int index = i;
            var image = new Image { Source = TileBitmap(tile, 30), Width = 30, Height = 30, Stretch = Stretch.None };
            RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
            var big = new Image { Source = TileBitmap(tile, 120), Width = 120, Height = 120, Stretch = Stretch.None, Margin = new Thickness(0, 6, 0, 0) };
            RenderOptions.SetBitmapInterpolationMode(big, BitmapInterpolationMode.None);

            var chip = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 0, 4, 0),
                Background = AppTheme.Back,
                BorderBrush = AppTheme.Border,
                BorderThickness = new Thickness(1),
                Cursor = HandCursors.Hand,
                Child = new Border { CornerRadius = new CornerRadius(3), ClipToBounds = true, Child = image },
            };
            ToolTip.SetTip(chip, new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = tile.Name, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = $"{tile.Width} × {tile.Height} เข็ม • คลิก = ใช้เทสี • คลิกขวา = เปลี่ยนชื่อ / ลบ", Foreground = AppTheme.TextSecondary },
                    big,
                },
            });
            chip.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(chip).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
                {
                    UseTile(index);
                    e.Handled = true;
                }
            };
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
        rename.Click += async (_, _) =>
        {
            var dlg = new TextDialog("เปลี่ยนชื่อลวดลาย", "ชื่อลวดลาย:", tileLibrary.Tiles[index].Name);
            if (await dlg.ShowDialog<bool>(this))
            {
                tileLibrary.Rename(index, dlg.Value);
                BuildTileStrip();
            }
        };
        var delete = new MenuItem { Header = "ลบลวดลาย" };
        delete.Click += async (_, _) =>
        {
            string name = tileLibrary.Tiles[index].Name;
            if (await Msg.ShowAsync(this, $"ลบลวดลาย \"{name}\"?\n(ลายที่เทไปแล้วบนกระดานไม่เปลี่ยน)", "ลบลวดลาย",
                    MsgButtons.OKCancel, MsgIcon.Question) != MsgResult.OK) return;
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

    async void OnSaveSelectionAsTile(object? sender, RoutedEventArgs? e)
    {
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
            await Msg.ShowAsync(this, problem, "บันทึกลวดลายไม่ได้", MsgButtons.OK, MsgIcon.Warning);
            return;
        }
        selectedTile = tileLibrary.Tiles.Count - 1;
        fillWithTile = true;
        BuildTileStrip();
        Dispatcher.UIThread.Post(() => TileScroll.Offset = new Vector(double.MaxValue, 0), DispatcherPriority.Loaded);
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
    static WriteableBitmap TileBitmap(PatternTile t, int px)
    {
        int side = Math.Max(t.Width, t.Height);
        double cellPx = side * 2 <= px ? px / (side * 2.0) : px / (double)side;
        var pixels = new int[px * px];
        for (int y = 0; y < px; y++)
            for (int x = 0; x < px; x++)
            {
                var (r, g, b) = Palette.Rgb(t.At((int)(x / cellPx), (int)(y / cellPx)));
                pixels[y * px + x] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
            }
        return BitmapHelper.FromArgbPixels(px, px, pixels);
    }

    void PickCodeKey(int code)
    {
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

    /// <summary>Digits that arrive as text instead of raw key presses (e.g. IME/Thai layout digits).</summary>
    void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (SystemDialogOpen) { e.Handled = true; return; }
        if (IsEditingText(e.Source) || string.IsNullOrEmpty(e.Text) || e.Text.Length != 1) return;
        char ch = e.Text[0];
        if (ch is >= '0' and <= '9')
        {
            if (ch == '0') OnFit(null, null); else PickCodeKey(ch - '0');
            e.Handled = true;
        }
    }

    void SwapColors()
    {
        (editor.ActiveCode, editor.EraseCode) = (editor.EraseCode, editor.ActiveCode);
        UpdateSwatches();
        Say($"สลับสี: สีวาด {editor.ActiveCode} • สีลบ {editor.EraseCode}");
    }

    void OnSwapColorsClick(object? sender, RoutedEventArgs e) => SwapColors();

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
                Text = code.ToString(),
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                Foreground = light ? Brushes.Black : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };

            var chip = new Border
            {
                Width = 34,
                Height = 28,
                Margin = new Thickness(0, 0, 4, 4),
                Background = BrushFor(code),
                CornerRadius = new CornerRadius(5),
                BorderBrush = AppTheme.Border,
                BorderThickness = new Thickness(1),
                Cursor = HandCursors.Hand,
                Child = txt,
            };
            ToolTip.SetTip(chip, $"รหัส {code}: {info.Name}\nคลิกซ้าย = สีวาด • คลิกขวา = สีลบ");
            chip.PointerPressed += (_, e) =>
            {
                var kind = e.GetCurrentPoint(chip).Properties.PointerUpdateKind;
                if (kind == PointerUpdateKind.LeftButtonPressed)
                {
                    PickCodeKey(code);
                    e.Handled = true;
                }
                else if (kind == PointerUpdateKind.RightButtonPressed)
                {
                    editor.EraseCode = code;
                    UpdateSwatches();
                    Say($"สีลบ: รหัส {code} — {info.Name}");
                    e.Handled = true;
                }
            };
            colorChips.Add(chip);
            if (code != Palette.Miss) ColorStrip.Children.Add(chip);
        }
    }

    void OnMissChipPressed(object? sender, PointerPressedEventArgs e)
    {
        var kind = e.GetCurrentPoint(MissChip).Properties.PointerUpdateKind;
        if (kind == PointerUpdateKind.LeftButtonPressed)
        {
            PickCodeKey(Palette.Miss);
            e.Handled = true;
        }
        else if (kind == PointerUpdateKind.RightButtonPressed)
        {
            editor.EraseCode = Palette.Miss;
            UpdateSwatches();
            Say("สีลบ: MISS (รหัส 9)");
            e.Handled = true;
        }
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
            selectionDropped = editor.Selection != null;
            editor.Selection = null;
        }
        editor.Tool = tool;
        var group = GroupOf(tool);
        lastVariant[group[0]] = tool;
        if (toolButtons.TryGetValue(tool, out var b))
        {
            if (group.Length > 1) b.Content = Icons.Make(IconOf(tool), 18);
            selectingTool = true;
            b.IsChecked = true;
            selectingTool = false;
        }
        canvas.Cursor = tool == Tool.Pan ? HandCursors.Open : HandCursors.Cross;
        canvas.InvalidateVisual();
        ShowToolOptions(tool);
        Say((selectionDropped ? "ยกเลิกส่วนที่เลือกแล้ว • " : "") + ToolHint(tool));
    }

    // ---- refresh ---------------------------------------------------------------------------

    void Say(string message) => StatusMessage.Text = message;

    void UpdateSwatches()
    {
        var usable = PatternFile.SurvivingCodes(editor.Doc);
        bool dropsCodes = PatternFile.DropsCodes(editor.Doc);

        if (!usable.Contains(editor.ActiveCode)) editor.ActiveCode = usable.FirstOrDefault(c => c != Palette.Miss, Palette.Miss);
        if (!usable.Contains(editor.EraseCode)) editor.EraseCode = Palette.Miss;

        SwatchFg.Background = BrushFor(editor.ActiveCode);
        FillColorChip.Background = SwatchFg.Background;
        SwatchBg.Background = BrushFor(editor.EraseCode);
        SwatchFgText.Text = $"สีวาด  {editor.ActiveCode} · {Palette.Codes[editor.ActiveCode].Name}";
        SwatchBgText.Text = $"สีลบ  {editor.EraseCode} · {Palette.Codes[editor.EraseCode].Name}";

        IBrush Ring(int code, IBrush normal) => code == editor.ActiveCode ? AppTheme.Text : code == editor.EraseCode ? AppTheme.Accent : normal;
        Thickness RingWidth(int code) => new(code == editor.ActiveCode || code == editor.EraseCode ? 2 : 1);
        for (int i = 0; i < colorChips.Count; i++)
        {
            colorChips[i].BorderBrush = Ring(i, AppTheme.Border);
            colorChips[i].BorderThickness = RingWidth(i);
            colorChips[i].IsVisible = usable.Contains((byte)i);
        }
        MissChip.BorderBrush = Ring(Palette.Miss, AppTheme.BorderStrong);
        MissChip.BorderThickness = RingWidth(Palette.Miss);
        SwatchBg.BorderBrush = AppTheme.Accent;

        if (dropsCodes)
        {
            PaletteModeNote.Text = "Mode 1: แสดงเฉพาะสีด้ายที่เครื่องถักได้ — TUCK ตั้งที่ตาราง Feeder (F3)";
            PaletteModeNote.IsVisible = true;
        }
        else
        {
            PaletteModeNote.Text = "";
            PaletteModeNote.IsVisible = false;
        }
    }

    public string GetDisplayFileName() =>
        editor.FilePath != null ? IOPath.GetFileName(editor.FilePath) : editor.Doc.Settings.PatternName;

    public void UpdateTitleAndInfo()
    {
        var s = editor.Doc.Settings;
        string name = GetDisplayFileName();
        Title = $"{(editor.Dirty ? "*" : "")}{name} — NtcWT Pattern Studio";
        StatusSize.Text = $"{editor.Width} × {editor.Height} เข็ม";
        UpdateZoomUi();
        StatusFile.Text = compiled != null ? $".MD {compiled.FileBytes.Length:N0} bytes" : "ยังไม่คอมไพล์";
        RawRowsNote.IsVisible = editor.Doc.RawRows;

        UpdateTabLabels();
        SavedIcon.Content = Icons.Make(editor.Dirty ? "unsaved" : "saved", 13);
        SavedText.Text = editor.Dirty ? "ยังไม่บันทึก" : "บันทึกแล้ว";
        var tone = editor.Dirty ? AppTheme.Warning : AppTheme.Success;
        SavedState.SetValue(TextElement.ForegroundProperty, tone);

        var rows = new List<(string Key, string Value, IBrush? Color)>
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
        else if (compileError != null) rows.Add(("คอมไพล์", compileError, AppTheme.Danger));

        InfoGrid.Children.Clear();
        InfoGrid.RowDefinitions.Clear();
        for (int i = 0; i < rows.Count; i++)
        {
            InfoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var key = new TextBlock { Text = rows[i].Key };
            key.Classes.Add("infokey");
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

        if ((long)editor.Width * editor.Height <= AutoCompileMaxCells) EnsureCompiled();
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
        if (!RightDock.IsVisible || !PreviewPanel.IsExpanded) return;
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

    void OnWindowDragOver(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.Contains(DataFormat.File))
        {
            e.DragEffects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    async void OnWindowDrop(object? sender, DragEventArgs e)
    {
        if (SystemDialogOpen) return;
        var files = e.DataTransfer.TryGetFiles();
        if (files == null) return;
        foreach (var item in files)
        {
            if (item.TryGetLocalPath() is { } localPath && File.Exists(localPath))
                await OpenPathAsync(localPath);
        }
    }

    void OnRecentFilesSubmenuOpened(object? sender, RoutedEventArgs e)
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
            var item = new MenuItem { Header = $"_{index++}. {IOPath.GetFileName(p)}" };
            ToolTip.SetTip(item, p);
            item.Click += async (_, _) =>
            {
                if (!File.Exists(p))
                {
                    await Msg.ShowAsync(this, $"ไม่พบไฟล์ {p}", "เปิดไฟล์ไม่สำเร็จ", MsgButtons.OK, MsgIcon.Warning);
                    return;
                }
                await OpenPathAsync(p);
            };
            MenuRecentFiles.Items.Add(item);
        }

        MenuRecentFiles.Items.Add(new Separator());
        var clearItem = new MenuItem { Header = "ล้างประวัติไฟล์ล่าสุด" };
        clearItem.Click += (_, _) => AppSettings.Current.ClearRecentFiles();
        MenuRecentFiles.Items.Add(clearItem);
    }

    async Task<bool> ConfirmDiscardAsync()
    {
        if (!editor.Dirty) return true;
        var r = await Msg.ShowAsync(this, "ลายนี้ยังไม่ได้บันทึก ต้องการบันทึกก่อนหรือไม่?", "NtcWT",
            MsgButtons.YesNoCancel, MsgIcon.Question);
        return r switch
        {
            MsgResult.Yes => await SaveAsync(editor.FilePath),
            MsgResult.No => true,
            _ => false,
        };
    }

    static string DefaultFolder(Environment.SpecialFolder preferred)
    {
        foreach (var f in new[] { Environment.GetFolderPath(preferred), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), AppContext.BaseDirectory })
            if (!string.IsNullOrEmpty(f) && Directory.Exists(f)) return f;
        return AppContext.BaseDirectory;
    }

    int systemDialogDepth;

    /// <summary>True while a file picker of the operating system is open (see <see cref="ShowSystemDialogAsync{T}"/>).</summary>
    internal bool SystemDialogOpen => systemDialogDepth > 0;

    /// <summary>
    /// Shows a file picker of the operating system with the main window locked. On Linux the picker (GTK / portal)
    /// is not always modal to our window, so without this the user could switch or close tabs while it is open and
    /// the save would then write the pattern of another tab under the chosen name. Callers still re-check the
    /// active tab afterwards (<see cref="StillOnTab"/>) in case something got through.
    /// </summary>
    async Task<T> ShowSystemDialogAsync<T>(Func<Task<T>> show)
    {
        var root = Content as Control;
        systemDialogDepth++;
        if (root != null) root.IsEnabled = false;
        try { return await show(); }
        finally
        {
            if (--systemDialogDepth == 0 && root != null) root.IsEnabled = true;
        }
    }

    /// <summary>
    /// After an await on a system dialog: false (with a message) when the tab that started the command is no longer
    /// the active one, so the command must not act on whatever tab is showing now.
    /// </summary>
    bool StillOnTab(DocTab started, string what)
    {
        if (ReferenceEquals(started, ActiveDoc)) return true;
        Say($"ยกเลิก{what} — แท็บที่ใช้อยู่เปลี่ยนไประหว่างเลือกไฟล์ ลองใหม่อีกครั้ง");
        ShowToast($"ยกเลิก{what}", ok: false);
        return false;
    }

    async Task<IStorageFolder?> StartFolderAsync(string? folder)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
        try { return await StorageProvider.TryGetFolderFromPathAsync(folder); }
        catch { return null; }
    }

    /// <summary>Picture → a new pattern in its own tab, sized to the picture to start with (same as opening it).</summary>
    async Task OnOpenImageAsync()
    {
        string? start = AppSettings.Current.LastImageFolder;
        if (start == null || !Directory.Exists(start)) start = DefaultFolder(Environment.SpecialFolder.MyPictures);
        var startFolder = await StartFolderAsync(start);
        var picked = await ShowSystemDialogAsync(() => StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "เปิดรูปภาพเป็นลายใหม่",
            SuggestedStartLocation = startFolder,
            AllowMultiple = false,
            FileTypeFilter = ImageFileTypes,
        }));
        if (picked.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
        AppSettings.Current.LastImageFolder = IOPath.GetDirectoryName(path);
        AppSettings.Current.Save();
        await OpenPathAsync(path);
    }

    /// <summary>
    /// Picture onto the current pattern at its own size (1 pixel = 1 stitch): the pattern keeps its size, the picture
    /// is placed where the user clicks, transparent pixels leave the stitches under them, and anything past the edge
    /// is cut off. Ctrl+Z undoes it; Ctrl+V puts another copy at the mouse.
    /// </summary>
    async void OnImportImage(object? sender, RoutedEventArgs? e)
    {
        string? start = AppSettings.Current.LastImageFolder;
        if (start == null || !Directory.Exists(start)) start = DefaultFolder(Environment.SpecialFolder.MyPictures);
        var tab = ActiveDoc;
        var startFolder = await StartFolderAsync(start);
        var picked = await ShowSystemDialogAsync(() => StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "นำเข้ารูปภาพลงในลายนี้ (ขนาดจริง)",
            SuggestedStartLocation = startFolder,
            AllowMultiple = false,
            FileTypeFilter = ImageFileTypes,
        }));
        if (picked.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
        if (!StillOnTab(tab, "การนำเข้า")) return;
        AppSettings.Current.LastImageFolder = IOPath.GetDirectoryName(path);
        AppSettings.Current.Save();
        string ext = IOPath.GetExtension(path).ToLowerInvariant();
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (ext is ".md" or ".wac" || (ext.Length == 0 && PatternThumbnail.LooksLikePattern(bytes)))
            {
                await OpenPathAsync(path);
                return;
            }
            var (w, h, bgra) = BitmapHelper.DecodePicture(ext, bytes);

            var importDlg = new ImportImageDialog(path, w, h, editor.Doc.Settings, bgra, placeOn: (editor.Width, editor.Height, 0, 0));
            if (!await importDlg.ShowDialog<bool>(this)) return;

            var picture = ImageCodecs.FromBgra(w, h, bgra, importDlg.AllowedCodes);
            var keep = new bool[w * h];
            bool anyTransparent = false;
            for (int i = 0; i < keep.Length; i++) { keep[i] = bgra[i * 4 + 3] >= 128; anyTransparent |= !keep[i]; }

            HideHome();
            string name = IOPath.GetFileName(path);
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
                                       or UnauthorizedAccessException or OverflowException)
        {
            await Msg.ShowAsync(this, $"นำเข้า {IOPath.GetFileName(path)} ไม่ได้:\n\n{ex.Message}", "NtcWT", MsgButtons.OK, MsgIcon.Warning);
        }
    }

    async void OnOpen(object? sender, RoutedEventArgs? e)
    {
        string? start = editor.FilePath != null ? IOPath.GetDirectoryName(editor.FilePath) : null;
        if (start == null || !Directory.Exists(start)) start = AppSettings.Current.LastOpenFolder;
        if (start == null || !Directory.Exists(start)) start = DefaultFolder(Environment.SpecialFolder.MyDocuments);

        var dlg = new PatternOpenWindow(start);
        if (!await dlg.ShowDialog<bool>(this) || dlg.FileName == null) return;
        AppSettings.Current.LastOpenFolder = IOPath.GetDirectoryName(dlg.FileName);
        AppSettings.Current.Save();
        await OpenPathAsync(dlg.FileName);
    }

    public async Task OpenPathAsync(string path)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            string ext = IOPath.GetExtension(path).ToLowerInvariant();
            string baseName = IOPath.GetFileNameWithoutExtension(path).ToUpperInvariant();

            if (ext is ".md" or ".wac" || (ext.Length == 0 && PatternThumbnail.LooksLikePattern(bytes)))
            {
                if (ActivateTabFor(path))
                {
                    Say($"{IOPath.GetFileName(path)} เปิดอยู่แล้วในแท็บนี้");
                    return;
                }
                var doc = PatternFile.Open(bytes);
                PrepareNewTab();
                editor.ReplaceDocument(doc, path);
                if (ScreenshotPath == null) AppSettings.Current.AddRecentFile(path);
                Say(doc.RawRows
                    ? $"เปิด {IOPath.GetFileName(path)} แบบแถวเครื่อง {doc.Design.Width}×{doc.Design.Height} (ไฟล์นี้แปลงกลับเป็นลายออกแบบไม่ได้ครบ จึงเปิดแบบแถวเครื่องเพื่อไม่ให้ข้อมูลหาย)"
                    : $"เปิด {IOPath.GetFileName(path)}: {doc.Design.Width}×{doc.Design.Height}, Mode {doc.Settings.Mode}, {doc.Settings.FeederCount} Feeder");
            }
            else
            {
                var s = editor.Doc.Settings.CloneForNewDesign();
                var (origW, origH, bgraBytes) = BitmapHelper.DecodePicture(ext, bytes);

                var importDlg = new ImportImageDialog(path, origW, origH, s, bgraBytes);
                if (!await importDlg.ShowDialog<bool>(this)) return;

                byte[] scaledBgra = ImageCodecs.ResizeBgra(origW, origH, bgraBytes, importDlg.TargetW, importDlg.TargetH, importDlg.SmoothScaling);
                var design = ImageCodecs.FromBgra(importDlg.TargetW, importDlg.TargetH, scaledBgra, importDlg.AllowedCodes);

                s.PatternName = MdSettings.ToHeaderName(baseName + ".MD");
                s.WacFormat = false;
                PrepareNewTab();
                editor.ReplaceDocument(new PatternDocument { Design = design, Settings = s }, null);
                editor.Dirty = true;
                if (ScreenshotPath == null) AppSettings.Current.AddRecentFile(path);
                Say($"นำเข้ารูป {IOPath.GetFileName(path)}: {design.Width}×{design.Height} เข็ม ({importDlg.AllowedCodes.Count} สี)");
            }
            canvas.FitView();
            Refresh();
        }
        catch (Exception ex) when (ex is IOException or MdFormatException or NotSupportedException or ArgumentException
                                       or UnauthorizedAccessException or OverflowException)
        {
            await Msg.ShowAsync(this, $"เปิดไฟล์ {IOPath.GetFileName(path)} ไม่ได้:\n\n{ex.Message}", "NtcWT", MsgButtons.OK, MsgIcon.Warning);
        }
    }

    async void OnSave(object? sender, RoutedEventArgs? e) => await SaveAsync(editor.FilePath);
    async void OnSaveAs(object? sender, RoutedEventArgs? e) => await SaveAsync(null);

    public async void OnEditHeaderNameQuick(object? sender, RoutedEventArgs e)
    {
        var dlg = new HeaderNameDialog(editor.Doc.Settings.PatternName, GetDisplayFileName());
        if (await dlg.ShowDialog<bool>(this))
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
        editor.HeaderNameExplicit ? editor.Doc.Settings.PatternName : MdSettings.ToHeaderName(IOPath.GetFileName(path));

    /// <summary>Saves .MD/.WAC after pre-flight check and header name verification. Returns false if cancelled or failed.</summary>
    public async Task<bool> SaveAsync(string? path, bool askOnWarnings = true)
    {
        bool isNew = path == null || !(path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".wac", StringComparison.OrdinalIgnoreCase));
        if (isNew)
        {
            var tab = ActiveDoc;
            string? dir = editor.FilePath != null ? IOPath.GetDirectoryName(editor.FilePath) : null;
            var startFolder = await StartFolderAsync(dir);
            string suggested = IOPath.GetFileNameWithoutExtension(editor.Doc.Settings.PatternName);
            var picked = await ShowSystemDialogAsync(() => StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "บันทึกไฟล์เครื่องทอ",
                SuggestedStartLocation = startFolder,
                SuggestedFileName = suggested,
                DefaultExtension = "MD",
                FileTypeChoices = SavePatternFileTypes,
            }));
            if (picked?.TryGetLocalPath() is not { } chosen) return false;
            if (!StillOnTab(tab, "การบันทึก")) return false;
            path = chosen;
            if (!OperatingSystem.IsWindows() && SystemRemovableDrives.Instance.IsRemovablePath(path))
            {
                string fileName = IOPath.GetFileName(path);
                string upperName = fileName.ToUpperInvariant();
                if (fileName != upperName && PatternFile.IsMachineFriendlyFileName(upperName))
                {
                    string upperPath = IOPath.Combine(IOPath.GetDirectoryName(path)!, upperName);
                    if (!File.Exists(upperPath) || File.Exists(path))
                        path = upperPath;
                }
            }
            if (!await ConfirmUsbFileNameAsync(path)) return false;

            var nameDlg = new HeaderNameDialog(HeaderNameFor(path), IOPath.GetFileName(path));
            if (!await nameDlg.ShowDialog<bool>(this)) return false;
            SetHeaderName(nameDlg.HeaderName);
        }

        return await SaveMachineFileAsync(path!, askOnWarnings);
    }

    /// <summary>
    /// On a flash drive, a file name longer than 8 letters + .MD, or with non-English letters, may not show on the
    /// machine. Warns and lets the user go back and pick another name.
    /// </summary>
    async Task<bool> ConfirmUsbFileNameAsync(string path)
    {
        if (!SystemRemovableDrives.Instance.IsRemovablePath(path)) return true;
        string name = IOPath.GetFileName(path);
        if (PatternFile.IsMachineFriendlyFileName(name)) return true;
        return await Msg.ShowAsync(this,
            $"กำลังบันทึกลงแฟลชไดรฟ์ด้วยชื่อ {name}\n\n" +
            "ชื่อไฟล์สำหรับเครื่องทอควรเป็นภาษาอังกฤษ/ตัวเลข ไม่มีช่องว่าง และยาวไม่เกิน 11 ตัวอักษรรวม .MD (เช่น ARGYLE01.MD) " +
            "ไม่เช่นนั้นเครื่องอาจอ่านชื่อไฟล์ไม่ได้\n\nบันทึกด้วยชื่อนี้ต่อหรือไม่?",
            "ชื่อไฟล์บน USB", MsgButtons.YesNo, MsgIcon.Warning) == MsgResult.Yes;
    }

    /// <summary>
    /// Writes the pattern as a machine file. With <paramref name="asCopy"/> (.WAC export) the working file,
    /// its path and its unsaved state are left as they were, so the next Ctrl+S still goes to the working file.
    /// </summary>
    public async Task<bool> SaveMachineFileAsync(string path, bool askOnWarnings = true, bool asCopy = false)
    {
        if (!await RunPreflightAsync(askOnWarnings)) return false;
        var doc = editor.Doc;
        string headerName = HeaderNameFor(path);
        string nameNote = $" • ชื่อในเครื่องทอ: {headerName}";
        bool isUsb = SystemRemovableDrives.Instance.IsRemovablePath(path);
        string usbNote = isUsb ? " • ถอด USB อย่างปลอดภัย (Eject) ก่อนดึงออกจากเครื่อง" : "";

        try
        {
            var result = PatternFile.SaveToFile(doc, path, headerName, editor.Dirty);
            if (!asCopy)
            {
                doc.Settings = result.Settings;
                editor.FilePath = path;
                editor.HeaderNameExplicit = true;
                editor.Dirty = false;
                compiled = result;
                AppSettings.Current.AddRecentFile(path);
                Refresh();
                SaveSession();
            }
            Say($"{(asCopy ? "บันทึกสำเนา" : "บันทึก")} {IOPath.GetFileName(path)} แล้ว ({result.FileBytes.Length:N0} bytes, " +
                $"เขียนลงไดรฟ์และตรวจไฟล์แล้ว) → {IOPath.GetDirectoryName(path)}{nameNote}{usbNote}");
            ShowToast($"{(asCopy ? "บันทึกสำเนา" : "บันทึก")} {IOPath.GetFileName(path)} แล้ว");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or MdFormatException or ArgumentException)
        {
            await Msg.ShowAsync(this, $"บันทึกไม่สำเร็จ (ไฟล์เดิมไม่ถูกแตะต้อง):\n\n{ex.Message}", "NtcWT", MsgButtons.OK, MsgIcon.Error);
            return false;
        }
    }

    ValidationResult Validate()
    {
        var s = editor.Doc.Settings;
        if (!editor.Doc.RawRows) return Validator.Validate(editor.D, s);
        var raw = s.Clone();
        raw.Mode = 3;
        raw.Needles = 0;
        return Validator.Validate(editor.D, raw);
    }

    async Task<bool> RunPreflightAsync(bool askOnWarnings)
    {
        var r = Validate();
        if (r.IsValid && (r.Warnings.Count == 0 || !askOnWarnings)) return true;

        var win = new PreflightWindow(this, editor, r, isSaveConfirmation: true);
        await win.ShowDialog<bool>(this);
        return win.ProceedWithSave;
    }

    async void OnValidate(object? sender, RoutedEventArgs? e)
    {
        var r = Validate();
        var win = new PreflightWindow(this, editor, r, isSaveConfirmation: false);
        await win.ShowDialog<bool>(this);
    }

    async void OnExport(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string fmt }) return;
        if (fmt != "WAC")
        {
            long repeat = fmt == "PNG3" ? 3L : 1L;
            long exportW = editor.Width * repeat, exportH = editor.Height * repeat;
            long pixels = exportW * exportH;
            if (pixels > ImageCodecs.MaxExportPixels)
            {
                await Msg.ShowAsync(this,
                    $"ลายใหญ่เกินกว่าจะส่งออกเป็นรูปภาพ ({exportW:N0}×{exportH:N0} = {pixels:N0} พิกเซล)\n" +
                    $"รองรับสูงสุด {ImageCodecs.MaxExportPixels:N0} พิกเซล",
                    "ส่งออกไม่สำเร็จ", MsgButtons.OK, MsgIcon.Warning);
                return;
            }
        }

        string baseName = IOPath.GetFileNameWithoutExtension(editor.Doc.Settings.PatternName);
        var (filter, defaultExt, name) = fmt switch
        {
            "WAC" => (new FilePickerFileType("ไฟล์ .WAC") { Patterns = ["*.wac", "*.WAC"] }, "WAC", baseName + ".WAC"),
            "BMP24" => (new FilePickerFileType("ภาพ BMP") { Patterns = ["*.bmp", "*.BMP"] }, "BMP", baseName + ".BMP"),
            "BMP8" => (new FilePickerFileType("ภาพ BMP") { Patterns = ["*.bmp", "*.BMP"] }, "BMP", baseName + "_8BIT.BMP"),
            "PNG" => (new FilePickerFileType("ภาพ PNG") { Patterns = ["*.png", "*.PNG"] }, "PNG", baseName + ".PNG"),
            "PNG3" => (new FilePickerFileType("ภาพ PNG") { Patterns = ["*.png", "*.PNG"] }, "PNG", baseName + "_3X3.PNG"),
            _ => (new FilePickerFileType("ไฟล์ PCX") { Patterns = ["*.pcx", "*.PCX"] }, "PCX", baseName + ".PCX"),
        };

        var tab = ActiveDoc;
        var picked = await ShowSystemDialogAsync(() => StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "ส่งออก",
            SuggestedFileName = name,
            DefaultExtension = defaultExt,
            FileTypeChoices = [filter, FilePickerFileTypes.All],
        }));
        if (picked?.TryGetLocalPath() is not { } exportPath) return;
        if (!StillOnTab(tab, "การส่งออก")) return;

        if (fmt == "WAC") { await SaveMachineFileAsync(exportPath, asCopy: true); return; }
        try
        {
            byte[] bytes = fmt switch
            {
                "BMP24" => ImageCodecs.EncodeBmp24(editor.D),
                "BMP8" => ImageCodecs.EncodeBmp8(editor.D),
                "PNG" => ImageCodecs.EncodePng(editor.D, 1),
                "PNG3" => ImageCodecs.EncodePng(editor.D, 3),
                _ => ImageCodecs.EncodePcx(editor.D),
            };
            File.WriteAllBytes(exportPath, bytes);
            Say($"ส่งออก {IOPath.GetFileName(exportPath)} แล้ว ({bytes.Length:N0} bytes)");
            ShowToast($"ส่งออก {IOPath.GetFileName(exportPath)} แล้ว");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or MdFormatException or OverflowException or OutOfMemoryException)
        {
            await Msg.ShowAsync(this, $"ส่งออกไม่สำเร็จ:\n\n{ex.Message}", "NtcWT", MsgButtons.OK, MsgIcon.Error);
        }
    }

    async void OnNew(object? sender, RoutedEventArgs? e)
    {
        var dlg = new SizeDialog("ลายใหม่ (แท็บใหม่)", editor.Width, editor.Height);
        if (!await dlg.ShowDialog<bool>(this)) return;
        var s = editor.Doc.Settings.CloneForNewDesign();
        s.PatternName = "NEW.MD";
        s.WacFormat = false;
        PrepareNewTab();
        editor.ReplaceDocument(new PatternDocument { Design = Design.Blank(dlg.W, dlg.H), Settings = s }, null);
        canvas.FitView();
        Refresh();
        Say($"สร้างลายใหม่ {dlg.W}×{dlg.H} เข็ม");
    }

    async void OnSamples(object? sender, RoutedEventArgs e)
    {
        var dlg = new ListDialog("ลายตัวอย่าง (แท็บใหม่)", "เลือกลายตัวอย่าง:", Editor.Samples.Select(s => s.Label));
        if (!await dlg.ShowDialog<bool>(this)) return;
        var (key, label) = Editor.Samples[dlg.SelectedIndex];
        PrepareNewTab();
        editor.LoadSample(key);
        canvas.FitView();
        Refresh();
        Say($"โหลด{label}");
    }

    void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (ScreenshotPath != null) return;
        if (closingConfirmed)
        {
            sessionTimer?.Stop();
            SaveLayout();
            return;
        }

        if (SaveSession() || !tabs.Any(t => TabInfo(t).Dirty))
        {
            sessionTimer?.Stop();
            SaveLayout();
            return;
        }

        e.Cancel = true;
        _ = ConfirmCloseAfterSessionFailureAsync();
    }

    async Task ConfirmCloseAfterSessionFailureAsync()
    {
        var r = await Msg.ShowAsync(this,
            "เก็บงานที่ยังไม่ได้บันทึกไว้เปิดครั้งหน้าไม่ได้ (เขียนลงดิสก์ไม่ได้)\n\nปิดโปรแกรมต่อไหม? งานที่ยังไม่บันทึกจะหาย",
            "NtcWT", MsgButtons.YesNo, MsgIcon.Warning);
        if (r == MsgResult.Yes)
        {
            closingConfirmed = true;
            Close();
        }
    }

    void OnExit(object? sender, RoutedEventArgs e) => Close();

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
        if (editor.Tool != Tool.Select) SelectTool(Tool.Select);
        canvas.BeginPlacePicture(block, null, (x, y, _) =>
                Say($"วาง {block.Width}×{block.Height} ที่ X {x}, Y {y} แล้ว — ยังเป็นส่วนที่เลือก: ลากข้างในกรอบเพื่อย้าย, ลากจุดจับเพื่อย่อ-ขยาย • Ctrl+Z = ยกเลิก"),
            grabX: block.Width / 2, grabY: block.Height / 2);
        Say($"บล็อก {block.Width}×{block.Height} ติดอยู่กับเมาส์ — คลิกตรงที่จะวาง • ล้อเมาส์ซูม / Space+ลาก เลื่อนจอ • Esc หรือคลิกขวา = ยกเลิก");
    }

    async void OnResizeSelection(object? sender, RoutedEventArgs? e)
    {
        if (editor.Selection is not { } s)
        {
            SelectTool(Tool.Select);
            Say("เลือกพื้นที่ก่อน แล้วลากจุดที่มุม/ขอบกรอบ หรือกด ย่อ-ขยาย... เพื่อพิมพ์ขนาด");
            return;
        }
        var dlg = new SizeDialog("ย่อ-ขยายส่วนที่เลือก", s.W, s.H);
        if (!await dlg.ShowDialog<bool>(this)) return;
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

    void OnShiftHalf(object? sender, RoutedEventArgs e) { editor.Shift(editor.Width / 2, editor.Height / 2); Say("เลื่อนลายครึ่งผืนแล้ว — รอยต่อเดิมอยู่กลางจอ"); }
    void OnFlipH(object? sender, RoutedEventArgs e) { editor.Flip(true); Say("กลับด้านซ้าย-ขวาแล้ว"); }
    void OnFlipV(object? sender, RoutedEventArgs e) { editor.Flip(false); Say("กลับด้านบน-ล่างแล้ว"); }

    async void OnResize(object? sender, RoutedEventArgs e)
    {
        var dlg = new SizeDialog("ปรับขนาดลาย", editor.Width, editor.Height);
        if (!await dlg.ShowDialog<bool>(this)) return;
        editor.Resize(dlg.W, dlg.H);
        canvas.CenterView();
        Say($"ปรับขนาดเป็น {dlg.W}×{dlg.H}");
    }

    async void OnClear(object? sender, RoutedEventArgs e)
    {
        if (await Msg.ShowAsync(this, "ล้างทั้งผืนเป็น MISS (รหัส 9)?", "NtcWT", MsgButtons.OKCancel, MsgIcon.Question) != MsgResult.OK) return;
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

    void OnCenter(object? sender, RoutedEventArgs e) => canvas.CenterView();

    void OnRulerCornerClick(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(RulerCorner).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
        {
            OnFit(null, null);
            e.Handled = true;
        }
    }

    bool syncingViewOptions;

    void OnViewOption(object? sender, RoutedEventArgs e)
    {
        if (!windowLoaded || syncingViewOptions) return;
        syncingViewOptions = true;
        ChkGrid.IsChecked = MenuGrid.IsChecked == true;
        ChkSurround.IsChecked = MenuSurround.IsChecked == true;
        ApplyViewOptions();
        syncingViewOptions = false;
    }

    void OnPanelViewOption(object? sender, RoutedEventArgs e)
    {
        if (!windowLoaded || syncingViewOptions) return;
        syncingViewOptions = true;
        MenuGrid.IsChecked = ChkGrid.IsChecked == true;
        MenuSurround.IsChecked = ChkSurround.IsChecked == true;
        ApplyViewOptions();
        syncingViewOptions = false;
    }

    void ApplyViewOptions()
    {
        canvas.ShowGrid = MenuGrid.IsChecked == true;
        canvas.Surround = MenuSurround.IsChecked == true;
        canvas.DimSurround = MenuDim.IsChecked == true;
        RightDock.IsVisible = MenuPanels.IsChecked == true;

        bool showRulers = MenuRuler.IsChecked == true;
        TopRulerHost.IsVisible = showRulers;
        LeftRulerHost.IsVisible = showRulers;
        RulerCorner.IsVisible = showRulers;

        if (ScreenshotPath == null)
        {
            AppSettings.Current.ShowRulers = showRulers;
            AppSettings.Current.Save();
        }

        canvas.Render();
        topRuler.InvalidateVisual();
        leftRuler.InvalidateVisual();
        RefreshPreview();
    }

    void OnWrapChanged(object? sender, RoutedEventArgs e)
    {
        if (!windowLoaded) return;
        editor.WrapAround = ChkWrap.IsChecked == true;
        Say(editor.WrapAround ? "วาดทะลุขอบ: เปิด (ลายต่อเนื่องไร้รอยต่อ)" : "วาดทะลุขอบ: ปิด");
    }

    void OnDitherChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!windowLoaded) return;
        editor.Dither = (DitherMode)Math.Max(0, DitherBox.SelectedIndex);
    }

    async void OnMachine(object? sender, RoutedEventArgs? e)
    {
        var dlg = new MachineWindow(editor);
        if (await dlg.ShowDialog<bool>(this))
        {
            compiled = null;
            canvas.CenterView();
            Refresh();
        }
    }

    async void OnFeeders(object? sender, RoutedEventArgs? e)
    {
        var dlg = new FeederWindow(editor);
        if (await dlg.ShowDialog<bool>(this))
        {
            compiled = null;
            Refresh();
        }
    }

    async void OnShortcuts(object? sender, RoutedEventArgs e)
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
        sb.AppendLine("   USB: เปิด = Ctrl+O แล้วเลือกไดรฟ์ USB • บันทึก = Ctrl+Shift+S แล้วเลือกไดรฟ์ USB");
        await Msg.ShowAsync(this, sb.ToString(), "ปุ่มลัด", mono: true);
    }

    async void OnAbout(object? sender, RoutedEventArgs e) =>
        await Msg.ShowAsync(this, $"NtcWT Pattern Studio สำหรับ {AppTheme.PlatformLabel} — เวอร์ชัน {AppTheme.Version}\n\n" +
                       "ออกแบบลายและส่งออกไฟล์ .MD / .WAC ให้เครื่องทอ PaiLung NTC\n" +
                       "ตัวเข้ารหัสไฟล์ตรวจสอบกับไฟล์ต้นฉบับแล้วตรงกันทุกไบต์\n\n" +
                       "แจ้งปัญหา: บอกเลขเวอร์ชันนี้ด้วย (กด Ctrl+C เพื่อคัดลอกข้อความนี้)", "เกี่ยวกับ NtcWT",
            MsgButtons.OK, MsgIcon.Information);

    // ---- keyboard ------------------------------------------------------------------------

    static bool IsEditingText(object? source) =>
        source is Visual v && (v.FindAncestorOfType<TextBox>(includeSelf: true) != null ||
                               v.FindAncestorOfType<ComboBox>(includeSelf: true) != null);

    void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space || e.PhysicalKey == PhysicalKey.Space) canvas.SetSpace(false);
        if (e.Key is Key.LeftShift or Key.RightShift) canvas.SetShift(false);
    }

    void OnKey(object? sender, KeyEventArgs e)
    {
        if (SystemDialogOpen) { e.Handled = true; return; }
        if (IsEditingText(e.Source)) return;
        var mods = e.KeyModifiers;
        bool ctrl = mods.HasFlag(KeyModifiers.Control), shift = mods.HasFlag(KeyModifiers.Shift);

        if (ctrl)
        {
            switch (e.PhysicalKey)
            {
                case PhysicalKey.N: OnNew(null, null); break;
                case PhysicalKey.O: OnOpen(null, null); break;
                case PhysicalKey.S when shift: OnSaveAs(null, null); break;
                case PhysicalKey.S: OnSave(null, null); break;
                case PhysicalKey.Z when shift: OnRedo(null, null); break;
                case PhysicalKey.Z when canvas.CancelPlacement(): break;
                case PhysicalKey.Z: OnUndo(null, null); break;
                case PhysicalKey.Y: OnRedo(null, null); break;
                case PhysicalKey.C: OnCopy(null, null); break;
                case PhysicalKey.V: OnPaste(null, null); break;
                case PhysicalKey.A:
                    canvas.CancelPlacement();
                    editor.Selection = new SelectionRect(0, 0, editor.Width, editor.Height);
                    canvas.InvalidateVisual();
                    Say("เลือกทั้งผืน — Ctrl+C คัดลอก • Delete ลบ • Esc ยกเลิก");
                    break;
                case PhysicalKey.D:
                    editor.Selection = null;
                    canvas.InvalidateVisual();
                    Say("ยกเลิกการเลือก");
                    break;
                case PhysicalKey.W: OnCloseTab(null, null); break;
                case PhysicalKey.I: OnImportImage(null, null); break;
                case PhysicalKey.Tab when tabs.Count > 1:
                    SwitchToTab((activeTab + (shift ? tabs.Count - 1 : 1)) % tabs.Count);
                    break;
                default:
                    if (e.Key == Key.Tab && tabs.Count > 1)
                        SwitchToTab((activeTab + (shift ? tabs.Count - 1 : 1)) % tabs.Count);
                    else
                        return;
                    break;
            }
            e.Handled = true;
            return;
        }

        if (e.Key is Key.LeftShift or Key.RightShift)
        {
            canvas.SetShift(true);
            return;
        }

        int pan = shift ? 10 : 1;
        switch (e.Key)
        {
            case Key.Space: canvas.SetSpace(true); e.Handled = true; return;
            case Key.Left: canvas.PanBy(-pan, 0); e.Handled = true; return;
            case Key.Right: canvas.PanBy(pan, 0); e.Handled = true; return;
            case Key.Up: canvas.PanBy(0, -pan); e.Handled = true; return;
            case Key.Down: canvas.PanBy(0, pan); e.Handled = true; return;
            case Key.F1: OnShortcuts(this, new RoutedEventArgs()); e.Handled = true; return;
            case Key.F2: OnMachine(null, null); e.Handled = true; return;
            case Key.F3: OnFeeders(null, null); e.Handled = true; return;
            case Key.F4: OnValidate(null, null); e.Handled = true; return;
            case Key.Delete: OnDeleteSelection(null, null); e.Handled = true; return;
            case Key.Escape when HomeHost.IsVisible:
                HideHome();
                e.Handled = true;
                return;
            case Key.Escape:
                if (!canvas.CancelPlacement() && editor.Selection != null)
                {
                    editor.Selection = null;
                    canvas.InvalidateVisual();
                    Say("ยกเลิกการเลือก");
                }
                e.Handled = true;
                return;
            case Key.Add: OnZoomIn(null, null); e.Handled = true; return;
            case Key.Subtract: OnZoomOut(null, null); e.Handled = true; return;
            case Key.NumPad0: OnFit(null, null); e.Handled = true; return;
            case >= Key.NumPad1 and <= Key.NumPad9:
                PickCodeKey(e.Key - Key.NumPad0);
                e.Handled = true;
                return;
        }

        // Physical US-layout key match lets Thai/non-Latin keyboard layouts still invoke tools and color keys.
        switch (e.PhysicalKey)
        {
            case PhysicalKey.X: SwapColors(); break;
            case PhysicalKey.BracketLeft: StepBrush(-1); break;
            case PhysicalKey.BracketRight: StepBrush(1); break;
            case PhysicalKey.Equal: OnZoomIn(null, null); break;
            case PhysicalKey.Minus: OnZoomOut(null, null); break;
            case PhysicalKey.B: SelectTool(Tool.Pencil); break;
            case PhysicalKey.E: SelectTool(Tool.Eraser); break;
            case PhysicalKey.L: SelectTool(Tool.Line); break;
            case PhysicalKey.R: SelectTool(shift ? Tool.RectFill : Tool.Rect); break;
            case PhysicalKey.O: SelectTool(shift ? Tool.EllipseFill : Tool.Ellipse); break;
            case PhysicalKey.K: SelectTool(Tool.Diamond); break;
            case PhysicalKey.G: SelectTool(Tool.Fill); break;
            case PhysicalKey.D: SelectTool(Tool.Dither); break;
            case PhysicalKey.M: SelectTool(Tool.Select); break;
            case PhysicalKey.I: SelectTool(Tool.Picker); break;
            case PhysicalKey.A: SelectTool(Tool.Replace); break;
            case PhysicalKey.H: SelectTool(Tool.Pan); break;
            case PhysicalKey.Digit0 when !shift: OnFit(null, null); break;
            case >= PhysicalKey.Digit1 and <= PhysicalKey.Digit9 when !shift:
                PickCodeKey(e.PhysicalKey - PhysicalKey.Digit0);
                break;
            default:
                // Fallback to logical Key if PhysicalKey wasn't reported (e.g. some Wayland/remote X11 setups).
                if (!HandleLogicalKeyShortcut(e.Key, shift)) return;
                break;
        }
        e.Handled = true;
    }

    bool HandleLogicalKeyShortcut(Key key, bool shift)
    {
        switch (key)
        {
            case Key.X: SwapColors(); break;
            case Key.OemOpenBrackets: StepBrush(-1); break;
            case Key.OemCloseBrackets: StepBrush(1); break;
            case Key.OemPlus: OnZoomIn(null, null); break;
            case Key.OemMinus: OnZoomOut(null, null); break;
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
            case Key.D0 when !shift: OnFit(null, null); break;
            case >= Key.D1 and <= Key.D9 when !shift: PickCodeKey(key - Key.D0); break;
            default: return false;
        }
        return true;
    }

    // ---- preview panel ---------------------------------------------------------------------

    void OnPreviewModeChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (windowLoaded) RefreshPreview();
    }
}
