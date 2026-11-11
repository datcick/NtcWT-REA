using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace NtcWT.Desktop;

public enum MsgButtons { OK, OKCancel, YesNo, YesNoCancel }
public enum MsgResult { None, OK, Cancel, Yes, No }
public enum MsgIcon { None, Information, Warning, Question, Error }

/// <summary>
/// Async dark-themed modal message box matching the app palette across Linux and Windows.
/// </summary>
public static class Msg
{
    public static Task<MsgResult> ShowAsync(Window? owner, string text, string caption,
        MsgButtons buttons = MsgButtons.OK, MsgIcon icon = MsgIcon.None, bool mono = false)
    {
        var fallback = buttons switch
        {
            MsgButtons.OKCancel or MsgButtons.YesNoCancel => MsgResult.Cancel,
            MsgButtons.YesNo => MsgResult.No,
            _ => MsgResult.OK,
        };
        var result = fallback;

        var w = new Window
        {
            Title = caption,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            ShowInTaskbar = owner == null,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            MinWidth = 340,
            MaxWidth = mono ? 760 : 560,
        };

        var (glyph, tone) = icon switch
        {
            MsgIcon.Error => ("!", AppTheme.Danger),
            MsgIcon.Warning => ("!", AppTheme.Warning),
            MsgIcon.Question => ("?", AppTheme.Accent),
            MsgIcon.Information => ("i", AppTheme.Accent),
            _ => ((string?)null, AppTheme.Accent),
        };

        var body = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            LineHeight = 20,
            FontFamily = mono ? AppTheme.MonoFont : AppTheme.UiFont,
        };

        var content = new DockPanel { Margin = new Thickness(20, 18, 22, 16) };
        if (glyph != null)
        {
            var mark = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(15),
                BorderBrush = tone,
                BorderThickness = new Thickness(1.5),
                Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = glyph,
                    Foreground = tone,
                    FontWeight = FontWeight.Bold,
                    FontSize = 15,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            DockPanel.SetDock(mark, Dock.Left);
            content.Children.Add(mark);
        }

        Control bodyHost = mono
            ? new ScrollViewer
            {
                Content = body,
                MaxHeight = 560,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            }
            : body;
        content.Children.Add(bodyHost);

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
        };

        void Add(string label, MsgResult value, bool isDefault, bool isCancel)
        {
            var b = new Button
            {
                Content = label,
                MinWidth = 88,
                IsDefault = isDefault,
                IsCancel = isCancel,
            };
            if (isDefault) b.Classes.Add("default");
            b.Click += (_, _) =>
            {
                result = value;
                w.Close(value);
            };
            row.Children.Add(b);
        }

        switch (buttons)
        {
            case MsgButtons.OKCancel:
                Add("ตกลง", MsgResult.OK, true, false);
                Add("ยกเลิก", MsgResult.Cancel, false, true);
                break;
            case MsgButtons.YesNo:
                Add("ใช่", MsgResult.Yes, true, false);
                Add("ไม่", MsgResult.No, false, true);
                break;
            case MsgButtons.YesNoCancel:
                Add("ใช่", MsgResult.Yes, true, false);
                Add("ไม่", MsgResult.No, false, false);
                Add("ยกเลิก", MsgResult.Cancel, false, true);
                break;
            default:
                Add("ตกลง", MsgResult.OK, true, true);
                break;
        }

        var footer = new Border
        {
            Background = AppTheme.Bar,
            BorderBrush = AppTheme.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
            Child = row,
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        w.Content = new DockPanel { Children = { footer, content } };

        w.KeyDown += async (_, e) =>
        {
            if (e.PhysicalKey == PhysicalKey.C && e.KeyModifiers.HasFlag(KeyModifiers.Control))
            {
                try
                {
                    if (TopLevel.GetTopLevel(w)?.Clipboard is { } cb)
                        await cb.SetTextAsync($"{caption}\n\n{text}");
                }
                catch { }
            }
            else if (e.Key == Key.Escape)
            {
                result = fallback;
                w.Close(fallback);
            }
        };

        if (owner is { IsVisible: true })
            return w.ShowDialog<MsgResult>(owner).ContinueWith(t => t.Status == TaskStatus.RanToCompletion && t.Result != MsgResult.None ? t.Result : result,
                TaskScheduler.FromCurrentSynchronizationContext());

        var tcs = new TaskCompletionSource<MsgResult>();
        w.Closed += (_, _) => tcs.TrySetResult(result);
        w.Show();
        return tcs.Task;
    }
}
