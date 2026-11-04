using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NtcWT.Core;
using ValidationResult = NtcWT.Core.ValidationResult;

namespace NtcWT.App;

public sealed class PreflightWindow : Window
{
    readonly MainWindow main;
    readonly Editor editor;
    readonly ValidationResult result;
    readonly ListView issueList = new();
    readonly ListView colorList = new();

    sealed record IssueRow(string Severity, string Message, string Location, ValidationIssue Issue, Brush Foreground);
    sealed record ColorRow(byte Code, string Name, string Usage, string Percent, string Status, Brush SwatchBrush, Brush StatusBrush);

    public bool ProceedWithSave { get; private set; }

    public PreflightWindow(MainWindow main, Editor editor, ValidationResult result, bool isSaveConfirmation = false)
    {
        this.main = main;
        this.editor = editor;
        this.result = result;

        Title = isSaveConfirmation ? "ตรวจสอบก่อนบันทึกไฟล์ (Pre-flight Check)" : "ผลการตรวจสอบก่อนส่งเครื่อง (Pre-flight Check)";
        Width = 720;
        Height = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = main;
        Style = (Style)Application.Current.FindResource("ClassicWindow");

        // Status banner
        bool hasErrors = !result.IsValid;
        bool hasWarnings = result.Warnings.Count > 0;
        string bannerText = hasErrors
            ? $"✗ พบข้อผิดพลาด {result.Errors.Count} รายการ — ลายนี้อาจทำให้เครื่องถักผิดหรือผ้าเสีย"
            : hasWarnings
                ? $"⚠ พบคำเตือน {result.Warnings.Count} รายการ — ควรตรวจสอบก่อนส่งเครื่อง"
                : "✔ ผ่านการตรวจสอบทั้งหมด — ข้อมูลลายและค่าเครื่องถูกต้อง พร้อมส่งเครื่องทอ";

        Color bannerBg = hasErrors ? Color.FromRgb(0xFF, 0xE0, 0xE0) : hasWarnings ? Color.FromRgb(0xFF, 0xF3, 0xCD) : Color.FromRgb(0xE0, 0xF5, 0xE0);
        Color bannerBorder = hasErrors ? Color.FromRgb(0xD0, 0x40, 0x40) : hasWarnings ? Color.FromRgb(0xEE, 0xA0, 0x00) : Color.FromRgb(0x40, 0xA0, 0x40);

        var banner = new Border
        {
            Background = new SolidColorBrush(bannerBg),
            BorderBrush = new SolidColorBrush(bannerBorder),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(8, 8, 8, 4),
            Child = new TextBlock
            {
                Text = bannerText,
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                Foreground = hasErrors ? Brushes.DarkRed : hasWarnings ? new SolidColorBrush(Color.FromRgb(0x85, 0x50, 0x00)) : Brushes.DarkGreen,
            },
        };

        // Header name strip
        var s = editor.Doc.Settings;
        var headerNameBlock = new TextBlock
        {
            Text = $"ชื่อในเครื่องทอ: {s.PatternName}",
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 10, 0),
        };
        var btnEditName = new Button
        {
            Content = "✏ แก้ไขชื่อในเครื่อง...",
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 8, 0),
        };
        btnEditName.Click += (_, _) =>
        {
            var dlg = new HeaderNameDialog(s.PatternName, main.GetDisplayFileName()) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                s.PatternName = dlg.HeaderName;
                headerNameBlock.Text = $"ชื่อในเครื่องทอ: {s.PatternName}";
                main.UpdateTitleAndInfo();
            }
        };

        var headerPanel = new DockPanel { Margin = new Thickness(8, 2, 8, 6) };
        DockPanel.SetDock(btnEditName, Dock.Right);
        headerPanel.Children.Add(btnEditName);
        headerPanel.Children.Add(headerNameBlock);

        // Setup issue ListView
        var issueView = new GridView();
        issueView.Columns.Add(new GridViewColumn { Header = "ระดับ", Width = 80, DisplayMemberBinding = new System.Windows.Data.Binding("Severity") });
        issueView.Columns.Add(new GridViewColumn { Header = "รายละเอียด", Width = 460, DisplayMemberBinding = new System.Windows.Data.Binding("Message") });
        issueView.Columns.Add(new GridViewColumn { Header = "ตำแหน่ง", Width = 110, DisplayMemberBinding = new System.Windows.Data.Binding("Location") });
        issueList.View = issueView;

        foreach (var err in result.Errors)
        {
            string loc = err.X.HasValue && err.Y.HasValue ? $"X: {err.X}, Y: {err.Y}" : "ทั้งผืน";
            issueList.Items.Add(new IssueRow("✗ ผิดพลาด", err.Message, loc, err, Brushes.DarkRed));
        }
        foreach (var warn in result.Warnings)
        {
            string loc = warn.X.HasValue && warn.Y.HasValue ? $"X: {warn.X}, Y: {warn.Y}" : "ทั้งผืน";
            issueList.Items.Add(new IssueRow("⚠ คำเตือน", warn.Message, loc, warn, new SolidColorBrush(Color.FromRgb(0xA0, 0x60, 0x00))));
        }

        issueList.MouseDoubleClick += (_, _) => JumpToSelected();
        issueList.SelectionChanged += (_, _) => { if (issueList.SelectedItem != null) JumpToSelected(); };

        // Setup color ListView
        var colorView = new GridView();
        colorView.Columns.Add(new GridViewColumn { Header = "รหัส", Width = 45, DisplayMemberBinding = new System.Windows.Data.Binding("Code") });
        colorView.Columns.Add(new GridViewColumn { Header = "ชื่อสี", Width = 150, DisplayMemberBinding = new System.Windows.Data.Binding("Name") });
        colorView.Columns.Add(new GridViewColumn { Header = "จำนวนจุด (เข็ม)", Width = 110, DisplayMemberBinding = new System.Windows.Data.Binding("Usage") });
        colorView.Columns.Add(new GridViewColumn { Header = "สัดส่วน", Width = 70, DisplayMemberBinding = new System.Windows.Data.Binding("Percent") });
        colorView.Columns.Add(new GridViewColumn { Header = "สถานะในเครื่องทอ", Width = 260, DisplayMemberBinding = new System.Windows.Data.Binding("Status") });
        colorList.View = colorView;

        int totalCells = editor.Width * editor.Height;
        var usableInMode = Validator.UsableCodes(s);
        for (int c = 0; c < 16; c++)
        {
            int usage = result.ColorUsage[c];
            double pct = totalCells > 0 ? (double)usage / totalCells * 100 : 0;
            var (r, g, b) = Palette.Rgb((byte)c);
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));

            string status = "ปกติ";
            Brush statusBrush = Brushes.Black;
            if (usage == 0)
            {
                status = "ไม่ได้ใช้ในลายนี้";
                statusBrush = Brushes.Gray;
            }
            else if (s.Mode == 1 && !usableInMode.Contains((byte)c))
            {
                status = "⚠ จะกลายเป็น MISS (ลอยเข็ม) ใน Mode 1";
                statusBrush = Brushes.DarkRed;
            }

            colorList.Items.Add(new ColorRow(
                (byte)c,
                Palette.Codes[c].Name,
                usage > 0 ? $"{usage:N0} จุด" : "0",
                usage > 0 ? $"{pct:F1}%" : "0%",
                status,
                brush,
                statusBrush));
        }

        // Tabs
        var tabs = new TabControl { Margin = new Thickness(8, 0, 8, 4) };
        tabs.Items.Add(new TabItem
        {
            Header = $"รายการตรวจสอบ ({result.Errors.Count + result.Warnings.Count})",
            Content = issueList,
        });
        tabs.Items.Add(new TabItem
        {
            Header = "ตารางการใช้สี (Color Usage)",
            Content = colorList,
        });

        // Bottom buttons
        var bottomPanel = new DockPanel { Margin = new Thickness(8, 6, 8, 8) };
        var btnJump = new Button
        {
            Content = "🎯 ไปยังจุดที่เลือกบนกระดาน",
            Padding = new Thickness(8, 3, 8, 3),
        };
        btnJump.Click += (_, _) => JumpToSelected();
        DockPanel.SetDock(btnJump, Dock.Left);
        bottomPanel.Children.Add(btnJump);

        var rightButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        if (isSaveConfirmation)
        {
            var btnProceed = new Button
            {
                Content = hasErrors ? "⚠ บันทึกต่อไป (ไม่แนะนำ)" : "บันทึกไฟล์ (ตกลง)",
                Width = 150,
                Margin = new Thickness(0, 0, 6, 0),
                IsDefault = !hasErrors,
            };
            btnProceed.Click += (_, _) => { ProceedWithSave = true; DialogResult = true; };

            var btnCancel = new Button
            {
                Content = "ยกเลิก",
                Width = 90,
                IsCancel = true,
            };
            btnCancel.Click += (_, _) => { ProceedWithSave = false; DialogResult = false; };

            rightButtons.Children.Add(btnProceed);
            rightButtons.Children.Add(btnCancel);
        }
        else
        {
            var btnClose = new Button
            {
                Content = "ปิด",
                Width = 90,
                IsCancel = true,
                IsDefault = true,
            };
            btnClose.Click += (_, _) => DialogResult = true;
            rightButtons.Children.Add(btnClose);
        }
        bottomPanel.Children.Add(rightButtons);

        var root = new DockPanel();
        DockPanel.SetDock(banner, Dock.Top);
        DockPanel.SetDock(headerPanel, Dock.Top);
        DockPanel.SetDock(bottomPanel, Dock.Bottom);
        root.Children.Add(banner);
        root.Children.Add(headerPanel);
        root.Children.Add(bottomPanel);
        root.Children.Add(tabs);
        Content = root;
    }

    void JumpToSelected()
    {
        if (issueList.SelectedItem is IssueRow row && row.Issue.X.HasValue && row.Issue.Y.HasValue)
        {
            main.JumpTo(row.Issue.X.Value, row.Issue.Y.Value);
        }
    }
}
