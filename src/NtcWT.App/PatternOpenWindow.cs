using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace NtcWT.App;

/// <summary>Open dialog (Ctrl+O) that shows a picture of every pattern in the folder; Windows' own dialog is one click away.</summary>
public sealed class PatternOpenWindow : Window
{
    readonly PatternBrowser browser = new();

    /// <summary>The file chosen when the dialog returns true.</summary>
    public string? FileName { get; private set; }

    public PatternOpenWindow(string startFolder)
    {
        Ui.Dialog(this, "เปิดไฟล์ลาย", 1000);
        SizeToContent = SizeToContent.Manual;
        Height = 620;
        ResizeMode = ResizeMode.CanResize;

        var open = new Button { Content = "📂 เปิด", Width = 90, Margin = new Thickness(0, 0, 6, 0) };
        open.Click += (_, _) => browser.ActivateSelected(); // a folder opens in the browser, a file closes the dialog
        var cancel = new Button { Content = "ยกเลิก", Width = 90, IsCancel = true };
        var system = new Button { Content = "หน้าต่างเปิดไฟล์ของ Windows..." };
        system.Click += (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = MainWindow.OpenFilter, Title = "เปิดไฟล์ลาย" };
            if (browser.CurrentFolder != null) dlg.InitialDirectory = browser.CurrentFolder;
            if (dlg.ShowDialog(this) == true) Accept(dlg.FileName);
        };
        browser.FileActivated += Accept;

        var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Children = { open, cancel } };
        DockPanel.SetDock(right, Dock.Right);
        bottom.Children.Add(right);
        bottom.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { system } });

        var root = new DockPanel { Margin = new Thickness(8) };
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);
        root.Children.Add(browser);
        Content = root;

        Loaded += (_, _) => browser.ShowFolder(startFolder);
    }

    void Accept(string path)
    {
        FileName = path;
        DialogResult = true;
    }
}
