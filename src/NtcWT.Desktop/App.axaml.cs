using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using NtcWT.Core;

namespace NtcWT.Desktop;

public partial class App : Application
{
    public static string? ScreenshotPath { get; set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Dispatcher.UIThread.UnhandledException += OnUiUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) CrashLog.Write(ex, "unhandled (program closed)");
        };

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(ScreenshotPath);

        base.OnFrameworkInitializationCompleted();
    }

    void OnUiUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        string? log = CrashLog.Write(e.Exception, "UI");
        var main = (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;
        bool backedUp = main?.EmergencyBackup() == true;
        _ = Msg.ShowAsync(
            main,
            $"เกิดข้อผิดพลาด:\n\n{e.Exception.Message}" +
            (backedUp ? "\n\nสำรองงานที่ยังไม่ได้บันทึกไว้แล้ว — งานจะกลับมาเป็นแท็บเองเมื่อเปิดโปรแกรมใหม่" : "") +
            (log != null ? $"\n\nรายละเอียดสำหรับแจ้งผู้พัฒนา: {log}" : ""),
            "NtcWT",
            MsgButtons.OK,
            MsgIcon.Error);
    }
}
