using System.Windows;
using System.Windows.Threading;

namespace NtcWT.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandled;
        base.OnStartup(e);
    }

    static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"เกิดข้อผิดพลาด:\n\n{e.Exception.Message}", "NtcWT", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
