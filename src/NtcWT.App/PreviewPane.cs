using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NtcWT.Core;

namespace NtcWT.App;

/// <summary>Small preview: the design tiled N×N (seamless check) or the compiled machine rows.</summary>
public sealed class PreviewPane : FrameworkElement
{
    public int Repeat { get; set; } = 3;
    public bool MachineView { get; set; }

    WriteableBitmap? bitmap;
    Rect centerTile;

    static int Argb(byte code)
    {
        var (r, g, b) = Palette.Rgb(code);
        return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
    }

    public void Show(Design design, CompiledPattern? compiled)
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int vw = (int)(ActualWidth * dpi), vh = (int)(ActualHeight * dpi);
        if (vw <= 0 || vh <= 0) return;

        var px = new int[vw * vh];
        Array.Fill(px, unchecked((int)0xFF0A0F1D));
        centerTile = Rect.Empty;

        if (!MachineView)
        {
            int W = design.Width, H = design.Height, rep = Repeat;
            double fit = Math.Min((double)vw / (W * rep), (double)vh / (H * rep));
            int dw = Math.Min(vw, (int)(W * rep * fit)), dh = Math.Min(vh, (int)(H * rep * fit));
            int ox = (vw - dw) / 2, oy = (vh - dh) / 2;
            for (int y = 0; y < dh; y++)
            {
                int ty = (int)(y / fit) % H;
                for (int x = 0; x < dw; x++)
                    px[(oy + y) * vw + ox + x] = Argb(design.Cells[ty * W + (int)(x / fit) % W]);
            }
            int c = rep / 2;
            centerTile = new Rect((ox + c * W * fit) / dpi, (oy + c * H * fit) / dpi, W * fit / dpi, H * fit / dpi);
        }
        else if (compiled != null)
        {
            // Machine rows as stored (mirrored, one row per feeder pass), active columns only.
            int W = Math.Min(compiled.Settings.LogicalWidth == 0 ? compiled.Width : compiled.Settings.LogicalWidth, compiled.Width);
            int H = compiled.Height;
            double fit = Math.Min((double)vw / W, (double)vh / H);
            if (fit > 1) fit = Math.Floor(fit);
            int dw = Math.Min(vw, (int)(W * fit)), dh = Math.Min(vh, (int)(H * fit));
            for (int y = 0; y < dh; y++)
            {
                int sy = Math.Min(H - 1, (int)(y / fit));
                for (int x = 0; x < dw; x++)
                    px[y * vw + x] = Argb(compiled.Cells[sy * compiled.Width + Math.Min(W - 1, (int)(x / fit))]);
            }
        }

        if (bitmap == null || bitmap.PixelWidth != vw || bitmap.PixelHeight != vh)
            bitmap = new WriteableBitmap(vw, vh, 96 * dpi, 96 * dpi, PixelFormats.Bgr32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, vw, vh), px, vw * 4, 0);
        InvalidateVisual();
    }

    static readonly Pen TilePen = MakeTilePen();

    static Pen MakeTilePen()
    {
        var p = new Pen(new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)), 1);
        p.Freeze(); // shared by every preview; frozen = usable from any thread
        return p;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (bitmap != null) dc.DrawImage(bitmap, new Rect(0, 0, ActualWidth, ActualHeight));
        if (!centerTile.IsEmpty) dc.DrawRectangle(null, TilePen, centerTile);
    }
}
