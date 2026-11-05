using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace NtcWT.App;

/// <summary>
/// Message box in the program's dark theme (Windows' own MessageBox is always light). Same buttons and results as
/// <see cref="MessageBox"/>, so calls swap one for one. The crash handler keeps the system box: it must work even
/// when the program's own windows are in a bad state.
/// </summary>
public static class Msg
{
    public static MessageBoxResult Show(string text, string caption, MessageBoxButton buttons = MessageBoxButton.OK,
        MessageBoxImage icon = MessageBoxImage.None) =>
        Show(null, text, caption, buttons, icon);

    public static MessageBoxResult Show(Window? owner, string text, string caption, MessageBoxButton buttons = MessageBoxButton.OK,
        MessageBoxImage icon = MessageBoxImage.None, bool mono = false)
    {
        owner ??= Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;
        if (owner is { IsLoaded: false }) owner = null;

        // What closing the box with X / Esc means: the "no" side when there is one.
        var result = buttons switch
        {
            MessageBoxButton.OKCancel or MessageBoxButton.YesNoCancel => MessageBoxResult.Cancel,
            MessageBoxButton.YesNo => MessageBoxResult.No,
            _ => MessageBoxResult.OK,
        };

        var w = new Window
        {
            Title = caption, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = owner == null, WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            MinWidth = 340, MaxWidth = mono ? 760 : 560, Owner = owner,
        };
        if (Application.Current?.TryFindResource("AppWindow") is Style style) w.Style = style;

        var (glyph, tone) = icon switch
        {
            MessageBoxImage.Error => ("✕", Theme.Danger),
            MessageBoxImage.Warning => ("!", Theme.Warning),
            MessageBoxImage.Question => ("?", Theme.Accent),
            MessageBoxImage.Information => ("i", Theme.Accent),
            _ => ((string?)null, Theme.Accent),
        };

        var body = new TextBlock
        {
            Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, LineHeight = 20,
            FontFamily = mono ? Theme.MonoFont : w.FontFamily,
        };
        var content = new DockPanel { Margin = new Thickness(20, 18, 22, 16) };
        if (glyph != null)
        {
            var mark = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), BorderBrush = tone, BorderThickness = new Thickness(1.5),
                Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock { Text = glyph, Foreground = tone, FontWeight = FontWeights.Bold, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            DockPanel.SetDock(mark, Dock.Left);
            content.Children.Add(mark);
        }
        content.Children.Add(mono ? new ScrollViewer { Content = body, MaxHeight = 560, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } : body);

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        void Add(string label, MessageBoxResult value, bool isDefault, bool isCancel)
        {
            var b = new Button { Content = label, MinWidth = 88, Margin = new Thickness(8, 0, 0, 0), IsDefault = isDefault, IsCancel = isCancel };
            b.Click += (_, _) => { result = value; w.Close(); };
            row.Children.Add(b);
        }
        switch (buttons)
        {
            case MessageBoxButton.OKCancel:
                Add("ตกลง", MessageBoxResult.OK, true, false);
                Add("ยกเลิก", MessageBoxResult.Cancel, false, true);
                break;
            case MessageBoxButton.YesNo:
                Add("ใช่", MessageBoxResult.Yes, true, false);
                Add("ไม่", MessageBoxResult.No, false, true);
                break;
            case MessageBoxButton.YesNoCancel:
                Add("ใช่", MessageBoxResult.Yes, true, false);
                Add("ไม่", MessageBoxResult.No, false, false);
                Add("ยกเลิก", MessageBoxResult.Cancel, false, true);
                break;
            default:
                Add("ตกลง", MessageBoxResult.OK, true, true);
                break;
        }
        var footer = new Border
        {
            Background = Theme.Bar, BorderBrush = Theme.Border, BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10), Child = row,
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        w.Content = new DockPanel { Children = { footer, content } };

        // Ctrl+C copies the message, like the Windows box (handy for sending an error to the developer).
        w.KeyDown += (_, e) =>
        {
            if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                try { Clipboard.SetText($"{caption}\n\n{text}"); } catch (System.Runtime.InteropServices.COMException) { }
            }
        };
        w.ShowDialog();
        return result;
    }
}
