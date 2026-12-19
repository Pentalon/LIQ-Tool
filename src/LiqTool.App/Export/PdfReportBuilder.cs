using System.Globalization;
using LiqTool.Core;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace LiqTool.App.Export;

/// <summary>
/// Builds a multi-page PDF modelled on the Fluke LinkWare report: optional
/// overview + statistics pages, then one detail section per record with the
/// blue header band, the Belegungsplan (wiremap) and length boxes, the measured
/// dB curves, and the per-data-rate table. The Fluke logo is replaced by a
/// configurable heading.
/// </summary>
public static class PdfReportBuilder
{
    private static readonly XColor Green = XColor.FromArgb(0x2E, 0x7D, 0x32);
    private static readonly XColor Red = XColor.FromArgb(0xC6, 0x28, 0x28);
    private static readonly XColor Gray = XColor.FromArgb(0x61, 0x61, 0x61);
    private static readonly XColor BandBg = XColor.FromArgb(0xDC, 0xEA, 0xF7);
    private static readonly XColor BoxBorder = XColor.FromArgb(0x9A, 0xA7, 0xB4);
    private static readonly XColor HeadRow = XColor.FromArgb(0xDD, 0xE3, 0xEB);
    private static readonly XColor RowAlt = XColor.FromArgb(0xF2, 0xF5, 0xF9);

    private const double Margin = 36;

    /// <summary>Height kept free at the bottom of every page for the footer (five lines on a tinted band).</summary>
    private const double FooterReserve = 70;
    private const double FooterPitch = 9;
    private const double FooterInset = 10;   // text distance from the band's left/right edge, as in the header band

    static PdfReportBuilder()
    {
        // PdfSharp 6 does not resolve system fonts by default; install a resolver
        // that serves the Windows fonts so "Segoe UI" (and fallbacks) are available.
        try
        {
            if (PdfSharp.Fonts.GlobalFontSettings.FontResolver is null)
                PdfSharp.Fonts.GlobalFontSettings.FontResolver = new WindowsFontResolver();
        }
        catch { /* already set elsewhere */ }
    }

