using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace NtcWT.Desktop;

/// <summary>
/// <c>NtcWT --screenshot file.png</c>: starts normally, lets rendering settle, saves the window's client area as
/// a PNG and exits (exit code 0, or 1 if the picture couldn't be written). Used by automated checks after a build.
/// </summary>
public partial class MainWindow
{
    static string? ReadScreenshotArg()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.FindIndex(args, a => string.Equals(a, "--screenshot", StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    internal static readonly string? ScreenshotPath = ReadScreenshotArg();

    void PrepareScreenshotWindow()
    {
        WindowState = WindowState.Normal;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = 1440;
        Height = 900;
    }

    async void StartScreenshotAsync()
    {
        await Task.Delay(350);
        int code = 0;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            try
            {
                SaveWindowPng(ScreenshotPath!);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"screenshot failed: {ex.Message}");
                code = 1;
            }
            Environment.ExitCode = code;
            Close();
        }, DispatcherPriority.Render);
    }

    void SaveWindowPng(string path)
    {
        int w = Math.Max(1, (int)Math.Ceiling(ClientSize.Width * RenderScaling));
        int h = Math.Max(1, (int)Math.Ceiling(ClientSize.Height * RenderScaling));
        var bitmap = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96 * RenderScaling, 96 * RenderScaling));
        bitmap.Render(this);

        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        bitmap.Save(full);
    }
}
