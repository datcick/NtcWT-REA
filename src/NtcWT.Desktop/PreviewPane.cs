using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using NtcWT.Core;

namespace NtcWT.Desktop;

/// <summary>Small preview: the design tiled N×N (seamless check) or the compiled machine rows.</summary>
public sealed class PreviewPane : Control
{
    public int Repeat { get; set; } = 3;
    public bool MachineView { get; set; }

    WriteableBitmap? bitmap;
    Rect centerTile;

    static readonly IPen TilePen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)), 1);

    public PreviewPane()
    {
        ClipToBounds = true;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
    }

    static int Argb(byte code)
    {
        var (r, g, b) = Palette.Rgb(code);
        return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
    }

    public void Show(Design design, CompiledPattern? compiled)
    {
        double dpi = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        int vw = (int)Math.Round(Bounds.Width * dpi), vh = (int)Math.Round(Bounds.Height * dpi);
        if (vw <= 0 || vh <= 0) return;

        var px = new int[vw * vh];
        Array.Fill(px, unchecked((int)0xFF0A0F1D));
        centerTile = default;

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

        if (bitmap == null || bitmap.PixelSize.Width != vw || bitmap.PixelSize.Height != vh)
        {
            bitmap?.Dispose();
            // One bitmap pixel per screen pixel, but 96 DPI on purpose: DrawImage(bitmap, rect) reads the source size in
            // DIPs, so a bitmap at 96 × scale DPI would be cropped to its top-left 1/scale and magnified — at 125%/150%
            // Windows scaling the board then drifted away from the mouse (shapes, selection, ruler).
            bitmap = new WriteableBitmap(new PixelSize(vw, vh), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        }
        using (var fb = bitmap.Lock())
        {
            if (fb.RowBytes == vw * 4)
                Marshal.Copy(px, 0, fb.Address, px.Length);
            else
            {
                for (int y = 0; y < vh; y++)
                    Marshal.Copy(px, y * vw, fb.Address + y * fb.RowBytes, vw);
            }
        }
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        if (bitmap != null) dc.DrawImage(bitmap, new Rect(0, 0, Bounds.Width, Bounds.Height));
        if (centerTile != default) dc.DrawRectangle(null, TilePen, centerTile);
    }
}
