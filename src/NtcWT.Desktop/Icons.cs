using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace NtcWT.Desktop;

/// <summary>
/// Vector line icons drawn on a 16×16 grid, bound to TextElement.ForegroundProperty so they automatically follow
/// button/menu hover, checked, and disabled states without relying on OS icon/emoji fonts.
/// </summary>
public static class Icons
{
    // Style: S = outline, F = outline + filled, f = filled only, D = dashed outline
    static readonly Dictionary<string, (char Style, string Data)> Map = new()
    {
        ["pencil"] = ('S', "M3,13 L3.6,10.4 L10.8,3.2 L12.8,5.2 L5.6,12.4 Z M9.4,4.6 L11.4,6.6"),
        ["eraser"] = ('S', "M6.2,12.5 L2.9,9.2 L8.6,3.5 L12.5,7.4 L7.4,12.5 Z M5.6,6.5 L9.5,10.4 M6.2,12.5 L13.5,12.5"),
        ["line"] = ('S', "M3,13 L13,3 M2,12 L4,14 M12,2 L14,4"),
        ["rect"] = ('S', "M2.5,3.5 L13.5,3.5 L13.5,12.5 L2.5,12.5 Z"),
        ["rect-fill"] = ('F', "M2.5,3.5 L13.5,3.5 L13.5,12.5 L2.5,12.5 Z"),
        ["ellipse"] = ('S', "M2,8 A6,4.6 0 1 0 14,8 A6,4.6 0 1 0 2,8 Z"),
        ["ellipse-fill"] = ('F', "M2,8 A6,4.6 0 1 0 14,8 A6,4.6 0 1 0 2,8 Z"),
        ["diamond"] = ('S', "M8,2 L14,8 L8,14 L2,8 Z"),
        ["fill"] = ('S', "M2.5,7.5 L7,3 L11.5,7.5 L7,12 Z M2.5,7.5 L11.5,7.5 M13.4,9.6 C14.2,10.8 14.6,11.5 14.6,12.1 A1.2,1.2 0 0 1 12.2,12.1 C12.2,11.5 12.6,10.8 13.4,9.6 Z"),
        ["dither"] = ('f', "M2.5,2.5 h3 v3 h-3 Z M8.5,2.5 h3 v3 h-3 Z M5.5,5.5 h3 v3 h-3 Z M11.5,5.5 h2 v3 h-2 Z M2.5,8.5 h3 v3 h-3 Z M8.5,8.5 h3 v3 h-3 Z M5.5,11.5 h3 v2 h-3 Z M11.5,11.5 h2 v2 h-2 Z"),
        ["select"] = ('D', "M2.5,3.5 L13.5,3.5 L13.5,12.5 L2.5,12.5 Z"),
        ["picker"] = ('S', "M11.2,2.6 A1.6,1.6 0 0 1 13.4,4.8 L11.6,6.6 L9.4,4.4 Z M8.6,5.2 L10.8,7.4 M9.6,6.4 L4.2,11.8 L2.6,13.4 M4.2,11.8 L3.4,12.6"),
        ["replace"] = ('S', "M2.5,5.5 L12.5,5.5 M10,3 L12.5,5.5 L10,8 M13.5,10.5 L3.5,10.5 M6,8 L3.5,10.5 L6,13"),
        ["pan"] = ('S', "M8,1.5 L8,14.5 M1.5,8 L14.5,8 M6,3.5 L8,1.5 L10,3.5 M6,12.5 L8,14.5 L10,12.5 M3.5,6 L1.5,8 L3.5,10 M12.5,6 L14.5,8 L12.5,10"),

        ["new"] = ('S', "M3.5,1.5 L9.5,1.5 L12.5,4.5 L12.5,14.5 L3.5,14.5 Z M9.5,1.5 L9.5,4.5 L12.5,4.5 M8,7.5 L8,11.5 M6,9.5 L10,9.5"),
        ["open"] = ('S', "M1.5,3.5 L6,3.5 L7.5,5 L14.5,5 L14.5,12.5 L1.5,12.5 Z M1.5,7 L14.5,7"),
        ["save"] = ('S', "M2.5,2.5 L11,2.5 L13.5,5 L13.5,13.5 L2.5,13.5 Z M5,2.5 L5,5.5 L10,5.5 L10,2.5 M4.5,13.5 L4.5,9 L11.5,9 L11.5,13.5"),
        ["undo"] = ('S', "M5.5,3.5 L2.5,6.5 L5.5,9.5 M2.5,6.5 L10,6.5 A3.5,3.5 0 0 1 10,13.5 L7,13.5"),
        ["redo"] = ('S', "M10.5,3.5 L13.5,6.5 L10.5,9.5 M13.5,6.5 L6,6.5 A3.5,3.5 0 0 0 6,13.5 L9,13.5"),
        ["zoom-in"] = ('S', "M2,7 A5,5 0 1 0 12,7 A5,5 0 1 0 2,7 Z M10.6,10.6 L14,14 M5,7 L9,7 M7,5 L7,9"),
        ["zoom-out"] = ('S', "M2,7 A5,5 0 1 0 12,7 A5,5 0 1 0 2,7 Z M10.6,10.6 L14,14 M5,7 L9,7"),
        ["fit"] = ('S', "M2,6 L2,2 L6,2 M10,2 L14,2 L14,6 M14,10 L14,14 L10,14 M6,14 L2,14 L2,10 M5.5,5.5 L10.5,5.5 L10.5,10.5 L5.5,10.5 Z"),
        ["machine"] = ('S', "M2,4 L14,4 M2,8 L14,8 M2,12 L14,12 M5,2.6 A1.4,1.4 0 1 0 5,5.4 A1.4,1.4 0 1 0 5,2.6 Z M11,6.6 A1.4,1.4 0 1 0 11,9.4 A1.4,1.4 0 1 0 11,6.6 Z M7,10.6 A1.4,1.4 0 1 0 7,13.4 A1.4,1.4 0 1 0 7,10.6 Z"),
        ["feeder"] = ('S', "M2,2.5 L14,2.5 L14,13.5 L2,13.5 Z M2,6.2 L14,6.2 M2,9.8 L14,9.8 M6,2.5 L6,13.5 M10,2.5 L10,13.5"),
        ["check"] = ('S', "M8,1.8 L13.5,4 L13.5,8 C13.5,11 11,13.2 8,14.2 C5,13.2 2.5,11 2.5,8 L2.5,4 Z M5.6,8 L7.3,9.7 L10.6,6.4"),
        ["swap"] = ('S', "M4,13 L4,5 A2,2 0 0 1 6,3 L12,3 M10,1 L12,3 L10,5 M12,7 L12,11 M6,15 L4,13 L2,15"),
        ["chevron"] = ('S', "M4,6 L8,10 L12,6"),
        ["saved"] = ('S', "M2,8 A6,6 0 1 0 14,8 A6,6 0 1 0 2,8 Z M5.4,8.2 L7.2,10 L10.8,6.4"),
        ["unsaved"] = ('F', "M4.5,8 A3.5,3.5 0 1 0 11.5,8 A3.5,3.5 0 1 0 4.5,8 Z"),
        ["edit"] = ('S', "M3,13 L3.6,10.4 L10.8,3.2 L12.8,5.2 L5.6,12.4 Z"),
        ["image"] = ('S', "M2,3 L14,3 L14,13 L2,13 Z M2,11 L6,7 L9,10 L11,8 L14,11 M10.5,5 A1,1 0 1 0 10.5,7 A1,1 0 1 0 10.5,5 Z"),
        ["add"] = ('S', "M2.5,2.5 L13.5,2.5 L13.5,13.5 L2.5,13.5 Z M8,5 L8,11 M5,8 L11,8"),

        // Replaces OS emoji glyphs in cross-platform Linux/Windows builds
        ["usb"] = ('S', "M8,2 L8,14 M8,2 L6,4.5 M8,2 L10,4.5 M8,10 L5,7.5 L5,5.5 M8,11 L11,8.5 L11,6.5 M5,5.5 A1,1 0 1 0 5,5.51 M10.2,5.5 h1.8 v1.8 h-1.8 Z"),
        ["drive"] = ('S', "M2.5,4 L13.5,4 L13.5,12 L2.5,12 Z M2.5,9.5 L13.5,9.5 M11,10.8 L11.5,10.8"),
        ["folder"] = ('S', "M2,3.5 L6.2,3.5 L7.6,5 L14,5 L14,12.5 L2,12.5 Z"),
        ["warning"] = ('S', "M8,2.2 L14.2,13 L1.8,13 Z M8,6.5 L8,9.8 M8,11.3 L8,11.6"),
        ["close"] = ('S', "M4,4 L12,12 M12,4 L4,12"),
        ["target"] = ('S', "M2.5,8 A5.5,5.5 0 1 0 13.5,8 A5.5,5.5 0 1 0 2.5,8 Z M8,1.5 L8,4.2 M8,11.8 L8,14.5 M1.5,8 L4.2,8 M11.8,8 L14.5,8"),
    };

