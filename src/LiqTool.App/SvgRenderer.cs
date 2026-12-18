using Svg;

namespace LiqTool.App;

/// <summary>
/// Renders the LinkIQ's own wiremap SVG (stored in the .flw), so the
/// Belegungsplan on screen and in the report is identical to Fluke's.
/// </summary>
public static class SvgRenderer
{
    /// <summary>
    /// Render an SVG string to a bitmap of the given pixel width (height follows
    /// the SVG aspect ratio). Returns null on any failure. The caller owns the bitmap.
    /// </summary>
    public static Bitmap? TryRenderToBitmap(string? svg, int width)
    {
        if (string.IsNullOrWhiteSpace(svg) || width <= 0) return null;
        try
        {
            var doc = SvgDocument.FromSvg<SvgDocument>(svg);

            float vw = doc.ViewBox.Width > 0 ? doc.ViewBox.Width : (float)doc.Width.Value;
            float vh = doc.ViewBox.Height > 0 ? doc.ViewBox.Height : (float)doc.Height.Value;
            int height = (vw > 0 && vh > 0) ? (int)Math.Round(width * vh / vw) : width;

            return doc.Draw(width, height);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Render an SVG string to a PNG file. Returns false on any failure.</summary>
    public static bool TryRenderToPng(string? svg, string pngPath, int width)
    {
        using var bmp = TryRenderToBitmap(svg, width);
        if (bmp is null) return false;
        try
        {
            bmp.Save(pngPath, System.Drawing.Imaging.ImageFormat.Png);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
