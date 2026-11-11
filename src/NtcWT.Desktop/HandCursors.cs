using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace NtcWT.Desktop;

/// <summary>
/// Open hand (ready to pan: Space held or the pan tool) and closed hand (while dragging the view), plus cached
/// standard cursors used on the pattern board. Constructed lazily so rendering runs after platform setup.
/// </summary>
public static class HandCursors
{
    const int Size = 32;

    static Cursor? open, closed;
    public static Cursor Open => open ??= Make(isOpen: true);
    public static Cursor Closed => closed ??= Make(isOpen: false);

    public static Cursor Cross { get; } = new(StandardCursorType.Cross);
    public static Cursor Hand { get; } = new(StandardCursorType.Hand);
    public static Cursor SizeAll { get; } = new(StandardCursorType.SizeAll);
    public static Cursor SizeNWSE { get; } = new(StandardCursorType.TopLeftCorner);
    public static Cursor SizeNESW { get; } = new(StandardCursorType.TopRightCorner);
    public static Cursor SizeNS { get; } = new(StandardCursorType.SizeNorthSouth);
    public static Cursor SizeWE { get; } = new(StandardCursorType.SizeWestEast);

    static Geometry Union(params Geometry[] parts)
    {
        Geometry g = parts[0];
        for (int i = 1; i < parts.Length; i++)
            g = new CombinedGeometry(GeometryCombineMode.Union, g, parts[i]);
        return g;
    }

    static Geometry Finger(double x, double top, double bottom) =>
        new RectangleGeometry(new Rect(x, top, 4, bottom - top), 2, 2);

    static Geometry HandShape(bool isOpen)
    {
        var palm = new RectangleGeometry(new Rect(9, 14, 16.5, 13), 4.5, 4.5);
        if (isOpen)
        {
            var thumb = new RectangleGeometry(new Rect(-2, -2.2, 9, 4.4), 2.2, 2.2)
            {
                Transform = new MatrixTransform(
                    Matrix.CreateRotation(48 * Math.PI / 180.0) * Matrix.CreateTranslation(7.5, 18)),
            };
            return Union(Finger(9.5, 7, 18), Finger(13.5, 4, 18), Finger(17.5, 5, 18), Finger(21.5, 8, 18), thumb, palm);
        }

        // Fist: fingers curled down to knuckles, thumb tucked along the side
        var tuck = new RectangleGeometry(new Rect(7, 16, 5, 7), 2.5, 2.5);
        return Union(Finger(9.5, 11, 18), Finger(13.5, 10, 18), Finger(17.5, 10.5, 18), Finger(21.5, 12, 18), tuck, palm);
    }

    static Cursor Make(bool isOpen)
    {
        var rtb = new RenderTargetBitmap(new PixelSize(Size, Size), new Vector(96, 96));
        using (var dc = rtb.CreateDrawingContext())
        {
            var outline = new Pen(Brushes.Black, 1.3, lineJoin: PenLineJoin.Round);
            dc.DrawGeometry(Brushes.White, outline, HandShape(isOpen));
            if (isOpen)
            {
                foreach (double x in new[] { 13.5, 17.5, 21.5 })
                    dc.DrawLine(outline, new Point(x, 14), new Point(x, 17));
            }
            else
            {
                foreach (double x in new[] { 13.5, 17.5, 21.5 })
                    dc.DrawLine(outline, new Point(x, 11.5), new Point(x, 15));
            }
        }
        return new Cursor(rtb, new PixelPoint(16, 16));
    }
}