    public static bool Has(string name) => Map.ContainsKey(name);

    public static Control Make(string name, double size = 16, IBrush? color = null)
    {
        var (style, data) = Map[name];
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(data),
            StrokeThickness = style == 'f' ? 0 : 1.35,
            StrokeJoin = PenLineJoin.Round,
            StrokeLineCap = style == 'D' ? PenLineCap.Flat : PenLineCap.Round,
        };
        if (style == 'D') path.StrokeDashArray = [1.6, 1.4];

        if (color != null)
        {
            path.Stroke = color;
            if (style is 'F' or 'f') path.Fill = color;
        }
        else
        {
            // Follow the inherited TextElement.Foreground on the parent button or label directly via typed property observation.
            var fg = path.GetObservable(TextElement.ForegroundProperty);
            path.Bind(Shape.StrokeProperty, fg);
            if (style is 'F' or 'f') path.Bind(Shape.FillProperty, fg);
        }

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = new Canvas { Width = 16, Height = 16, Children = { path } },
        };
    }
}

public sealed class IconExtension : MarkupExtension
{
    public string Name { get; set; }
    public double Size { get; set; } = 16;

    public IconExtension(string name) => Name = name;

    public override object ProvideValue(IServiceProvider serviceProvider) => Icons.Make(Name, Size);
}
