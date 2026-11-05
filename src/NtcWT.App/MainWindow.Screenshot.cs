using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NtcWT.App;

/// <summary>
/// <c>NtcWT.exe --screenshot file.png</c>: starts normally, lets about 120 frames draw, saves the window's picture as
/// a PNG and exits (exit code 0, or 1 if the picture couldn't be written). Used by automated checks after a build.
/// In this mode nothing that needs a person runs (no autosave-recovery question) and the user's saved window layout
/// is neither applied nor overwritten.
/// </summary>
public partial class MainWindow
{
    const int ScreenshotFrames = 120;

    /// <summary>The PNG path given after <c>--screenshot</c>, or null for a normal start.</summary>
    internal static readonly string? ScreenshotPath = ReadScreenshotArg();

    static string? ReadScreenshotArg()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.FindIndex(args, a => string.Equals(a, "--screenshot", StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>A fixed window size so every screenshot is comparable, whatever layout the user saved.</summary>
    void PrepareScreenshotWindow()
    {
        WindowState = WindowState.Normal;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = 1440;
        Height = 900;
    }

    void StartScreenshot()
    {
        int frames = 0;
        bool done = false;
        void Finish()
        {
            if (done) return;
            done = true;
            CompositionTarget.Rendering -= OnFrame;
            int code = 0;
            try { SaveWindowPng(ScreenshotPath!); }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"screenshot failed: {ex.Message}");
                code = 1;
            }
            Application.Current.Shutdown(code);
        }
        void OnFrame(object? s, EventArgs e)
        {
            // Subscribing to Rendering keeps WPF drawing every frame; capture once ~120 have gone by.
            if (++frames >= ScreenshotFrames) Dispatcher.BeginInvoke(Finish, DispatcherPriority.ApplicationIdle);
        }
        CompositionTarget.Rendering += OnFrame;
        // Safety net: a machine that renders no frames (no display) still gets a picture and exits.
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        timeout.Tick += (_, _) => { timeout.Stop(); Finish(); };
        timeout.Start();
    }

    void SaveWindowPng(string path)
    {
        // The window's first visual child is its client area (title bar and frame belong to Windows).
        var client = (FrameworkElement)VisualTreeHelper.GetChild(this, 0);
        var dpi = VisualTreeHelper.GetDpi(this);
        int w = Math.Max(1, (int)Math.Ceiling(client.ActualWidth * dpi.DpiScaleX));
        int h = Math.Max(1, (int)Math.Ceiling(client.ActualHeight * dpi.DpiScaleY));
        var bitmap = new RenderTargetBitmap(w, h, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        bitmap.Render(this);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        using var file = File.Create(full);
        encoder.Save(file);
    }
}
