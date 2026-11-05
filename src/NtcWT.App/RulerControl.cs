using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NtcWT.App;

public enum RulerOrientation { Horizontal, Vertical }

/// <summary>
/// Canvas ruler showing needle (X) and row (Y) coordinates with adaptive tick marks,
/// master pattern boundary indicators, and cursor tracker.
/// </summary>
public sealed class RulerControl : FrameworkElement
{
    public RulerOrientation Orientation { get; }
    readonly PatternCanvas canvas;

    static readonly Brush RulerBackground = Theme.Panel;
    static readonly Pen BorderPen = Frozen(new(Theme.Border, 1));
    static readonly Pen MinorTickPen = Frozen(new(Theme.BorderStrong, 1));
    static readonly Pen MajorTickPen = Frozen(new(Theme.TextMuted, 1));
    static readonly Pen SeamTickPen = Frozen(new(Theme.Accent, 1.5));
    static readonly Pen MarkerPen = Frozen(new(Theme.Danger, 1.5));

    static Pen Frozen(Pen p) { p.Freeze(); return p; }
    static readonly Brush TextBrush = Theme.TextSecondary;
    static readonly Typeface Font = new(Theme.UiFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public RulerControl(PatternCanvas canvas, RulerOrientation orientation)
    {
        this.canvas = canvas;
        Orientation = orientation;
        ClipToBounds = true;
        if (orientation == RulerOrientation.Horizontal) Height = 20;
        else Width = 34;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        dc.DrawRectangle(RulerBackground, null, new Rect(0, 0, w, h));

        double zoom = canvas.Zoom;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double pxPerStitch = zoom / dpi;

        // Labelled ticks about every 50–100 screen pixels, also when zoomed out to several stitches per pixel.
        int step = zoom >= 14 ? 5 : zoom >= 8 ? 10 : zoom >= 4 ? 20 : zoom >= 2 ? 50 : zoom >= 1 ? 100
                 : zoom >= 1.0 / 2 ? 200 : zoom >= 1.0 / 4 ? 500 : zoom >= 1.0 / 8 ? 1000 : 2000;
        int minorStep = step >= 50 ? 10 : step >= 20 ? 5 : 1;

        if (Orientation == RulerOrientation.Horizontal)
        {
            dc.DrawLine(BorderPen, new Point(0, h - 0.5), new Point(w, h - 0.5));

            int camX = canvas.CamX;
            int totalNeedles = canvas.Editor.Width;
            int startX = camX - 1;
            int endX = camX + (int)Math.Ceiling(w / pxPerStitch) + 1;

            for (int nx = startX; nx <= endX; nx++)
            {
                double x = (nx - camX) * pxPerStitch;
                if (x < -10 || x > w + 10) continue;

                int modX = ((nx % totalNeedles) + totalNeedles) % totalNeedles;
                bool isSeam = nx == 0 || nx == totalNeedles;
                bool isMajor = nx % step == 0;
                bool isMinor = nx % minorStep == 0;

                if (isSeam)
                {
                    dc.DrawLine(SeamTickPen, new Point(x, 0), new Point(x, h));
                    var ft = new FormattedText($"{nx}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 10, Theme.Accent, dpi);
                    dc.DrawText(ft, new Point(x + 2, 2));
                }
                else if (isMajor)
                {
                    dc.DrawLine(MajorTickPen, new Point(x, h - 8), new Point(x, h));
                    var ft = new FormattedText($"{modX}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 10, TextBrush, dpi);
                    dc.DrawText(ft, new Point(x + 2, 2));
                }
                else if (isMinor && pxPerStitch >= 3)
                {
                    dc.DrawLine(MinorTickPen, new Point(x, h - 4), new Point(x, h));
                }
            }

            // Draw cursor needle indicator
            if (canvas.HasHover)
            {
                double hx = (canvas.LastWorld.X - camX) * pxPerStitch + pxPerStitch / 2;
                if (hx >= 0 && hx <= w)
                {
                    dc.DrawLine(MarkerPen, new Point(hx, h - 7), new Point(hx, h));
                }
            }
        }
        else
        {
            dc.DrawLine(BorderPen, new Point(w - 0.5, 0), new Point(w - 0.5, h));

            int camY = canvas.CamY;
            int totalRows = canvas.Editor.Height;
            int startY = camY - 1;
            int endY = camY + (int)Math.Ceiling(h / pxPerStitch) + 1;

            for (int ny = startY; ny <= endY; ny++)
            {
                double y = (ny - camY) * pxPerStitch;
                if (y < -10 || y > h + 10) continue;

                int modY = ((ny % totalRows) + totalRows) % totalRows;
                bool isSeam = ny == 0 || ny == totalRows;
                bool isMajor = ny % step == 0;
                bool isMinor = ny % minorStep == 0;

                if (isSeam)
                {
                    dc.DrawLine(SeamTickPen, new Point(0, y), new Point(w, y));
                    var ft = new FormattedText($"{ny}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 10, Theme.Accent, dpi);
                    dc.DrawText(ft, new Point(2, y + 2));
                }
                else if (isMajor)
                {
                    dc.DrawLine(MajorTickPen, new Point(w - 8, y), new Point(w, y));
                    var ft = new FormattedText($"{modY}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 10, TextBrush, dpi);
                    dc.DrawText(ft, new Point(2, y + 2));
                }
                else if (isMinor && pxPerStitch >= 3)
                {
                    dc.DrawLine(MinorTickPen, new Point(w - 4, y), new Point(w, y));
                }
            }

            // Draw cursor row indicator
            if (canvas.HasHover)
            {
                double hy = (canvas.LastWorld.Y - camY) * pxPerStitch + pxPerStitch / 2;
                if (hy >= 0 && hy <= h)
                {
                    dc.DrawLine(MarkerPen, new Point(w - 7, hy), new Point(w, hy));
                }
            }
        }
    }
}
