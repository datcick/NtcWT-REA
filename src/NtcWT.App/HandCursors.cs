using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NtcWT.App;

/// <summary>
/// Open hand (ready to pan: Space held or the pan tool) and closed hand (while dragging the view). WPF has no such
/// cursors built in — Cursors.Hand is the pointing finger — so both are drawn here and turned into .cur data in memory.
/// </summary>
public static class HandCursors
{
    public static Cursor Open { get; } = Make(open: true);
    public static Cursor Closed { get; } = Make(open: false);

    const int Size = 32;

    static Geometry Union(params Geometry[] parts)
    {
        Geometry g = parts[0];
        for (int i = 1; i < parts.Length; i++) g = Geometry.Combine(g, parts[i], GeometryCombineMode.Union, null);
        return g;
    }

    static Geometry Finger(double x, double top, double bottom) => new RectangleGeometry(new Rect(x, top, 4, bottom - top), 2, 2);

    static Geometry Shape(bool open)
    {
        var palm = new RectangleGeometry(new Rect(9, 14, 16.5, 13), 4.5, 4.5);
        if (open)
        {
            var thumb = new RectangleGeometry(new Rect(-2, -2.2, 9, 4.4), 2.2, 2.2)
            {
                Transform = new TransformGroup { Children = { new RotateTransform(48), new TranslateTransform(7.5, 18) } },
            };
            return Union(Finger(9.5, 7, 18), Finger(13.5, 4, 18), Finger(17.5, 5, 18), Finger(21.5, 8, 18), thumb, palm);
        }
        // Fist: fingers curled down to knuckles, thumb tucked along the side
        var tuck = new RectangleGeometry(new Rect(7, 16, 5, 7), 2.5, 2.5);
        return Union(Finger(9.5, 11, 18), Finger(13.5, 10, 18), Finger(17.5, 10.5, 18), Finger(21.5, 12, 18), tuck, palm);
    }

    static Cursor Make(bool open)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var outline = new Pen(Brushes.Black, 1.3) { LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(Brushes.White, outline, Shape(open));
            if (open)
            {
                // finger gaps inside the palm outline read better as short lines
                foreach (double x in new[] { 13.5, 17.5, 21.5 }) dc.DrawLine(outline, new Point(x, 14), new Point(x, 17));
            }
            else
            {
                foreach (double x in new[] { 13.5, 17.5, 21.5 }) dc.DrawLine(outline, new Point(x, 11.5), new Point(x, 15));
            }
        }
        var rtb = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        var px = new byte[Size * Size * 4];
        rtb.CopyPixels(px, Size * 4, 0);
        return new Cursor(new MemoryStream(CurFile(px, hotX: 16, hotY: 16)));
    }

    /// <summary>A one-image .cur file: 32-bit BGRA with alpha (straight, bottom-up) and an empty AND mask.</summary>
    static byte[] CurFile(byte[] premultipliedBgra, int hotX, int hotY)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        int maskStride = 4; // 32 bits per row
        int imageBytes = 40 + Size * Size * 4 + maskStride * Size;
        // ICONDIR
        w.Write((short)0); w.Write((short)2); w.Write((short)1);
        // ICONDIRENTRY
        w.Write((byte)Size); w.Write((byte)Size); w.Write((byte)0); w.Write((byte)0);
        w.Write((short)hotX); w.Write((short)hotY);
        w.Write(imageBytes); w.Write(22);
        // BITMAPINFOHEADER (height covers the colour image and the mask)
        w.Write(40); w.Write(Size); w.Write(Size * 2); w.Write((short)1); w.Write((short)32);
        w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
        for (int y = Size - 1; y >= 0; y--)
            for (int x = 0; x < Size; x++)
            {
                int i = (y * Size + x) * 4;
                byte a = premultipliedBgra[i + 3];
                byte Un(byte c) => a == 0 ? (byte)0 : (byte)Math.Min(255, c * 255 / a);
                w.Write(Un(premultipliedBgra[i])); w.Write(Un(premultipliedBgra[i + 1])); w.Write(Un(premultipliedBgra[i + 2])); w.Write(a);
            }
        w.Write(new byte[maskStride * Size]);
        w.Flush();
        return ms.ToArray();
    }
}
