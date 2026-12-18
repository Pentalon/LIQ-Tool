using PdfSharp.Fonts;

namespace LiqTool.App;

/// <summary>
/// Minimal font resolver for PdfSharp that serves the Windows system fonts
/// (Segoe UI, with Arial as a fallback) from the local Fonts directory.
/// PdfSharp 6 has no built-in system-font resolution in this build.
/// </summary>
public sealed class WindowsFontResolver : IFontResolver
{
    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        string key = (isBold, isItalic) switch
        {
            (true, true) => "bi",
            (true, false) => "b",
            (false, true) => "i",
            _ => "r"
        };
        return new FontResolverInfo("segoe-" + key);
    }

    public byte[]? GetFont(string faceName)
    {
        string fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

        string segoe = faceName switch
        {
            "segoe-b" => "segoeuib.ttf",
            "segoe-i" => "segoeuii.ttf",
            "segoe-bi" => "segoeuiz.ttf",
            _ => "segoeui.ttf"
        };
        string path = Path.Combine(fonts, segoe);

        if (!File.Exists(path))
        {
            string arial = faceName switch
            {
                "segoe-b" => "arialbd.ttf",
                "segoe-i" => "ariali.ttf",
                "segoe-bi" => "arialbi.ttf",
                _ => "arial.ttf"
            };
            path = Path.Combine(fonts, arial);
        }

        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }
}
