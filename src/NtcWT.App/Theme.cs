using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace NtcWT.App;

/// <summary>
/// The dark theme's colours, in one place: App.xaml reads them with x:Static for the control styles, and code that
/// draws by hand (rulers, dialogs built in code, status colours) uses the same brushes.
/// </summary>
public static class Theme
{
    static SolidColorBrush B(uint rgb, byte alpha = 0xFF)
    {
        var b = new SolidColorBrush(Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        b.Freeze();
        return b;
    }

    // Surfaces, darkest to lightest
    public static readonly SolidColorBrush Back = B(0x18181B);        // around the pattern
    public static readonly SolidColorBrush Input = B(0x1C1C20);       // text boxes, lists
    public static readonly SolidColorBrush Panel = B(0x232327);       // side panels, dialogs
    public static readonly SolidColorBrush Bar = B(0x2A2A2F);         // menu, tool options, status bar
    public static readonly SolidColorBrush Popup = B(0x2E2E34);       // menus, drop-downs, tooltips
    public static readonly SolidColorBrush Control = B(0x34343B);     // buttons
    public static readonly SolidColorBrush ControlHover = B(0x3F3F47);
    public static readonly SolidColorBrush Hover = B(0xFFFFFF, 0x14); // laid over any colour on mouse-over
    public static readonly SolidColorBrush Pressed = B(0xFFFFFF, 0x24);

    // Lines
    public static readonly SolidColorBrush Border = B(0x3A3A42);
    public static readonly SolidColorBrush BorderStrong = B(0x52525C);

    // Text
    public static readonly SolidColorBrush Text = B(0xE4E4E7);
    public static readonly SolidColorBrush TextSecondary = B(0xA1A1AA);
    public static readonly SolidColorBrush TextMuted = B(0x71717A);
    public static readonly SolidColorBrush OnAccent = B(0xFFFFFF);

    // Roles: solid colour for text/lines, Soft for the background behind it
    public static readonly SolidColorBrush Accent = B(0x3B82F6);
    public static readonly SolidColorBrush AccentHover = B(0x5B97F8);
    public static readonly SolidColorBrush AccentSoft = B(0x1E3A5F);
    public static readonly SolidColorBrush Danger = B(0xF87171);
    public static readonly SolidColorBrush DangerSoft = B(0x3B1F23);
    public static readonly SolidColorBrush Warning = B(0xFBBF24);
    public static readonly SolidColorBrush WarningSoft = B(0x3A2F14);
    public static readonly SolidColorBrush Success = B(0x4ADE80);
    public static readonly SolidColorBrush SuccessSoft = B(0x16331F);

    /// <summary>Program version from the project file (e.g. "1.1.0").</summary>
    public static string Version { get; } =
        System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

    public static readonly FontFamily UiFont = new("Segoe UI, Leelawadee UI, Tahoma");
    public static readonly FontFamily MonoFont = new("Cascadia Mono, Consolas, Leelawadee UI");

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Dark title bar on Windows 10 (20H1+) and 11; older Windows keeps its own and nothing breaks.</summary>
    public static void UseDarkTitleBar(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;
        int on = 1;
        try
        {
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE; builds before 20H1 used 19.
            if (DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)) != 0) DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }
}
