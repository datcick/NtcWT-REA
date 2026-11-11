using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace NtcWT.Desktop;

/// <summary>Open dialog (Ctrl+O) that shows a picture of every pattern in the folder; the OS dialog is one click away.</summary>
public sealed class PatternOpenWindow : Window
{
    readonly PatternBrowser browser = new();

    /// <summary>The file chosen when the dialog returns true.</summary>
    public string? FileName { get; private set; }

    public PatternOpenWindow(string startFolder)
    {
        Ui.Dialog(this, "เปิดไฟล์ลาย", 1020);
        SizeToContent = SizeToContent.Manual;
        Height = 620;
        CanResize = true;

        var open = new Button
        {
            Width = 96,
            IsDefault = true,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = { Icons.Make("open", 14), new TextBlock { Text = "เปิด", VerticalAlignment = VerticalAlignment.Center } },
            },
        };
        open.Classes.Add("default");
        open.Click += (_, _) => browser.ActivateSelected();

        var cancel = new Button { Content = "ยกเลิก", Width = 90, IsCancel = true };
        cancel.Click += (_, _) => Close(false);

        var system = new Button { Content = $"หน้าต่างเปิดไฟล์ของ {AppTheme.PlatformLabel}..." };
        system.Click += async (_, _) =>
        {
            var top = TopLevel.GetTopLevel(this);
            if (top == null) return;
            IStorageFolder? start = null;
            if (browser.CurrentFolder != null && Directory.Exists(browser.CurrentFolder))
                start = await top.StorageProvider.TryGetFolderFromPathAsync(browser.CurrentFolder);
            var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "เปิดไฟล์ลาย",
                SuggestedStartLocation = start,
                AllowMultiple = false,
                FileTypeFilter = MainWindow.OpenFileTypes,
            });
            if (picked.FirstOrDefault()?.TryGetLocalPath() is { } file) Accept(file);
        };
        browser.FileActivated += Accept;

        var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { open, cancel } };
        DockPanel.SetDock(right, Dock.Right);
        bottom.Children.Add(right);
        bottom.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { system } });

        var root = new DockPanel { Margin = new Thickness(8) };
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);
        root.Children.Add(browser);
        Content = root;

        Opened += (_, _) => browser.ShowFolder(startFolder);
    }

    void Accept(string path)
    {
        FileName = path;
        Close(true);
    }
}
