using System.Reflection;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace NtcWT.Desktop;

/// <summary>
/// Dark theme colours and embedded open-license fonts (Sarabun Thai + IBM Plex Mono) shared across the cross-platform UI.
/// Named AppTheme (not Theme) so it never shadows StyledElement.Theme in Window/Control code-behind.
/// </summary>
public static class AppTheme
{
    static Color C(uint rgb, byte alpha = 0xFF) =>
        Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    static ImmutableSolidColorBrush B(uint rgb, byte alpha = 0xFF) =>
        new(C(rgb, alpha));

    // Surfaces, darkest to lightest (identical palette to NtcWT.App)
    public static readonly ImmutableSolidColorBrush Back = B(0x18181B);        // around the pattern
    public static readonly ImmutableSolidColorBrush Input = B(0x1C1C20);       // text boxes, lists
    public static readonly ImmutableSolidColorBrush Panel = B(0x232327);       // side panels, dialogs
    public static readonly ImmutableSolidColorBrush Bar = B(0x2A2A2F);         // menu, tool options, status bar
    public static readonly ImmutableSolidColorBrush Popup = B(0x2E2E34);       // menus, drop-downs, tooltips
    public static readonly ImmutableSolidColorBrush Control = B(0x34343B);     // buttons
    public static readonly ImmutableSolidColorBrush ControlHover = B(0x3F3F47);
    public static readonly ImmutableSolidColorBrush Hover = B(0xFFFFFF, 0x14);
    public static readonly ImmutableSolidColorBrush Pressed = B(0xFFFFFF, 0x24);

    // Lines
    public static readonly ImmutableSolidColorBrush Border = B(0x3A3A42);
    public static readonly ImmutableSolidColorBrush BorderStrong = B(0x52525C);

    // Text
    public static readonly ImmutableSolidColorBrush Text = B(0xE4E4E7);
    public static readonly ImmutableSolidColorBrush TextSecondary = B(0xA1A1AA);
    public static readonly ImmutableSolidColorBrush TextMuted = B(0x71717A);
    public static readonly ImmutableSolidColorBrush OnAccent = B(0xFFFFFF);

    // Roles
    public static readonly ImmutableSolidColorBrush Accent = B(0x3B82F6);
    public static readonly ImmutableSolidColorBrush AccentHover = B(0x5B97F8);
    public static readonly ImmutableSolidColorBrush AccentSoft = B(0x1E3A5F);
    public static readonly ImmutableSolidColorBrush Danger = B(0xF87171);
    public static readonly ImmutableSolidColorBrush DangerSoft = B(0x3B1F23);
    public static readonly ImmutableSolidColorBrush Warning = B(0xFBBF24);
    public static readonly ImmutableSolidColorBrush WarningSoft = B(0x3A2F14);
    public static readonly ImmutableSolidColorBrush Success = B(0x4ADE80);
    public static readonly ImmutableSolidColorBrush SuccessSoft = B(0x16331F);

    public static string Version { get; } =
        Assembly.GetEntryAssembly()?.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

    public static string PlatformLabel { get; } =
        OperatingSystem.IsLinux() ? "Linux" : OperatingSystem.IsWindows() ? "Windows" : Environment.OSVersion.Platform.ToString();

    public static readonly FontFamily UiFont = new("avares://NtcWT/Fonts#Sarabun");
    public static readonly FontFamily MonoFont = new("avares://NtcWT/Fonts#IBM Plex Mono");
}
