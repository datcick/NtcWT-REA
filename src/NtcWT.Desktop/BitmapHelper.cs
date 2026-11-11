using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using NtcWT.Core;

namespace NtcWT.Desktop;

/// <summary>
/// Cross-platform raster decoding and Avalonia WriteableBitmap helpers (PNG, JPG, BMP, GIF, WEBP via Skia;
/// PCX and .MD/.WAC patterns via NtcWT.Core). Safe for both UI and background thumbnail threads.
/// </summary>
public static class BitmapHelper
{
    public sealed record PreviewResult(Bitmap? Image, string Info, bool Ok);

    public static WriteableBitmap ToBitmap(Thumbnail t) =>
        FromArgbPixels(t.Width, t.Height, t.Pixels);

    public static WriteableBitmap FromArgbPixels(int width, int height, int[] argbPixels)
    {
        var wb = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul);
        using var fb = wb.Lock();
        if (fb.RowBytes == width * 4)
        {
            Marshal.Copy(argbPixels, 0, fb.Address, argbPixels.Length);
        }
        else
        {
            for (int y = 0; y < height; y++)
                Marshal.Copy(argbPixels, y * width, fb.Address + y * fb.RowBytes, width);
        }
        return wb;
    }

    /// <summary>Decodes PNG/JPG/BMP/GIF/WEBP/PCX into top-down unpremultiplied BGRA32 pixels.</summary>
    public static (int Width, int Height, byte[] Bgra) DecodePicture(string ext, byte[] bytes)
    {
        if (ext == ".pcx")
        {
            var pcx = ImageCodecs.DecodePcx(bytes);
            var px = new byte[pcx.Width * pcx.Height * 4];
            for (int i = 0; i < pcx.Cells.Length; i++)
            {
                var (r, g, b) = Palette.Rgb(pcx.Cells[i]);
                px[i * 4] = b; px[i * 4 + 1] = g; px[i * 4 + 2] = r; px[i * 4 + 3] = 255;
            }
            return (pcx.Width, pcx.Height, px);
        }

        using var ms = new MemoryStream(bytes);
        using var bmp = TryDecodeBitmap(ms, ext);
        int w = bmp.PixelSize.Width, h = bmp.PixelSize.Height;
        if (w <= 0 || h <= 0) throw new NotSupportedException($"อ่านไฟล์รูปภาพ {ext} ไม่ได้");

        var bgra = CopyBgra(bmp, w, h, AlphaFormat.Unpremul);
        return (w, h, bgra);
    }

    public static PreviewResult DecodeThumbnail(string path, int size)
    {
        byte[] bytes = File.ReadAllBytes(path);
        string ext = Path.GetExtension(path).ToLowerInvariant();

        if (ext is ".md" or ".wac" || (ext.Length == 0 && PatternThumbnail.LooksLikePattern(bytes)))
        {
            var doc = PatternFile.Open(bytes);
            var s = doc.Settings;
            int mode = s.Mode == 0 ? 1 : s.Mode;
            string what = doc.RawRows
                ? $"แถวเครื่อง {doc.Design.Width}×{doc.Design.Height} • Mode {mode}"
                : $"{doc.Design.Width}×{doc.Design.Height} เข็ม • Mode {mode}" + (mode == 1 ? $" • {s.FeederCount} Feeder" : "");
            return new PreviewResult(ToBitmap(PatternThumbnail.Render(doc.Design, size, size)),
                $"{what}\nชื่อในเครื่อง: {s.PatternName}" + (s.Needles > 0 ? $" • {s.Gauge}G {s.Needles} เข็ม" : ""), true);
        }

        if (ext == ".pcx")
        {
            var d = ImageCodecs.DecodePcx(bytes);
            return new PreviewResult(ToBitmap(PatternThumbnail.Render(d, size, size)), $"รูปภาพ PCX {d.Width}×{d.Height} px", true);
        }

        using var ms = new MemoryStream(bytes);
        using var bmp = TryDecodeBitmap(ms, ext);
        int w = bmp.PixelSize.Width, h = bmp.PixelSize.Height;
        if (w <= 0 || h <= 0) throw new NotSupportedException($"อ่านไฟล์รูปภาพ {ext} ไม่ได้");

        double scale = Math.Min(1.0, Math.Min((double)size / w, (double)h == 0 ? 1.0 : (double)size / h));
        int sw = Math.Max(1, (int)Math.Round(w * scale));
        int sh = Math.Max(1, (int)Math.Round(h * scale));
        using Bitmap? scaled = scale < 1 ? bmp.CreateScaledBitmap(new PixelSize(sw, sh), BitmapInterpolationMode.LowQuality) : null;
        var src = scaled ?? bmp;
        var raw = CopyBgra(src, src.PixelSize.Width, src.PixelSize.Height, AlphaFormat.Premul);
        var argb = new int[src.PixelSize.Width * src.PixelSize.Height];
        Buffer.BlockCopy(raw, 0, argb, 0, raw.Length);
        return new PreviewResult(ToBitmap(new Thumbnail(src.PixelSize.Width, src.PixelSize.Height, argb)),
            $"รูปภาพ {w}×{h} px — เปิดแล้วจะถามขนาดและแปลงเป็นสี NTC", true);
    }

    static Bitmap TryDecodeBitmap(Stream ms, string ext)
    {
        try
        {
            return new Bitmap(ms);
        }
        catch (Exception ex) when (ext is ".tif" or ".tiff")
        {
            throw new NotSupportedException("เวอร์ชันข้ามแพลตฟอร์มยังไม่อ่านไฟล์ .TIF/.TIFF (แนะนำแปลงเป็น PNG/BMP/JPG ก่อนเปิด)", ex);
        }
        catch (Exception ex) when (ex is not IOException and not UnauthorizedAccessException)
        {
            throw new NotSupportedException($"ไฟล์รูปภาพเสียหายหรือไม่รองรับ ({ex.Message})", ex);
        }
    }

    static byte[] CopyBgra(Bitmap bmp, int w, int h, AlphaFormat alpha)
    {
        using var staging = new WriteableBitmap(
            new PixelSize(w, h),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            alpha);
        using var fb = staging.Lock();
        bmp.CopyPixels(fb, alpha);

        var outBytes = new byte[w * h * 4];
        int rowBytes = w * 4;
        if (fb.RowBytes == rowBytes)
        {
            Marshal.Copy(fb.Address, outBytes, 0, outBytes.Length);
        }
        else
        {
            for (int y = 0; y < h; y++)
                Marshal.Copy(fb.Address + y * fb.RowBytes, outBytes, y * rowBytes, rowBytes);
        }
        return outBytes;
    }
}
