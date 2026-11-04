using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
    readonly DispatcherTimer autoSaveTimer;

    CompiledPattern? compiled;
    string? compileError;

    static readonly (Tool Tool, string Icon, string Name, string Key, string FullName)[] Tools =
    [
        (Tool.Pencil, "✏", "ดินสอ", "B", "✏ ดินสอ"),
        (Tool.Eraser, "⌫", "ยางลบ", "E", "⌫ ยางลบ"),
        (Tool.Line, "╱", "เส้นตรง", "L", "╱ เส้นตรง"),
        (Tool.Fill, "▼", "เทสี", "G", "▼ เทสี"),
        (Tool.Rect, "▭", "สี่เหลี่ยม", "R", "▭ สี่เหลี่ยม"),
        (Tool.RectFill, "■", "ทึบ", "Shift+R", "■ สี่เหลี่ยมทึบ"),
        (Tool.Ellipse, "◯", "วงรี", "O", "◯ วงรี"),
        (Tool.EllipseFill, "●", "ทึบ", "Shift+O", "● วงรีทึบ"),
        (Tool.Diamond, "◆", "ข้าวหลาม", "K", "◆ ข้าวหลามตัด"),
        (Tool.Dither, "▦", "Dither", "D", "▦ Dither"),
        (Tool.Select, "⬚", "เลือก", "M", "⬚ เลือกบล็อก"),
        (Tool.Picker, "⊙", "ดูดสี", "I", "⊙ ดูดสี"),
        (Tool.Replace, "⇄", "แทนที่", "A", "⇄ แทนที่สี"),
        (Tool.Pan, "✋", "เลื่อนจอ", "H / Space", "✋ เลื่อนจอ"),
    ];

    const string PlaceHint = "คลิกจุดแรก → เลื่อน/ซูมได้อิสระ (ล้อเมาส์, Space+ลาก, ลูกศร, ชี้ขอบจอ) → คลิกจุดที่สอง • Shift = จัตุรัส/แนวตรง • Esc/คลิกขวา = ยกเลิก";

    static string ToolHint(Tool t) => t switch
    {
        Tool.Pencil => "ดินสอ: คลิกค้างแล้วลากเพื่อวาด • [ ] เปลี่ยนขนาดแปรง • คลิกขวา = ดูดสีเป็นสีลบ",
        Tool.Eraser => "ยางลบ: ลากเพื่อลบเป็นสีลบ (ปกติ MISS) • [ ] เปลี่ยนขนาดแปรง",
        Tool.Dither => "Dither: ลากเพื่อวาดสลับเข็มตามลายที่เลือกด้านซ้าย",
        Tool.Fill => "เทสี: คลิกพื้นที่ที่ต้องการเทสีวาด",
        Tool.Replace => "แทนที่สี: คลิกสีที่ต้องการ แล้วสีนั้นทั้งผืนจะเปลี่ยนเป็นสีวาด",
        Tool.Picker => "ดูดสี: คลิกเพื่อใช้สีนั้นเป็นสีวาด แล้วกลับไปใช้เครื่องมือเดิมทันที (คลิกขวาบนกระดานด้วยเครื่องมือใดก็ได้ = ดูดเป็นสีลบ)",
        Tool.Pan => "เลื่อนจอ: ลากเพื่อเลื่อน (ใช้ Space ค้างหรือปุ่มกลางเมาส์ได้ในทุกเครื่องมือ)",
        Tool.Select => "เลือกบล็อก: " + PlaceHint + " • Ctrl+A เลือกทั้งผืน",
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
            StatusZoom.Text = $"ซูม: {canvas.Zoom} px ({canvas.Zoom * 100 / 12}%)";
        };

        PreviewHost.Child = preview;
        preview.SizeChanged += (_, _) => RefreshPreview();

        BuildToolButtons();
        BuildBrushButtons();
        BuildColorStrip();

        editor.Changed += () => { compiled = null; Refresh(); };
        canvas.CursorMoved += (x, y) => StatusCoord.Text = $"X: {x}  Y: {y}";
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

        // Crash backup of unsaved work (interval from settings, 60 s by default)
        autoSaveTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromSeconds(AppSettings.Current.AutoSaveIntervalSeconds),
        };
        autoSaveTimer.Tick += OnAutoSaveTick;
        autoSaveTimer.Start();

        Loaded += OnLoaded;
        Closing += OnClosing;
        PreviewKeyDown += OnKey;
        PreviewTextInput += OnTextInput;
        PreviewKeyUp += (_, e) =>
        {
            if (e.Key == Key.Space) canvas.SetSpace(false);
            if (e.Key is Key.LeftShift or Key.RightShift) canvas.RefreshPlacement();
        };
        CanvasArea.SizeChanged += (_, _) => KeepPreviewInside();
    }

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        var args = Environment.GetCommandLineArgs();
        string ready = "พร้อมใช้งาน — คลิกซ้ายวาด • คลิกขวาดูดสีลบ • ล้อเมาส์ซูม • Space+ลาก หรือลูกศร เลื่อนจอ • F1 ดูปุ่มลัดทั้งหมด";
        if (args.Length > 1 && File.Exists(args[1]))
        {
            OpenPath(args[1]);
        }
        else if (AutoSaveStore.Default.FindOrphans() is { Count: > 0 } orphans)
        {
            // Backups of copies that are still running are not orphans, so a second window never takes the first one's work.
            var (backup, backupFile) = orphans[0];
            string orig = backup.OriginalFilePath != null ? Path.GetFileName(backup.OriginalFilePath) : backup.Settings.PatternName;
            var r = MessageBox.Show(this,
                $"พบงานที่บันทึกสำรองอัตโนมัติค้างอยู่จากการใช้งานก่อนหน้า:\n\n" +
                $"• ลาย: {orig} ({backup.Width} × {backup.Height} เข็ม)\n" +
                $"• บันทึกเมื่อ: {backup.SavedAt:yyyy-MM-dd HH:mm:ss}\n\n" +
                $"ต้องการกู้งานที่สำรองไว้คืนหรือไม่?" +
                (orphans.Count > 1 ? $"\n\n(มีงานสำรองอีก {orphans.Count - 1} รายการ จะถามอีกครั้งเมื่อเปิดโปรแกรมครั้งถัดไป)" : ""),
                "กู้งานสำรองอัตโนมัติ (Autosave Recovery)",
                MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (r == MessageBoxResult.Yes)
            {
                // Opens as an untitled, unsaved pattern: saving asks where to write it instead of silently
                // replacing the original file. The backup becomes this window's and stays until the work is saved
                // or the window closes.
                AutoSaveStore.Default.Adopt(backupFile);
                editor.ReplaceDocument(backup.ToDocument(), null);
                editor.HeaderNameExplicit = backup.OriginalFilePath != null;
                editor.Dirty = true;
                ready = backup.OriginalFilePath != null
                    ? $"กู้งานคืนแล้ว (มาจาก {backup.OriginalFilePath}) — ยังไม่ได้บันทึก กด Ctrl+S เพื่อเลือกที่บันทึก"
                    : "กู้งานคืนแล้ว — ยังไม่ได้บันทึก กด Ctrl+S เพื่อเลือกที่บันทึก";
            }
            else
            {
                AutoSaveStore.Default.Discard(backupFile);
                LoadInitialSample();
            }
        }
        else
        {
            LoadInitialSample();
        }

        Canvas.SetLeft(PreviewWindow, CanvasArea.ActualWidth - PreviewWindow.Width - 12);
        canvas.FitView();
        ApplyViewOptions();
        Refresh();
        Say(ready);
    }

    void LoadInitialSample()
    {
        editor.LoadSample("jacquard-3c");
        editor.Dirty = false;
    }

    void OnAutoSaveTick(object? sender, EventArgs e)
    {
        if (editor.Dirty && editor.Width > 0 && editor.Height > 0)
        {
            AutoSaveStore.Default.Save(editor.Doc, editor.FilePath);
        }
    }

    /// <summary>Writes the crash backup right away (after an unexpected error); true if unsaved work was backed up.</summary>
    public bool EmergencyBackup()
    {
        if (!editor.Dirty || editor.Width <= 0 || editor.Height <= 0) return false;
        // The error may have left the document half-changed; whatever can be written beats losing the work.
        try { return AutoSaveStore.Default.Save(editor.Doc, editor.FilePath); }
        catch (Exception) { return false; }
    }

    // ---- building the panels -----------------------------------------------------------

    void BuildToolButtons()
    {
        foreach (var (tool, icon, name, key, fullName) in Tools)
        {
            var keyText = new TextBlock
            {
                Text = key.Split(' ')[0].Replace("Shift+", "⇧"),
                Foreground = Brushes.Gray,
                FontSize = 10,
                Margin = new Thickness(2, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(keyText, Dock.Right);

            var iconText = new TextBlock
            {
                Text = icon,
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Margin = new Thickness(0, 0, 3, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(iconText, Dock.Left);

            var labelText = new TextBlock
            {
                Text = name,
                TextTrimming = TextTrimming.None,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 11,
            };

            var content = new DockPanel { LastChildFill = true };
            content.Children.Add(keyText);
            content.Children.Add(iconText);
            content.Children.Add(labelText);

            var b = new RadioButton
            {
                Content = content,
                Style = (Style)FindResource("ToolButton"),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                ToolTip = $"{fullName} ({key})\n{ToolHint(tool)}",
                IsChecked = tool == editor.Tool,
            };
            b.Checked += (_, _) => SelectTool(tool);
            toolButtons[tool] = b;
            ToolGrid.Children.Add(b);
        }
    }

    void BuildBrushButtons()
    {
        foreach (int size in BrushSizes)
        {
            var b = new RadioButton
            {
                Content = $"{size}", GroupName = "brush", Style = (Style)FindResource("RaisedButton"),
                Margin = new Thickness(1), IsChecked = size == 1, ToolTip = $"แปรง {size}×{size} เข็ม  ( [ เล็กลง • ] ใหญ่ขึ้น )",
            };
            b.Checked += (_, _) => { editor.BrushSize = size; canvas.InvalidateVisual(); Say($"ขนาดแปรง {size}×{size}"); };
            brushButtons.Add(b);
            BrushGrid.Children.Add(b);
        }
    }

    void StepBrush(int delta)
    {
        int i = Math.Clamp(Array.IndexOf(BrushSizes, editor.BrushSize) + delta, 0, BrushSizes.Length - 1);
        brushButtons[i].IsChecked = true;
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
                Text = code.ToString(), FontSize = 10, FontWeight = FontWeights.Bold,
                Foreground = light ? Brushes.Black : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };

            var chip = new Border
            {
                Width = 24, Height = 24, Margin = new Thickness(1), Background = BrushFor(code),
                BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                ToolTip = $"รหัส {code}: {info.Name}\nคลิกซ้าย = สีวาด • คลิกขวา = สีลบ",
                Child = txt,
            };
            chip.MouseLeftButtonDown += (_, _) => PickCodeKey(code);
            chip.MouseRightButtonDown += (_, _) => { editor.EraseCode = code; UpdateSwatches(); Say($"สีลบ: รหัส {code} — {info.Name}"); };
            colorChips.Add(chip); // indexed by code, so MISS keeps its slot even though it isn't shown here
            // MISS has its own button (MissChip) next to the colour swatches.
            if (code != Palette.Miss) ColorStrip.Items.Add(chip);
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
        if (editor.Tool != tool) canvas.CancelPlacement();
        editor.Tool = tool;
        if (toolButtons.TryGetValue(tool, out var b) && b.IsChecked != true) b.IsChecked = true;
        canvas.Cursor = tool == Tool.Pan ? Cursors.Hand : Cursors.Cross;
        canvas.InvalidateVisual();
        Say(ToolHint(tool));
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
        SwatchBg.Background = BrushFor(editor.EraseCode);

        for (int i = 0; i < colorChips.Count; i++)
        {
            colorChips[i].BorderBrush = i == editor.ActiveCode ? Brushes.Yellow : i == editor.EraseCode ? Brushes.White : Brushes.Black;
            colorChips[i].BorderThickness = new Thickness(i == editor.ActiveCode || i == editor.EraseCode ? 2 : 1);
            colorChips[i].Visibility = usable.Contains((byte)i) ? Visibility.Visible : Visibility.Collapsed;
        }
        bool missActive = editor.ActiveCode == Palette.Miss, missErase = editor.EraseCode == Palette.Miss;
        MissChip.BorderBrush = missActive ? Brushes.Yellow : missErase ? Brushes.White : Brushes.Black;
        MissChip.BorderThickness = new Thickness(missActive || missErase ? 2 : 1);

        if (dropsCodes)
        {
            PaletteModeNote.Text = "Mode 1: แสดงเฉพาะสีด้ายที่เครื่องถักได้ • TUCK ตั้งที่ตาราง Feeder (F3)";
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
        StatusZoom.Text = $"ซูม: {canvas.Zoom} px ({canvas.Zoom * 100 / 12}%)";
        StatusFile.Text = compiled != null ? $".MD {compiled.FileBytes.Length:N0} bytes" : "(ยังไม่คอมไพล์)";
        RawRowsNote.Visibility = editor.Doc.RawRows ? Visibility.Visible : Visibility.Collapsed;

        var sb = new StringBuilder();
        sb.AppendLine($"ชื่อไฟล์ {name}");
        sb.AppendLine($"ชื่อเครื่อง {s.PatternName}");
        sb.AppendLine($"ขนาด    {editor.Width} × {editor.Height}");
        sb.AppendLine($"Mode    {s.Mode}{(editor.Doc.RawRows ? " (แถวเครื่อง)" : "")}");
        sb.AppendLine($"Gauge   {s.Gauge}G");
        sb.AppendLine($"Needles {s.Needles}");
        sb.AppendLine($"Feeders {s.FeederCount}");
        if (compiled != null)
        {
            sb.AppendLine($"Storage {compiled.Width} × {compiled.Height}");
            sb.Append($"ไฟล์    {compiled.FileBytes.Length:N0} B");
        }
        else if (compileError != null) sb.Append($"⚠ {compileError}");
        InfoText.Text = sb.ToString();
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
        if (PreviewWindow.Visibility != Visibility.Visible) return;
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
        StatusCoord.Text = $"X: {x}  Y: {y}";
        Say($"กระโดดไปยังพิกัด X={x}, Y={y}");
    }

    // ---- files & Drag-and-Drop -------------------------------------------------------------

    const string OpenFilter = "ไฟล์ลายทั้งหมด|*.md;*.wac;*.bmp;*.pcx;*.png;*.jpg;*.jpeg;*.gif;*.tif;*.tiff|" +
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
            if (files.Length > 0 && File.Exists(files[0]))
            {
                if (!ConfirmDiscard()) return;
                OpenPath(files[0]);
            }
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
                    MessageBox.Show(this, $"ไม่พบไฟล์ {p}", "เปิดไฟล์ไม่สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (!ConfirmDiscard()) return;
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
        var r = MessageBox.Show(this, "ลายนี้ยังไม่ได้บันทึก ต้องการบันทึกก่อนหรือไม่?", "NtcWT",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return r switch { MessageBoxResult.Yes => Save(editor.FilePath), MessageBoxResult.No => true, _ => false };
    }

    void OnOpen(object? sender, RoutedEventArgs? e)
    {
        if (!ConfirmDiscard()) return;
        var dlg = new OpenFileDialog { Filter = OpenFilter, Title = "เปิดไฟล์ลาย" };
        if (editor.FilePath != null) dlg.InitialDirectory = Path.GetDirectoryName(editor.FilePath);
        if (dlg.ShowDialog(this) == true) OpenPath(dlg.FileName);
    }

    public void OpenPath(string path)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            string ext = Path.GetExtension(path).ToLowerInvariant();
            string baseName = Path.GetFileNameWithoutExtension(path).ToUpperInvariant();

            if (ext is ".md" or ".wac")
            {
                var doc = PatternFile.Open(bytes);
                editor.ReplaceDocument(doc, path);
                AppSettings.Current.AddRecentFile(path);
                Say(doc.RawRows
                    ? $"เปิด {Path.GetFileName(path)} แบบแถวเครื่อง {doc.Design.Width}×{doc.Design.Height} (ไฟล์นี้แปลงกลับเป็นลายออกแบบไม่ได้ครบ จึงเปิดแบบแถวเครื่องเพื่อไม่ให้ข้อมูลหาย)"
                    : $"เปิด {Path.GetFileName(path)}: {doc.Design.Width}×{doc.Design.Height}, Mode {doc.Settings.Mode}, {doc.Settings.FeederCount} Feeder");
            }
            else
            {
                var s = editor.Doc.Settings.CloneForNewDesign();
                // Determine original width and height
                int origW = 0, origH = 0;
                byte[] bgraBytes;

                if (ext == ".pcx")
                {
                    var pcx = ImageCodecs.DecodePcx(bytes);
                    origW = pcx.Width;
                    origH = pcx.Height;
                    bgraBytes = new byte[origW * origH * 4];
                    for (int i = 0; i < pcx.Cells.Length; i++)
                    {
                        var (r, g, b) = Palette.Rgb(pcx.Cells[i]);
                        bgraBytes[i * 4] = b;
                        bgraBytes[i * 4 + 1] = g;
                        bgraBytes[i * 4 + 2] = r;
                        bgraBytes[i * 4 + 3] = 255;
                    }
                }
                else
                {
                    using var ms = new MemoryStream(bytes);
                    var frame = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
                    origW = bgra.PixelWidth;
                    origH = bgra.PixelHeight;
                    bgraBytes = new byte[origW * origH * 4];
                    bgra.CopyPixels(bgraBytes, origW * 4, 0);
                }

                // Show Import Options dialog (asking dimensions, scaling, and allowed palette codes)
                var importDlg = new ImportImageDialog(path, origW, origH, s) { Owner = this };
                if (importDlg.ShowDialog() != true) return;

                byte[] scaledBgra = ImageCodecs.ResizeBgra(origW, origH, bgraBytes, importDlg.TargetW, importDlg.TargetH, importDlg.SmoothScaling);
                var design = ImageCodecs.FromBgra(importDlg.TargetW, importDlg.TargetH, scaledBgra, importDlg.AllowedCodes);

                s.PatternName = MdSettings.ToHeaderName(baseName + ".MD");
                s.WacFormat = false;
                editor.ReplaceDocument(new PatternDocument { Design = design, Settings = s }, null);
                editor.Dirty = true;
                AppSettings.Current.AddRecentFile(path);
                Say($"นำเข้ารูป {Path.GetFileName(path)}: {design.Width}×{design.Height} เข็ม ({importDlg.AllowedCodes.Count} สี)");
            }
            canvas.FitView();
            Refresh();
        }
        catch (Exception ex) when (ex is IOException or MdFormatException or NotSupportedException or ArgumentException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"เปิดไฟล์ {Path.GetFileName(path)} ไม่ได้:\n\n{ex.Message}", "NtcWT", MessageBoxButton.OK, MessageBoxImage.Warning);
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

            // First save / Save As: confirm the name the machine will show. A new pattern starts from the file name
            // (not its "NEW.MD" placeholder); an opened file or a name the user typed keeps that name.
            var nameDlg = new HeaderNameDialog(HeaderNameFor(path), Path.GetFileName(path)) { Owner = this };
            if (nameDlg.ShowDialog() != true) return false;
            SetHeaderName(nameDlg.HeaderName);
        }

        return SaveMachineFile(path!, askOnWarnings);
    }

    /// <summary>
    /// Writes the pattern as a machine file. With <paramref name="asCopy"/> (USB, .WAC export) the working file,
    /// its path and its unsaved state are left as they were, so the next Ctrl+S still goes to the working file.
    /// </summary>
    public bool SaveMachineFile(string path, bool askOnWarnings = true, bool asCopy = false)
    {
        if (!RunPreflight(askOnWarnings)) return false;
        var doc = editor.Doc;
        var s = doc.Settings.Clone();
        s.WacFormat = path.EndsWith(".wac", StringComparison.OrdinalIgnoreCase);

        // USB copies and .WAC exports skip the name dialog: a pattern whose name was never chosen takes the file name.
        s.PatternName = HeaderNameFor(path);
        string nameNote = $" • ชื่อในเครื่องทอ: {s.PatternName}";

        // An edited file gets today's date; an unchanged one keeps its original header bytes.
        if (editor.Dirty && s.RawDate8 != null) s.StampToday();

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
                AutoSaveStore.Default.Clear();
                Refresh();
            }
            Say($"{(asCopy ? "บันทึกสำเนา" : "บันทึก")} {Path.GetFileName(path)} แล้ว ({result.FileBytes.Length:N0} bytes, " +
                $"เขียนลงไดรฟ์และตรวจไฟล์แล้ว) → {Path.GetDirectoryName(path)}{nameNote}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or MdFormatException or ArgumentException)
        {
            MessageBox.Show(this, $"บันทึกไม่สำเร็จ (ไฟล์เดิมไม่ถูกแตะต้อง):\n\n{ex.Message}", "NtcWT", MessageBoxButton.OK, MessageBoxImage.Error);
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
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"ส่งออกไม่สำเร็จ:\n\n{ex.Message}", "NtcWT", MessageBoxButton.OK, MessageBoxImage.Error);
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
        if (!ConfirmDiscard()) return;
        var dlg = new SizeDialog("ลายใหม่", editor.Width, editor.Height) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        var s = editor.Doc.Settings.CloneForNewDesign();
        s.PatternName = "NEW.MD";
        s.WacFormat = false;
        editor.ReplaceDocument(new PatternDocument { Design = Design.Blank(dlg.W, dlg.H), Settings = s }, null);
        canvas.FitView();
        Refresh();
        Say($"สร้างลายใหม่ {dlg.W}×{dlg.H} เข็ม");
    }

    void OnSamples(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        var dlg = new ListDialog("ลายตัวอย่าง", "เลือกลายตัวอย่าง:", Editor.Samples.Select(s => s.Label)) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        var (key, label) = Editor.Samples[dlg.SelectedIndex];
        editor.LoadSample(key);
        canvas.FitView();
        Refresh();
        Say($"โหลด{label}");
    }

    void OnUsb(object? sender, RoutedEventArgs? e)
    {
        var dlg = new UsbWindow(this, editor) { Owner = this };
        dlg.ShowDialog();
    }

    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!ConfirmDiscard())
        {
            e.Cancel = true;
            return;
        }
        autoSaveTimer.Stop();
        AutoSaveStore.Default.Clear();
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
        Say(editor.Copy() ? "คัดลอกบล็อกแล้ว — ชี้เมาส์ไปตำแหน่งที่ต้องการแล้วกด Ctrl+V" : "ยังไม่ได้เลือกบล็อก (ใช้เครื่องมือเลือกบล็อก M)");

    void OnPaste(object? sender, RoutedEventArgs? e)
    {
        var (x, y) = canvas.LastWorld;
        Say(editor.Paste(x, y) ? $"วางที่ ({Editor.Mod(x, editor.Width)}, {Editor.Mod(y, editor.Height)})" : "ยังไม่มีบล็อกที่คัดลอก");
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
        if (MessageBox.Show(this, "ล้างทั้งผืนเป็น MISS (รหัส 9)?", "NtcWT", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        editor.Clear();
        Say("ล้างกระดานแล้ว");
    }

    void OnZoomIn(object? sender, RoutedEventArgs? e)
    {
        canvas.SetZoom(canvas.Zoom + Math.Max(1, canvas.Zoom / 4));
        StatusZoom.Text = $"ซูม: {canvas.Zoom} px ({canvas.Zoom * 100 / 12}%)";
        Say($"ซูม {canvas.Zoom} px/เข็ม");
    }

    void OnZoomOut(object? sender, RoutedEventArgs? e)
    {
        canvas.SetZoom(canvas.Zoom - Math.Max(1, canvas.Zoom / 4));
        StatusZoom.Text = $"ซูม: {canvas.Zoom} px ({canvas.Zoom * 100 / 12}%)";
        Say($"ซูม {canvas.Zoom} px/เข็ม");
    }

    void OnFit(object? sender, RoutedEventArgs? e)
    {
        canvas.FitView();
        StatusZoom.Text = $"ซูม: {canvas.Zoom} px ({canvas.Zoom * 100 / 12}%)";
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
        PreviewWindow.Visibility = MenuPreview.IsChecked ? Visibility.Visible : Visibility.Collapsed;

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
        foreach (var (_, _, _, key, fullName) in Tools) sb.AppendLine($"   {key,-10} {fullName[2..]}");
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
        sb.AppendLine("   [ / ] แปรงเล็กลง / ใหญ่ขึ้น");
        sb.AppendLine("   คลิกขวาบนกระดาน = ดูดสีเป็นสีลบ");
        sb.AppendLine("\nทั่วไป");
        sb.AppendLine("   Ctrl+N/O/S   ใหม่ / เปิด / บันทึก");
        sb.AppendLine("   Ctrl+Z / Y   ย้อนกลับ / ทำซ้ำ");
        sb.AppendLine("   Ctrl+A / D   เลือกทั้งผืน / ยกเลิกการเลือก");
        sb.AppendLine("   Ctrl+C / V   คัดลอก / วางที่ตำแหน่งเมาส์ • Delete ลบบล็อก");
        sb.AppendLine("   F1 ปุ่มลัด • F2 ตั้งค่าเครื่อง • F3 Feeder • F4 ตรวจสอบ • F5 USB");
        MessageBox.Show(this, sb.ToString(), "ปุ่มลัด");
    }

    void OnAbout(object sender, RoutedEventArgs e) =>
        MessageBox.Show(this, "NtcWT Pattern Studio สำหรับ Windows\n\nออกแบบลายและส่งออกไฟล์ .MD / .WAC ให้เครื่องทอ PaiLung NTC\n" +
                              "ตัวเข้ารหัสไฟล์ตรวจสอบกับไฟล์ต้นฉบับแล้วตรงกันทุกไบต์", "เกี่ยวกับ NtcWT");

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
            case Key.F5: OnUsb(null, null); break;
            case Key.Delete: OnDeleteSelection(null, null); break;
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

    // ---- floating preview window -----------------------------------------------------------

    Point? previewDrag;

    void OnPreviewDragStart(object sender, MouseButtonEventArgs e)
    {
        previewDrag = e.GetPosition(PreviewWindow);
        PreviewTitle.CaptureMouse();
    }

    void OnPreviewDrag(object sender, MouseEventArgs e)
    {
        if (previewDrag is not { } grab) return;
        var p = e.GetPosition(Overlay);
        Canvas.SetLeft(PreviewWindow, p.X - grab.X);
        Canvas.SetTop(PreviewWindow, p.Y - grab.Y);
        KeepPreviewInside();
    }

    void OnPreviewDragEnd(object sender, MouseButtonEventArgs e)
    {
        previewDrag = null;
        PreviewTitle.ReleaseMouseCapture();
    }

    void KeepPreviewInside()
    {
        double maxX = Math.Max(0, CanvasArea.ActualWidth - PreviewWindow.ActualWidth);
        double maxY = Math.Max(0, CanvasArea.ActualHeight - PreviewWindow.ActualHeight);
        double left = Canvas.GetLeft(PreviewWindow), top = Canvas.GetTop(PreviewWindow);
        Canvas.SetLeft(PreviewWindow, Math.Clamp(double.IsNaN(left) ? maxX : left, 0, maxX));
        Canvas.SetTop(PreviewWindow, Math.Clamp(double.IsNaN(top) ? 0 : top, 0, maxY));
    }

    void OnClosePreview(object sender, RoutedEventArgs e)
    {
        MenuPreview.IsChecked = false;
        ApplyViewOptions();
    }

    void OnPreviewModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RefreshPreview();
    }
}
