using Svg;

namespace LiqTool.App;

/// <summary>
/// Renders the LinkIQ's own wiremap SVG (stored in the .flw) to a PNG, so the
/// Belegungsplan in the report is pixel-identical to Fluke's.
/// </summary>
public static class SvgRenderer
{
    /// <summary>
    /// Render an SVG string to a PNG file at the given pixel width (height kept
    /// to the SVG aspect ratio). Returns false on any failure so the caller can
    /// fall back to a text representation.
    /// </summary>
    public static bool TryRenderToPng(string? svg, string pngPath, int width)
    {
        if (string.IsNullOrWhiteSpace(svg)) return false;
        try
        {
            var doc = SvgDocument.FromSvg<SvgDocument>(svg);

            float vw = doc.ViewBox.Width > 0 ? doc.ViewBox.Width : (float)doc.Width.Value;
            float vh = doc.ViewBox.Height > 0 ? doc.ViewBox.Height : (float)doc.Height.Value;
            int height = (vw > 0 && vh > 0) ? (int)Math.Round(width * vh / vw) : width;

            using var bmp = doc.Draw(width, height);
            bmp.Save(pngPath, System.Drawing.Imaging.ImageFormat.Png);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
