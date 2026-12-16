using System.Globalization;
using LiqTool.Core;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace LiqTool.App.Export;

/// <summary>
/// Builds a multi-page PDF in the spirit of a LinkWare report: one record per
/// section with header, metadata, the per-data-rate verdict table, and the
/// measured dB curves that LinkWare itself does not print.
/// </summary>
public static class PdfReportBuilder
{
    private static readonly XColor Green = XColor.FromArgb(0x2E, 0x7D, 0x32);
    private static readonly XColor Red = XColor.FromArgb(0xC6, 0x28, 0x28);
    private static readonly XColor Gray = XColor.FromArgb(0x61, 0x61, 0x61);
    private static readonly XColor HeadBg = XColor.FromArgb(0x1F, 0x3A, 0x5F);
    private static readonly XColor RowAlt = XColor.FromArgb(0xF0, 0xF3, 0xF7);
    private static readonly XColor HeadRow = XColor.FromArgb(0xDD, 0xE3, 0xEB);

    private const double Margin = 40;

    public static void Build(IEnumerable<TestRecord> records, string outputPath)
    {
        var list = records.ToList();
        using var doc = new PdfDocument();
        doc.Info.Title = "LinkIQ Report";
        doc.Info.Creator = "LIQ-Tool";

        string tmpDir = Path.Combine(Path.GetTempPath(), "LIQ-Tool_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            if (list.Count == 0)
            {
                doc.AddPage();
            }
            else
            {
                PageCursor? cur = null;
                foreach (var rec in list)
                {
                    cur = new PageCursor(doc);   // each record starts on a fresh page
                    RenderRecord(cur, rec, tmpDir);
                    cur.Dispose();
                }
            }
            doc.Save(outputPath);
        }
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { /* ignore */ }
        }
    }

    private static void RenderRecord(PageCursor cur, TestRecord rec, string tmpDir)
    {
        var gfx = cur.Gfx;
        double w = cur.ContentWidth;

        var hTitle = new XFont("Segoe UI", 15, XFontStyleEx.Bold);
        var hLabel = new XFont("Segoe UI", 9, XFontStyleEx.Bold);
        var hText = new XFont("Segoe UI", 9, XFontStyleEx.Regular);
        var hSection = new XFont("Segoe UI", 11, XFontStyleEx.Bold);

        // ---- header band ----
        double bandH = 34;
        gfx.DrawRectangle(new XSolidBrush(HeadBg), Margin, cur.Y, w, bandH);
        gfx.DrawString(rec.CableId, hTitle, XBrushes.White,
            new XRect(Margin + 10, cur.Y, w - 120, bandH), XStringFormats.CenterLeft);

        XColor pill = rec.Result switch
        {
            TestResult.Pass => Green,
            TestResult.Fail => Red,
            _ => Gray
        };
        double pillW = 90, pillH = 22;
        double pillX = Margin + w - pillW - 10, pillY = cur.Y + (bandH - pillH) / 2;
        gfx.DrawRoundedRectangle(new XSolidBrush(pill), pillX, pillY, pillW, pillH, 8, 8);
        gfx.DrawString(rec.ResultText, new XFont("Segoe UI", 11, XFontStyleEx.Bold), XBrushes.White,
            new XRect(pillX, pillY, pillW, pillH), XStringFormats.Center);

        cur.Advance(bandH + 14);

        // ---- metadata grid (two columns) ----
        var meta = new List<(string, string)>
        {
            ("Grenzwert (Limit)", rec.Standard ?? "-"),
            ("Datum", rec.TimestampLocal == DateTime.MinValue ? "-" : rec.TimestampLocal.ToString("dd.MM.yyyy HH:mm:ss")),
            ("Länge", $"{Fmt(rec.LengthM)} m  /  {Fmt(rec.LengthF)} ft"),
            ("NVP", Fmt(rec.Nvp)),
            ("Laufzeit (delay)", $"{Fmt(rec.OverallDelayNs)} ns"),
            ("Temperatur", rec.TemperatureC.HasValue ? $"{Fmt(rec.TemperatureC.Value)} °C" : "-"),
            ("Gewählte Rate", rec.SelectedRate ?? "-"),
            ("Bediener", string.IsNullOrWhiteSpace(rec.Operator) ? "-" : rec.Operator!)
        };

        double colW = w / 2;
        double rowH = 16;
        double startY = cur.Y;
        for (int i = 0; i < meta.Count; i++)
        {
            double cx = Margin + (i % 2) * colW;
            double cy = startY + (i / 2) * rowH;
            gfx.DrawString(meta[i].Item1 + ":", hLabel, XBrushes.Black,
                new XRect(cx, cy, 120, rowH), XStringFormats.CenterLeft);
            gfx.DrawString(meta[i].Item2, hText, XBrushes.Black,
                new XRect(cx + 125, cy, colW - 130, rowH), XStringFormats.CenterLeft);
        }
        cur.Advance(((meta.Count + 1) / 2) * rowH + 14);

        // ---- data-rate verdict table ----
        if (rec.RateGrades.Count > 0)
        {
            gfx.DrawString("Ergebnis je Datenrate", hSection, XBrushes.Black,
                new XRect(Margin, cur.Y, w, 18), XStringFormats.TopLeft);
            cur.Advance(20);

            double c1 = w * 0.45, c2 = w * 0.25, c3 = w * 0.30;
            double th = 18;

            gfx.DrawRectangle(new XSolidBrush(HeadRow), Margin, cur.Y, w, th);
            gfx.DrawString("Datenrate", hLabel, XBrushes.Black, new XRect(Margin + 6, cur.Y, c1, th), XStringFormats.CenterLeft);
            gfx.DrawString("Ergebnis", hLabel, XBrushes.Black, new XRect(Margin + c1, cur.Y, c2, th), XStringFormats.CenterLeft);
            gfx.DrawString("Details", hLabel, XBrushes.Black, new XRect(Margin + c1 + c2, cur.Y, c3, th), XStringFormats.CenterLeft);
            cur.Advance(th);

            int r = 0;
            foreach (var g in rec.RateGrades)
            {
                if (r % 2 == 1)
                    gfx.DrawRectangle(new XSolidBrush(RowAlt), Margin, cur.Y, w, th);

                gfx.DrawString(g.DisplayRate, hText, XBrushes.Black,
                    new XRect(Margin + 6, cur.Y, c1, th), XStringFormats.CenterLeft);
                gfx.DrawString(g.IsPass ? "PASS" : "FAIL", new XFont("Segoe UI", 9, XFontStyleEx.Bold),
                    new XSolidBrush(g.IsPass ? Green : Red),
                    new XRect(Margin + c1, cur.Y, c2, th), XStringFormats.CenterLeft);
                gfx.DrawString(g.IsPass ? "" : FriendlyFail(g.Overall), hText, XBrushes.Black,
                    new XRect(Margin + c1 + c2, cur.Y, c3, th), XStringFormats.CenterLeft);
                cur.Advance(th);
                r++;
            }
            cur.Advance(14);
        }

        // ---- curves ----
        var groups = PlotBuilder.GroupsInRecord(rec);
        if (groups.Count == 0)
        {
            gfx.DrawString("Keine Frequenz-Messkurven in diesem Datensatz (z. B. Wiremap-Abbruch).",
                hText, XBrushes.Black, new XRect(Margin, cur.Y, w, 20), XStringFormats.TopLeft);
            return;
        }

        const double plotH = 215;
        foreach (var kind in groups)
        {
            cur.EnsureSpace(plotH);
            string png = MakeSafe(Path.Combine(tmpDir, $"{Sanitize(rec.CableId)}_{kind}_{Guid.NewGuid():N}.png"));
            PlotBuilder.RenderPng(rec, kind, png, (int)(w * 1.6), (int)(plotH * 1.6));
            using (var img = XImage.FromFile(png))
                cur.Gfx.DrawImage(img, Margin, cur.Y, w, plotH);
            cur.Advance(plotH + 12);
        }
    }

    private static string Sanitize(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            s = s.Replace(c, '_');
        return s;
    }

    private static string MakeSafe(string path) =>
        Path.Combine(Path.GetDirectoryName(path)!, Sanitize(Path.GetFileName(path)));

    private static string FriendlyFail(string overall) => overall switch
    {
        "FailedNEXT" => "NEXT",
        "FailedIL" => "Insertion Loss",
        "FailedRL" => "Return Loss",
        "FailedWiremap" => "Wiremap",
        _ => overall.StartsWith("Failed") ? overall[6..] : overall
    };

    private static string Fmt(double v) => v.ToString("0.##", CultureInfo.CurrentCulture);

    /// <summary>Tracks the current page, its graphics and the Y write position.</summary>
    private sealed class PageCursor : IDisposable
    {
        private readonly PdfDocument _doc;
        public PdfPage Page { get; private set; } = null!;
        public XGraphics Gfx { get; private set; } = null!;
        public double Y { get; private set; }

        public PageCursor(PdfDocument doc)
        {
            _doc = doc;
            NewPage();
        }

        public double ContentWidth => Page.Width.Point - 2 * Margin;
        private double BottomLimit => Page.Height.Point - Margin;

        public void Advance(double dy) => Y += dy;

        public void EnsureSpace(double needed)
        {
            if (Y + needed > BottomLimit)
                NewPage();
        }

        private void NewPage()
        {
            Gfx?.Dispose();
            Page = _doc.AddPage();
            Page.Size = PdfSharp.PageSize.A4;
            Gfx = XGraphics.FromPdfPage(Page);
            Y = Margin;
        }

        public void Dispose() => Gfx?.Dispose();
    }
}
