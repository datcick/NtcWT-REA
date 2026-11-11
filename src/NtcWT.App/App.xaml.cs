using System.Windows;
using System.Windows.Threading;
using NtcWT.Core;

namespace NtcWT.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandled;
        // Every window, including dialogs built in code, gets the dark title bar to match the theme.
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => Theme.UseDarkTitleBar((Window)sender)));
        // Errors off the UI thread end the program; all that can be done is to leave a record of them.
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) CrashLog.Write(ex, "unhandled (program closed)");
        };
        base.OnStartup(e);
    }

    static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Log and back the work up first: the program state after an unexpected error may not be complete.
        string? log = CrashLog.Write(e.Exception, "UI");
        bool backedUp = (Current?.MainWindow as MainWindow)?.EmergencyBackup() == true;
        MessageBox.Show(
            $"เกิดข้อผิดพลาด:\n\n{e.Exception.Message}" +
            (backedUp ? "\n\nสำรองงานที่ยังไม่ได้บันทึกไว้แล้ว — งานจะกลับมาเป็นแท็บเองเมื่อเปิดโปรแกรมใหม่" : "") +
            (log != null ? $"\n\nรายละเอียดสำหรับแจ้งผู้พัฒนา: {log}" : ""),
            "NtcWT", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