    public static void Build(IReadOnlyList<TestRecord> records, string outputPath,
        string reportTitle, bool includeOverview, string sourceName, bool curvesOnTwoPages = false)
    {
        using var doc = new PdfDocument();
        doc.Info.Title = reportTitle;
        doc.Info.Creator = $"{AppInfo.Name} {AppInfo.VersionWithCommit}";

        string tmpDir = Path.Combine(Path.GetTempPath(), "LIQ-Tool_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            if (records.Count == 0)
            {
                doc.AddPage();
            }
            else
            {
                if (includeOverview)
                {
                    RenderOverview(doc, records, reportTitle, sourceName);
                    RenderStatistics(doc, records, reportTitle, sourceName);
                }
                foreach (var rec in records)
                {
                    using var cur = new PageCursor(doc);
                    DrawHeading(cur, reportTitle);
                    if (rec.IsCableTest)
                        RenderCableRecord(cur, rec, tmpDir, reportTitle, sourceName, curvesOnTwoPages);
                    else
                        RenderInfoRecord(cur, rec);
                    DrawFooter(cur, rec, sourceName);
                }
            }
            doc.Save(outputPath);
        }
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { /* ignore */ }
        }
    }

    // ---------------- per-record (cable) ----------------

    private static void RenderCableRecord(PageCursor cur, TestRecord rec, string tmpDir,
        string reportTitle, string sourceName, bool curvesOnTwoPages)
    {
        double w = cur.ContentWidth;

        DrawHeaderBand(cur, rec);

        // two boxes: Belegungsplan (left) + Länge (right)
        double gap = 12;
        double boxW = (w - gap) / 2;
        double boxH = 140;
        double boxTop = cur.Y;

        DrawWiremapBox(cur, rec, tmpDir, Margin, boxTop, boxW, boxH);
        DrawLengthBox(cur, rec, Margin + boxW + gap, boxTop, boxW, boxH);
        cur.SetY(boxTop + boxH + 10);

        var groups = PlotBuilder.GroupsInRecord(rec);
        if (!curvesOnTwoPages || groups.Count == 0)
        {
            // one page: curves, then the data-rate table (graph before the table)
            DrawCurves(cur, rec, tmpDir);
            DrawRateTable(cur, rec);
            return;
        }

        // Two pages. Page 1: the first diagram (Insertion Loss) fills everything between
        // the two boxes and the data-rate table.
        double tableSpace = rec.RateGrades.Count == 0 ? 0 : RateTableHeight(rec) + 4;
        double firstH = cur.BottomLimit - cur.Y - PlotGap - tableSpace - 0.5;
        DrawPlot(cur, rec, groups[0], tmpDir, firstH);
        DrawRateTable(cur, rec);
        if (groups.Count == 1) return;

        // Page 2: same heading, header band and footer; the remaining diagrams share the
        // whole height in between. Belegungsplan, Länge and Datenraten are not repeated.
        DrawFooter(cur, rec, sourceName);
        cur.NewPage();
        DrawHeading(cur, reportTitle);
        DrawHeaderBand(cur, rec);

        int rest = groups.Count - 1;
        double eachH = (cur.BottomLimit - cur.Y) / Math.Max(2, rest) - PlotGap;
        for (int i = 1; i < groups.Count; i++)
            DrawPlot(cur, rec, groups[i], tmpDir, eachH);
    }

    private static void DrawHeaderBand(PageCursor cur, TestRecord rec)
    {
        var gfx = cur.Gfx;
        double w = cur.ContentWidth;
        double bandH = 100;
        double x = Margin, y = cur.Y;

        gfx.DrawRectangle(new XSolidBrush(BandBg), x, y, w, bandH);

        var bold = new XFont("Segoe UI", 11, XFontStyleEx.Bold);
        var lbl = new XFont("Segoe UI", 8.5, XFontStyleEx.Regular);

        double colL = x + 10;
        double colR = x + w * 0.55;
        double ly = y + 8;

        gfx.DrawString($"{Loc.Field("Kabelkennung")}: {rec.CableId}", bold, XBrushes.Black,
            new XRect(colL, ly, w * 0.5, 16), XStringFormats.TopLeft);

        string ts = rec.TimestampLocal == DateTime.MinValue ? "-" : rec.TimestampLocal.ToString("dd-MM-yyyy HH:mm:ss");
        var left = new (string, string)[]
        {
            (Loc.Field("Datum/Uhrzeit"), ts),
            (Loc.Field("NVP"), NvpText(rec.Nvp)),
            (Loc.Field("Schirmungstest"), rec.ShieldTest ?? "-"),
            (Loc.Field("Crossovers erlaubt"), rec.CrossoversAllowed ?? "-"),
            (Loc.Field("Pinbelegung"), rec.Pinout ?? "T568A"),
            (Loc.Field("Grenze"), rec.Standard ?? "-")
        };
        double yy = ly + 18;
        foreach (var (k, v) in left)
        {
            gfx.DrawString($"{k}: {v}", lbl, XBrushes.Black, new XRect(colL, yy, w * 0.5, 12), XStringFormats.TopLeft);
            yy += 12;
        }

        // right column: result + serial + sw
        var titleBold = new XFont("Segoe UI", 11, XFontStyleEx.Bold);
        string summaryLabel = Loc.Field("Testzusammenfassung") + ": ";
        gfx.DrawString(summaryLabel, titleBold, XBrushes.Black,
            new XRect(colR, ly, w * 0.45, 16), XStringFormats.TopLeft);
        double tw = gfx.MeasureString(summaryLabel, titleBold).Width;
        gfx.DrawString(rec.ResultText, titleBold, new XSolidBrush(ResultColor(rec.Result)),
            new XRect(colR + tw, ly, w * 0.45, 16), XStringFormats.TopLeft);

        var right = new List<(string, string)>
        {
            (Loc.Field("Gerät"), rec.DeviceName ?? "-"),
            (Loc.Field("Seriennummer"), rec.SerialNumber ?? "-"),
            (Loc.Field("Software-Version"), rec.SwVersion ?? "-"),
            (Loc.Field("Kalibrierdatum"), rec.CalibrationDate?.ToString("dd-MM-yyyy") ?? "-"),
            (Loc.Field("Grenzwert-Version"), string.IsNullOrWhiteSpace(rec.TestLimitVersion) ? "-" : rec.TestLimitVersion!)
        };
        // The user's note from the companion file, if there is one: a single line,
        // shortened with "…" where it would run out of the band.
        if (!string.IsNullOrWhiteSpace(rec.Note))
            right.Add((Loc.Field("Notiz"), rec.Note!.Replace("\r", "").Replace("\n", " ").Trim()));

        double ry = ly + 18;
        double rightRoom = x + w - 10 - colR;
        foreach (var (k, v) in right)
        {
            gfx.DrawString(FitText(gfx, $"{k}: {v}", lbl, rightRoom), lbl, XBrushes.Black,
                new XRect(colR, ry, w * 0.45, 12), XStringFormats.TopLeft);
            ry += 12;
        }

        cur.SetY(y + bandH + 10);
    }

    private static void DrawWiremapBox(PageCursor cur, TestRecord rec, string tmpDir,
        double x, double y, double w, double h)
    {
        var gfx = cur.Gfx;
        gfx.DrawRectangle(new XPen(BoxBorder, 0.75), x, y, w, h);

        var lbl = new XFont("Segoe UI", 8.5, XFontStyleEx.Bold);
        var txt = new XFont("Segoe UI", 8.5, XFontStyleEx.Regular);

        bool wmPass = rec.WiremapPassed;
        string wmStatus = wmPass ? Loc.Pass : Loc.Fail;

        string wmLabel = $"{Loc.Field("Belegungsplan")} ({rec.Pinout ?? "T568A"}): ";
        gfx.DrawString(wmLabel, lbl, XBrushes.Black,
            new XRect(x + 6, y + 5, w - 12, 13), XStringFormats.TopLeft);
        double lw = gfx.MeasureString(wmLabel, lbl).Width;
        gfx.DrawString(wmStatus, lbl, new XSolidBrush(wmPass ? Green : Red),
            new XRect(x + 6 + lw, y + 5, w - 12 - lw, 13), XStringFormats.TopLeft);

        // wiremap image (Fluke's own SVG)
        double imgY = y + 22;
        double imgH = h - 44;
        double imgW = w - 12;
        string png = Path.Combine(tmpDir, $"wm_{Guid.NewGuid():N}.png");
        if (SvgRenderer.TryRenderToPng(rec.WiremapSvg, png, (int)(imgW * 2)))
        {
            try
            {
                using var img = XImage.FromFile(png);
                double ar = (double)img.PixelHeight / img.PixelWidth;
                double drawW = imgW, drawH = imgW * ar;
                if (drawH > imgH) { drawH = imgH; drawW = imgH / ar; }
                gfx.DrawImage(img, x + 6 + (imgW - drawW) / 2, imgY, drawW, drawH);
            }
            catch { /* ignore render issues */ }
        }
        else
        {
            gfx.DrawString(Loc.T("(Belegungsplan nicht darstellbar)", "(wire map cannot be drawn)"), txt, XBrushes.Gray,
                new XRect(x + 6, imgY, imgW, 14), XStringFormats.TopLeft);
        }

        gfx.DrawString($"{Loc.Field("Remote-ID")} : {rec.RemoteIdText ?? "-"}", txt, XBrushes.Black,
            new XRect(x + 6, y + h - 16, w - 12, 13), XStringFormats.TopLeft);
    }

    private static void DrawLengthBox(PageCursor cur, TestRecord rec, double x, double y, double w, double h)
    {
        var gfx = cur.Gfx;
        gfx.DrawRectangle(new XPen(BoxBorder, 0.75), x, y, w, h);

        var lbl = new XFont("Segoe UI", 8.5, XFontStyleEx.Bold);
        var txt = new XFont("Segoe UI", 8.5, XFontStyleEx.Regular);

        gfx.DrawString($"{Loc.Field("Länge")}: {Fmt(rec.LengthM)} m", lbl, XBrushes.Black,
            new XRect(x + 6, y + 5, w - 12, 13), XStringFormats.TopLeft);

        double ty = y + 26;
        double c1 = (w - 12) * 0.5;
        gfx.DrawString(Loc.Field("Paar"), lbl, XBrushes.Black, new XRect(x + 6, ty, c1, 13), XStringFormats.TopLeft);
        gfx.DrawString(Loc.Field("Länge (m)"), lbl, XBrushes.Black, new XRect(x + 6 + c1, ty, c1, 13), XStringFormats.TopLeft);
        ty += 14;
        gfx.DrawLine(new XPen(BoxBorder, 0.5), x + 6, ty, x + w - 6, ty);
        ty += 4;

        foreach (var lp in rec.LengthPairs)
        {
            gfx.DrawString(lp.PairLabel, txt, XBrushes.Black, new XRect(x + 6, ty, c1, 13), XStringFormats.TopLeft);
            // Format from the raw value: the stored string uses whatever decimal
            // separator was set on the tester at test time ("10.0" vs "10,0").
            gfx.DrawString(Fmt(lp.LengthRawM), txt, XBrushes.Black, new XRect(x + 6 + c1, ty, c1, 13), XStringFormats.TopLeft);
            ty += 14;
        }
    }

    private static void DrawCurves(PageCursor cur, TestRecord rec, string tmpDir)
    {
        var groups = PlotBuilder.GroupsInRecord(rec);
        double w = cur.ContentWidth;
        const double plotH = 125;

        if (groups.Count == 0)
        {
            cur.Gfx.DrawString(Loc.T(
                    "Keine Frequenz-Messkurven in diesem Datensatz (z. B. Abbruch beim Belegungsplan).",
                    "No frequency sweep curves in this record (e.g. the test stopped at the wire map)."),
                new XFont("Segoe UI", 9, XFontStyleEx.Regular), XBrushes.Black,
                new XRect(Margin, cur.Y, w, 16), XStringFormats.TopLeft);
            cur.Advance(20);
            return;
        }

        foreach (var kind in groups)
        {
            cur.EnsureSpace(plotH);
            DrawPlot(cur, rec, kind, tmpDir, plotH);
        }
    }

    /// <summary>Vertical gap below every diagram.</summary>
    private const double PlotGap = 4;

    /// <summary>One diagram at the cursor, full content width, plotH points high; advances the cursor.</summary>
    private static void DrawPlot(PageCursor cur, TestRecord rec, ParamKind kind, string tmpDir, double plotH)
    {
        double w = cur.ContentWidth;
        string png = Path.Combine(tmpDir, $"plot_{kind}_{Guid.NewGuid():N}.png");
        double imgW = w - HintStripW;   // strip at the right for the "besser" arrow
        PlotBuilder.RenderPng(rec, kind, png, (int)(imgW * 1.6), (int)(plotH * 1.6));
        try
        {
            using var img = XImage.FromFile(png);
            cur.Gfx.DrawImage(img, Margin, cur.Y, imgW, plotH);
            DrawBetterHint(cur.Gfx, Margin + imgW + HintStripW / 2, cur.Y + plotH / 2 - 2,
                SweepMath.HigherIsBetter(kind));
            // Unit of the frequency axis, left of the plot at tick-label height.
            cur.Gfx.DrawString("MHz", new XFont("Segoe UI", 7, XFontStyleEx.Regular), XBrushes.Black,
                new XRect(Margin + 10, cur.Y + plotH - 12, 30, 10), XStringFormats.TopLeft);
        }
        catch { /* ignore */ }
        cur.Advance(plotH + PlotGap);
    }

    private const double HintStripW = 16;

    /// <summary>
    /// Reading aid right of a plot: the word "besser" written vertically plus an
    /// arrow pointing up (higher value is better) or down (lower value is better).
    /// (cx, cy) is the centre of the whole mark.
    /// </summary>
    private static void DrawBetterHint(XGraphics gfx, double cx, double cy, bool up)
    {
        const double arrowLen = 22, textLen = 28, gap = 4;
        const double headW = 6, headH = 7;
        double total = arrowLen + gap + textLen;
        double top = cy - total / 2;

        var color = XColor.FromArgb(0x40, 0x40, 0x40);
        var brush = new XSolidBrush(color);
        var pen = new XPen(color, 1.2);

        // arrow on the side it points to: above the word for "up", below it for "down"
        double arrowTop = up ? top : top + textLen + gap;
        double textCy = up ? top + arrowLen + gap + textLen / 2 : top + textLen / 2;

        if (up)
        {
            gfx.DrawLine(pen, cx, arrowTop + headH - 1, cx, arrowTop + arrowLen);
            gfx.DrawPolygon(brush, new[]
            {
                new XPoint(cx, arrowTop),
                new XPoint(cx - headW / 2, arrowTop + headH),
                new XPoint(cx + headW / 2, arrowTop + headH)
            }, XFillMode.Winding);
        }
        else
        {
            double tip = arrowTop + arrowLen;
            gfx.DrawLine(pen, cx, arrowTop, cx, tip - headH + 1);
            gfx.DrawPolygon(brush, new[]
            {
                new XPoint(cx, tip),
                new XPoint(cx - headW / 2, tip - headH),
                new XPoint(cx + headW / 2, tip - headH)
            }, XFillMode.Winding);
        }

        // the word, rotated to read bottom-to-top like the axis label on the left
        var state = gfx.Save();
        gfx.TranslateTransform(cx, textCy);
        gfx.RotateTransform(-90);
        gfx.DrawString(Loc.Better, new XFont("Segoe UI", 8, XFontStyleEx.Bold), brush,
            new XRect(-textLen / 2, -6, textLen, 12), XStringFormats.Center);
        gfx.Restore(state);
    }

    /// <summary>
    /// Data rates as two blocks side by side (first half of the rates left, second half right),
    /// each with rate, status and failure reason; no title row, the column heads say what it is.
    /// Kept low to leave the room to the plots. The selected rate is named as "Grenze" in the header band.
    /// </summary>
    private const double RateRowH = 14;

    /// <summary>Height of the data-rate box: header row plus half as many rows as there are rates.</summary>
    private static double RateTableHeight(TestRecord rec) =>
        3 + RateRowH * ((rec.RateGrades.Count + 1) / 2 + 1) + 3;

    private static void DrawRateTable(PageCursor cur, TestRecord rec)
    {
        int n = rec.RateGrades.Count;
        if (n == 0) return;

        double w = cur.ContentWidth;
        const double th = RateRowH;
        int rows = (n + 1) / 2;
        double boxH = RateTableHeight(rec);
        cur.EnsureSpace(boxH + 4);

        var gfx = cur.Gfx;
        var lbl = new XFont("Segoe UI", 8, XFontStyleEx.Bold);
        var txt = new XFont("Segoe UI", 8, XFontStyleEx.Regular);

        gfx.DrawRectangle(new XPen(BoxBorder, 0.75), Margin, cur.Y, w, boxH);
        double y = cur.Y + 3;

        double half = (w - 16) / 2;                              // width of one block
        double c1 = half * 0.30, c2 = half * 0.35, c3 = half * 0.35;
        double BlockX(int block) => Margin + 8 + block * half;

        gfx.DrawRectangle(new XSolidBrush(HeadRow), Margin + 4, y, w - 8, th);
        for (int block = 0; block < 2; block++)
        {
            double x = BlockX(block);
            gfx.DrawString(Loc.Field("Rate"), lbl, XBrushes.Black, new XRect(x, y, c1, th), XStringFormats.CenterLeft);
            gfx.DrawString(Loc.Field("Status"), lbl, XBrushes.Black, new XRect(x + c1, y, c2, th), XStringFormats.CenterLeft);
            gfx.DrawString(Loc.Field("Grund für Fehler"), lbl, XBrushes.Black, new XRect(x + c1 + c2, y, c3, th), XStringFormats.CenterLeft);
        }
        y += th;

        double rowsTop = y;
        for (int r = 0; r < rows; r++)
        {
            if (r % 2 == 1) gfx.DrawRectangle(new XSolidBrush(RowAlt), Margin + 4, y, w - 8, th);
            for (int block = 0; block < 2; block++)
            {
                int i = block * rows + r;
                if (i >= n) continue;
                var g = rec.RateGrades[i];
                double x = BlockX(block);

                gfx.DrawString(RateText(g.DisplayRate), txt, XBrushes.Black, new XRect(x, y, c1, th), XStringFormats.CenterLeft);

                XColor sc = g.State switch { RateState.Pass => Green, RateState.Fail => Red, _ => Gray };
                gfx.DrawString(g.StatusText, txt, new XSolidBrush(sc),
                    new XRect(x + c1, y, c2, th), XStringFormats.CenterLeft);
                if (!string.IsNullOrEmpty(g.FailureDetail))
                    gfx.DrawString(g.FailureDetail, txt, new XSolidBrush(Red),
                        new XRect(x + c1 + c2, y, c3, th), XStringFormats.CenterLeft);
            }
            y += th;
        }

        // thin divider between the two blocks
        double divX = BlockX(1) - 6;
        gfx.DrawLine(new XPen(BoxBorder, 0.5), divX, rowsTop - th, divX, y);

        cur.SetY(cur.Y + boxH + 4);
    }

    // ---------------- switch/PoE record ----------------

    private static void RenderInfoRecord(PageCursor cur, TestRecord rec)
    {
        DrawHeaderBand(cur, rec);
        cur.Gfx.DrawString(Loc.T(
                "Switch/PoE-Messung — Detailauswertung noch nicht implementiert.",
                "Switch/PoE measurement — detailed evaluation not implemented yet."),
            new XFont("Segoe UI", 10, XFontStyleEx.Regular), XBrushes.Black,
            new XRect(Margin, cur.Y, cur.ContentWidth, 18), XStringFormats.TopLeft);
    }

    // ---------------- overview + statistics ----------------

    private static void RenderOverview(PdfDocument doc, IReadOnlyList<TestRecord> records,
        string title, string sourceName)
    {
        using var cur = new PageCursor(doc);
        DrawHeading(cur, title);
        double w = cur.ContentWidth;

        cur.Gfx.DrawString(sourceName, new XFont("Segoe UI", 10, XFontStyleEx.Bold), XBrushes.Black,
            new XRect(Margin, cur.Y, w, 16), XStringFormats.TopLeft);
        cur.Advance(22);

        var lbl = new XFont("Segoe UI", 8, XFontStyleEx.Bold);
        var txt = new XFont("Segoe UI", 8, XFontStyleEx.Regular);
        double th = 15;
        double[] cw = { w * 0.30, w * 0.18, w * 0.14, w * 0.12, w * 0.10, w * 0.16 };
        string[] head =
        {
            Loc.Field("Kabelkennung"), Loc.Field("Übersicht"), Loc.Field("Grenzwert"),
            Loc.Field("Länge"), Loc.Field("Reserve"), Loc.Field("Datum/Uhrzeit")
        };

        void Header()
        {
            double cx = Margin;
            for (int i = 0; i < head.Length; i++)
            {
                cur.Gfx.DrawString(head[i], lbl, XBrushes.Black, new XRect(cx, cur.Y, cw[i], th), XStringFormats.CenterLeft);
                cx += cw[i];
            }
            cur.Advance(th);
            cur.Gfx.DrawLine(new XPen(BoxBorder, 0.5), Margin, cur.Y, Margin + w, cur.Y);
            cur.Advance(3);
        }
        Header();

        foreach (var rec in records)
        {
            if (cur.Y + th > cur.BottomLimit)
            {
                DrawPageNumber(cur);
                cur.NewPage();
                DrawHeading(cur, title);
                Header();
            }
            double cx = Margin;
            string[] cells =
            {
                rec.CableId,
                rec.ResultText,
                rec.Standard ?? "-",
                $"{Fmt(rec.LengthM)} m",
                "N.A.",
                rec.TimestampLocal == DateTime.MinValue ? "-" : rec.TimestampLocal.ToString("dd-MM-yyyy HH:mm")
            };
            for (int i = 0; i < cells.Length; i++)
            {
                XBrush b = (i == 1)
                    ? new XSolidBrush(ResultColor(rec.Result))
                    : XBrushes.Black;
                cur.Gfx.DrawString(cells[i], i == 1 ? lbl : txt, b, new XRect(cx, cur.Y, cw[i], th), XStringFormats.CenterLeft);
                cx += cw[i];
            }
            cur.Advance(th);
        }
        DrawPageNumber(cur);
    }

    private static void RenderStatistics(PdfDocument doc, IReadOnlyList<TestRecord> records,
        string title, string sourceName)
    {
        using var cur = new PageCursor(doc);
        DrawHeading(cur, title);
        var gfx = cur.Gfx;
        double w = cur.ContentWidth;

        gfx.DrawString(sourceName, new XFont("Segoe UI", 10, XFontStyleEx.Bold), XBrushes.Black,
            new XRect(Margin, cur.Y, w, 16), XStringFormats.TopLeft);
        cur.Advance(26);

        double totalLen = records.Sum(r => r.LengthM);
        int pass = records.Count(r => r.Result == TestResult.Pass);
        int fail = records.Count(r => r.Result == TestResult.Fail);
        int info = records.Count(r => r.Result == TestResult.Info);

        var rows = new (string, string)[]
        {
            (Loc.T("Gesamte Länge:", "Total length:"), $"{Fmt(totalLen)} m"),
            (Loc.T("Anzahl der Berichte:", "Number of reports:"), records.Count.ToString()),
            (Loc.T("Zahl der Fehlerfrei-Berichte:", "Number of passing reports:"), pass.ToString()),
            (Loc.T("Zahl der Fehler-Berichte:", "Number of failing reports:"), fail.ToString()),
            (Loc.T("Warnung: Anzahl der Berichte", "Warning: number of reports"), "0"),
            (Loc.T("Nur Dokumentation:", "Documentation only:"), info.ToString())
        };
        var txt = new XFont("Segoe UI", 9.5, XFontStyleEx.Regular);
        foreach (var (k, v) in rows)
        {
            gfx.DrawString(k, txt, XBrushes.Black, new XRect(Margin, cur.Y, 220, 16), XStringFormats.TopLeft);
            gfx.DrawString(v, txt, XBrushes.Black, new XRect(Margin + 220, cur.Y, 120, 16), XStringFormats.TopLeft);
            cur.Advance(16);
        }
        DrawPageNumber(cur);
    }

    // ---------------- shared chrome ----------------

    private static void DrawHeading(PageCursor cur, string title)
    {
        cur.Gfx.DrawString(title, new XFont("Segoe UI", 13, XFontStyleEx.Bold),
            new XSolidBrush(XColor.FromArgb(0x1F, 0x3A, 0x5F)),
            new XRect(Margin, cur.Y, cur.ContentWidth, 20), XStringFormats.TopLeft);
        cur.Advance(22);
    }

    /// <summary>
    /// Footer in the arrangement of the LinkWare report: project and location of the link on the
    /// left and in the middle, source file and page number in the last line.
    /// </summary>
    private static void DrawFooter(PageCursor cur, TestRecord rec, string sourceName)
    {
        var gfx = cur.Gfx;
        double w = cur.ContentWidth;
        var bold = new XFont("Segoe UI", 7.5, XFontStyleEx.Bold);
        var plain = new XFont("Segoe UI", 7.5, XFontStyleEx.Regular);

        // Light-blue band behind the footer, same colour and width as the header band.
        double bandTop = cur.Page.Height.Point - FooterReserve + 2;
        double bandH = 4 + 4 * FooterPitch + 10 + 4;   // padding + five lines + padding
        gfx.DrawRectangle(new XSolidBrush(BandBg), Margin, bandTop, w, bandH);

        double y = bandTop + 4;
        double xLeft = Margin + FooterInset;
        double xMid = Margin + w * 0.50;      // second block (Stockwerk, Raum, Rack, Patch) starts at the middle
        double midW = w * 0.50 - FooterInset;

        // The last line holds three texts: file name left, credit centred, page number right.
        string credit = $"{Loc.T("Erstellt mit", "Created with")} {AppInfo.Name} {AppInfo.VersionWithCommit} {AppInfo.Credits}";
        double creditLeft = Margin + (w - gfx.MeasureString(credit, plain).Width) / 2;

        // Reading order: down the left block, then down the second block, the file name last
        // (Projekt, Kunde, Ort, Gebäude | Stockwerk, Raum, Rack, Patch | Datei).
        var left = new (string Label, string Value)[]
        {
            (Loc.Field("Projekt"), OrNotSet(rec.Project)),
            (Loc.Field("Kunde"), OrNotSet(rec.Customer)),
            (Loc.Field("Ort"), OrNotSet(rec.Site)),
            (Loc.Field("Gebäude"), OrNotSet(rec.Building)),
            (Loc.Field("Datei"), sourceName)
        };
        var middle = new (string Label, string Value)[]
        {
            (Loc.Field("Stockwerk"), OrNotSet(rec.Floor)),
            (Loc.Field("Raum"), OrNotSet(rec.Room)),
            (Loc.Field("Rack"), OrNotSet(rec.Rack)),
            (Loc.Field("Patch"), OrNotSet(rec.Patch))
        };

        // Within a block all values start at the same x: right after the longest label.
        double LabelColumn((string Label, string Value)[] rows) =>
            rows.Max(r => gfx.MeasureString(r.Label + ":", bold).Width) + 4;
        double xLeftValue = xLeft + LabelColumn(left);
        double xMidValue = xMid + LabelColumn(middle);

        // A long file name is shortened with "…" so it ends before the centred text.
        int fileRow = left.Length - 1;
        left[fileRow] = (left[fileRow].Label, FitText(gfx, sourceName, bold, creditLeft - 8 - xLeftValue));

        for (int i = 0; i < left.Length; i++)
        {
            double yy = y + i * FooterPitch;
            gfx.DrawString(left[i].Label + ":", bold, XBrushes.Black,
                new XRect(xLeft, yy, xLeftValue - xLeft, 10), XStringFormats.TopLeft);
            // A long value ends with "…" before the second block (the file name was fitted above).
            string value = i == fileRow ? left[i].Value : FitText(gfx, left[i].Value, bold, xMid - 8 - xLeftValue);
            gfx.DrawString(value, bold, XBrushes.Black,
                new XRect(xLeftValue, yy, w * 0.6, 10), XStringFormats.TopLeft);
        }
        for (int i = 0; i < middle.Length; i++)
        {
            double yy = y + i * FooterPitch;
            gfx.DrawString(middle[i].Label + ":", bold, XBrushes.Black,
                new XRect(xMid, yy, xMidValue - xMid, 10), XStringFormats.TopLeft);
            gfx.DrawString(FitText(gfx, middle[i].Value, bold, Margin + w - FooterInset - xMidValue), bold, XBrushes.Black,
                new XRect(xMidValue, yy, midW, 10), XStringFormats.TopLeft);
        }

        // Which program version produced this report: last line, centred on the band,
        // between the file name (left) and the page number (right).
        gfx.DrawString(credit, plain, XBrushes.Black,
            new XRect(Margin, y + 4 * FooterPitch, w, 10), XStringFormats.TopCenter);

        DrawPageNumber(cur, FooterInset);
    }

    /// <summary>The text itself if it fits into maxWidth, otherwise its beginning followed by "…".</summary>
    private static string FitText(XGraphics gfx, string text, XFont font, double maxWidth)
    {
        if (gfx.MeasureString(text, font).Width <= maxWidth) return text;
        string cut = text;
        while (cut.Length > 1 && gfx.MeasureString(cut + "…", font).Width > maxWidth)
            cut = cut.Substring(0, cut.Length - 1);
        return cut + "…";
    }

    /// <summary>"Seite n" at the right end of the last footer line; inset is the distance from the right margin.</summary>
    private static void DrawPageNumber(PageCursor cur, double inset = 0)
    {
        double y = cur.Page.Height.Point - FooterReserve + 6 + 4 * FooterPitch;
        cur.Gfx.DrawString($"{Loc.Field("Seite")} {cur.PageNumber}", new XFont("Segoe UI", 7.5, XFontStyleEx.Bold), XBrushes.Black,
            new XRect(Margin, y, cur.ContentWidth - inset, 10), XStringFormats.TopRight);
    }

    private static string OrNotSet(string? value) => string.IsNullOrWhiteSpace(value) ? Loc.NotSet : value;

    // ---------------- helpers ----------------

    private static XColor ResultColor(TestResult r) => r switch
    {
        TestResult.Pass => Green,
        TestResult.Fail => Red,
        _ => Gray
    };

    private static string NvpText(double nvp)
    {
        double pct = nvp <= 1 ? nvp * 100 : nvp;
        return $"{pct:0}%";
    }

    private static string Fmt(double v) => v.ToString("0.0", Loc.Numbers);

    /// <summary>"2.5GBASE-T" -> "2,5GBASE-T" under a comma culture, as LinkWare prints it.</summary>
    private static string RateText(string displayRate) =>
        displayRate.Replace("2.5G", 2.5.ToString("0.0", Loc.Numbers) + "G");

    /// <summary>Tracks the current page, its graphics and the Y write position.</summary>
    private sealed class PageCursor : IDisposable
    {
        private readonly PdfDocument _doc;
        public PdfPage Page { get; private set; } = null!;
        public XGraphics Gfx { get; private set; } = null!;
        public double Y { get; private set; }

        public PageCursor(PdfDocument doc) { _doc = doc; NewPage(); }

        public double ContentWidth => Page.Width.Point - 2 * Margin;
        public double BottomLimit => Page.Height.Point - FooterReserve;

        /// <summary>Number of the page being drawn (it is always the last one of the document).</summary>
        public int PageNumber => _doc.PageCount;

        public void Advance(double dy) => Y += dy;
        public void SetY(double y) => Y = y;

        public void EnsureSpace(double needed)
        {
            if (Y + needed > BottomLimit) NewPage();
        }

        public void NewPage()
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
