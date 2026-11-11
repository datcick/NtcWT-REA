using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using NtcWT.Core;
using ValidationResult = NtcWT.Core.ValidationResult;

namespace NtcWT.Desktop;

public sealed class PreflightWindow : Window
{
    readonly MainWindow main;
    readonly Editor editor;
    readonly ListBox issueList = new();
    readonly ListBox colorList = new();

    sealed record IssueRow(string Severity, string Message, string Location, ValidationIssue Issue, IBrush Foreground);

    public bool ProceedWithSave { get; private set; }

    public PreflightWindow(MainWindow main, Editor editor, ValidationResult result, bool isSaveConfirmation = false)
    {
        this.main = main;
        this.editor = editor;

        Title = isSaveConfirmation ? "ตรวจสอบก่อนบันทึกไฟล์ (Pre-flight Check)" : "ผลการตรวจสอบก่อนส่งเครื่อง (Pre-flight Check)";
        Width = 740;
        Height = 530;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        // Status banner (vector icon + plain Thai text, no OS emojis)
        bool hasErrors = !result.IsValid;
        bool hasWarnings = result.Warnings.Count > 0;
        string bannerText = hasErrors
            ? $"พบข้อผิดพลาด {result.Errors.Count} รายการ — ลายนี้อาจทำให้เครื่องถักผิดหรือผ้าเสีย"
            : hasWarnings
                ? $"พบคำเตือน {result.Warnings.Count} รายการ — ควรตรวจสอบก่อนส่งเครื่อง"
                : "ผ่านการตรวจสอบทั้งหมด — ข้อมูลลายและค่าเครื่องถูกต้อง พร้อมส่งเครื่องทอ";

        var tone = hasErrors ? AppTheme.Danger : hasWarnings ? AppTheme.Warning : AppTheme.Success;
        string bannerIcon = hasErrors ? "close" : hasWarnings ? "warning" : "saved";
        var banner = new Border
        {
            Background = hasErrors ? AppTheme.DangerSoft : hasWarnings ? AppTheme.WarningSoft : AppTheme.SuccessSoft,
            BorderBrush = tone,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 9),
            Margin = new Thickness(10, 10, 10, 6),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    Icons.Make(bannerIcon, 16, tone),
                    new TextBlock
                    {
                        Text = bannerText,
                        FontWeight = FontWeight.SemiBold,
                        FontSize = 13,
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = tone,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
        };

        // Header name strip
        var s = editor.Doc.Settings;
        var headerNameBlock = new TextBlock
        {
            Text = $"ชื่อในเครื่องทอ: {s.PatternName}",
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0),
        };
        var btnEditName = new Button
        {
            Padding = new Thickness(8, 3),
            Margin = new Thickness(0, 0, 8, 0),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    Icons.Make("edit", 14),
                    new TextBlock { Text = "แก้ไขชื่อในเครื่อง...", VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        btnEditName.Click += async (_, _) =>
        {
            var dlg = new HeaderNameDialog(s.PatternName, main.GetDisplayFileName());
            if (await dlg.ShowDialog<bool>(this))
            {
                main.SetHeaderName(dlg.HeaderName);
                headerNameBlock.Text = $"ชื่อในเครื่องทอ: {s.PatternName}";
            }
        };

        var headerPanel = new DockPanel { Margin = new Thickness(8, 2, 8, 6) };
        DockPanel.SetDock(btnEditName, Dock.Right);
        headerPanel.Children.Add(btnEditName);
        headerPanel.Children.Add(headerNameBlock);

        // Issues table
        static Grid MakeColumns(double c0, double c1, double c2) => new()
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(c0) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(c2) },
            },
        };

        var issueHeader = new Border
        {
            Background = AppTheme.Bar,
            BorderBrush = AppTheme.Border,
            BorderThickness = new Thickness(1, 1, 1, 0),
            Padding = new Thickness(10, 6),
            Child = MakeColumns(92, 1, 110).WithChildren(
                (new TextBlock { Text = "ระดับ", Foreground = AppTheme.TextSecondary, FontWeight = FontWeight.SemiBold }, 0),
                (new TextBlock { Text = "รายละเอียด", Foreground = AppTheme.TextSecondary, FontWeight = FontWeight.SemiBold }, 1),
                (new TextBlock { Text = "ตำแหน่ง", Foreground = AppTheme.TextSecondary, FontWeight = FontWeight.SemiBold }, 2)
            ),
        };

        foreach (var err in result.Errors)
        {
            string loc = err.X.HasValue && err.Y.HasValue ? $"X: {err.X}, Y: {err.Y}" : "ทั้งผืน";
            AddIssueItem(new IssueRow("ผิดพลาด", err.Message, loc, err, AppTheme.Danger));
        }
        foreach (var warn in result.Warnings)
        {
            string loc = warn.X.HasValue && warn.Y.HasValue ? $"X: {warn.X}, Y: {warn.Y}" : "ทั้งผืน";
            AddIssueItem(new IssueRow("คำเตือน", warn.Message, loc, warn, AppTheme.Warning));
        }

        void AddIssueItem(IssueRow row)
        {
            var g = MakeColumns(92, 1, 110).WithChildren(
                (new TextBlock { Text = row.Severity, Foreground = row.Foreground, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }, 0),
                (new TextBlock { Text = row.Message, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0) }, 1),
                (new TextBlock { Text = row.Location, Foreground = AppTheme.TextSecondary, FontFamily = AppTheme.MonoFont, VerticalAlignment = VerticalAlignment.Center }, 2)
            );
            issueList.Items.Add(new ListBoxItem { Tag = row, Content = g });
        }

        issueList.DoubleTapped += (_, _) => JumpToSelected();
        issueList.SelectionChanged += (_, _) => { if (issueList.SelectedItem != null) JumpToSelected(); };

        var issueTab = new DockPanel();
        DockPanel.SetDock(issueHeader, Dock.Top);
        issueTab.Children.Add(issueHeader);
        issueTab.Children.Add(issueList);

        // Color usage table
        static Grid MakeColorColumns() => new()
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(64) },
                new ColumnDefinition { Width = new GridLength(160) },
                new ColumnDefinition { Width = new GridLength(110) },
                new ColumnDefinition { Width = new GridLength(74) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            },
        };

        var colorHeader = new Border
        {
            Background = AppTheme.Bar,
            BorderBrush = AppTheme.Border,
            BorderThickness = new Thickness(1, 1, 1, 0),
            Padding = new Thickness(10, 6),
            Child = MakeColorColumns().WithChildren(
                (new TextBlock { Text = "รหัส", Foreground = AppTheme.TextSecondary, FontWeight = FontWeight.SemiBold }, 0),
                (new TextBlock { Text = "ชื่อสี", Foreground = AppTheme.TextSecondary, FontWeight = FontWeight.SemiBold }, 1),
                (new TextBlock { Text = "จำนวนจุด", Foreground = AppTheme.TextSecondary, FontWeight = FontWeight.SemiBold }, 2),
                (new TextBlock { Text = "สัดส่วน", Foreground = AppTheme.TextSecondary, FontWeight = FontWeight.SemiBold }, 3),
                (new TextBlock { Text = "สถานะในเครื่องทอ", Foreground = AppTheme.TextSecondary, FontWeight = FontWeight.SemiBold }, 4)
            ),
        };

        int totalCells = editor.Width * editor.Height;
        var usableInMode = PatternFile.SurvivingCodes(editor.Doc);
        for (int c = 0; c < 16; c++)
        {
            int usage = result.ColorUsage[c];
            double pct = totalCells > 0 ? (double)usage / totalCells * 100 : 0;
            var (r, g, b) = Palette.Rgb((byte)c);

            string status = "ปกติ";
            IBrush statusBrush = AppTheme.Text;
            if (usage == 0)
            {
                status = "ไม่ได้ใช้ในลายนี้";
                statusBrush = AppTheme.TextMuted;
            }
            else if (!usableInMode.Contains((byte)c))
            {
                status = "จะกลายเป็น MISS (ลอยเข็ม) ใน Mode 1";
                statusBrush = AppTheme.Danger;
            }

            var codeBadge = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new Border
                    {
                        Width = 14,
                        Height = 14,
                        CornerRadius = new CornerRadius(3),
                        Background = new SolidColorBrush(Color.FromRgb(r, g, b)),
                        BorderBrush = AppTheme.BorderStrong,
                        BorderThickness = new Thickness(1),
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new TextBlock { Text = c.ToString(), FontFamily = AppTheme.MonoFont, VerticalAlignment = VerticalAlignment.Center },
                },
            };

            var rowGrid = MakeColorColumns().WithChildren(
                (codeBadge, 0),
                (new TextBlock { Text = Palette.Codes[c].Name, VerticalAlignment = VerticalAlignment.Center }, 1),
                (new TextBlock { Text = usage > 0 ? $"{usage:N0} จุด" : "0", VerticalAlignment = VerticalAlignment.Center }, 2),
                (new TextBlock { Text = usage > 0 ? $"{pct:F1}%" : "0%", VerticalAlignment = VerticalAlignment.Center }, 3),
                (new TextBlock { Text = status, Foreground = statusBrush, VerticalAlignment = VerticalAlignment.Center }, 4)
            );
            colorList.Items.Add(new ListBoxItem { Content = rowGrid });
        }

        var colorTab = new DockPanel();
        DockPanel.SetDock(colorHeader, Dock.Top);
        colorTab.Children.Add(colorHeader);
        colorTab.Children.Add(colorList);

        var tabs = new TabControl { Margin = new Thickness(8, 0, 8, 4) };
        tabs.Items.Add(new TabItem
        {
            Header = $"รายการตรวจสอบ ({result.Errors.Count + result.Warnings.Count})",
            Content = issueTab,
        });
        tabs.Items.Add(new TabItem
        {
            Header = "ตารางการใช้สี (Color Usage)",
            Content = colorTab,
        });

        // Bottom buttons
        var bottomPanel = new DockPanel { Margin = new Thickness(8, 6, 8, 8) };
        var btnJump = new Button
        {
            Padding = new Thickness(10, 4),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    Icons.Make("target", 14),
                    new TextBlock { Text = "ไปยังจุดที่เลือกบนกระดาน", VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        btnJump.Click += (_, _) => JumpToSelected();
        DockPanel.SetDock(btnJump, Dock.Left);
        bottomPanel.Children.Add(btnJump);

        var rightButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 6 };
        if (isSaveConfirmation)
        {
            var btnProceed = new Button
            {
                Content = hasErrors ? "บันทึกต่อไป (ไม่แนะนำ)" : "บันทึกไฟล์ (ตกลง)",
                Width = 165,
                IsDefault = !hasErrors,
            };
            if (!hasErrors) btnProceed.Classes.Add("default");
            btnProceed.Click += (_, _) => { ProceedWithSave = true; Close(true); };

            var btnCancel = new Button { Content = "ยกเลิก", Width = 90, IsCancel = true };
            btnCancel.Click += (_, _) => { ProceedWithSave = false; Close(false); };

            rightButtons.Children.Add(btnProceed);
            rightButtons.Children.Add(btnCancel);
        }
        else
        {
            var btnClose = new Button { Content = "ปิด", Width = 90, IsCancel = true, IsDefault = true };
            btnClose.Classes.Add("default");
            btnClose.Click += (_, _) => Close(true);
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
        if (issueList.SelectedItem is ListBoxItem { Tag: IssueRow row } && row.Issue.X.HasValue && row.Issue.Y.HasValue)
            main.JumpTo(row.Issue.X.Value, row.Issue.Y.Value);
    }
}

static class GridExtensions
{
    public static Grid WithChildren(this Grid g, params (Control Control, int Column)[] cells)
    {
        foreach (var (c, col) in cells)
        {
            Grid.SetColumn(c, col);
            g.Children.Add(c);
        }
        return g;
    }
}
