using System.Globalization;
using System.Text;

namespace LiqTool.Core;

/// <summary>
/// CSV export of the measured dB curves and of a record summary.
/// Uses invariant decimal points and ';' as the field separator so the files
/// open cleanly in a German Excel without re-parsing. Change <see cref="Separator"/>
/// if you prefer ','.
/// </summary>
public static class CsvExporter
{
    public static char Separator { get; set; } = ';';

    /// <summary>
    /// Write one wide CSV for a single record: column 1 = frequency in MHz,
    /// then one column per swept parameter holding loss in dB.
    /// Only parameters that actually carry data are written.
    /// </summary>
    public static void ExportCurves(TestRecord rec, string path)
    {
        var withData = rec.Sweeps.Where(s => s.HasData).ToList();
        var sb = new StringBuilder();

        // header
        sb.Append("Frequency_MHz");
        foreach (var s in withData)
            sb.Append(Separator).Append($"{s.Name}_dB");
        sb.AppendLine();

        if (withData.Count == 0)
        {
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            return;
        }

        // all sweeps share the same axis; use the longest as reference
        var axis = withData.OrderByDescending(s => s.PointCount).First().FreqMhz;
        for (int i = 0; i < axis.Length; i++)
        {
            sb.Append(F(axis[i]));
            foreach (var s in withData)
            {
                double v = i < s.LossDb.Length ? s.LossDb[i] : double.NaN;
                sb.Append(Separator).Append(double.IsNaN(v) ? "" : F(v));
            }
            sb.AppendLine();
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    /// <summary>
    /// Write a summary CSV over all records: metadata plus overall result and
    /// per-data-rate verdicts.
    /// </summary>
    public static void ExportSummary(IEnumerable<TestRecord> records, string path)
    {
        var list = records.ToList();
        var sb = new StringBuilder();

        string[] head =
        {
            "CableId", "Result", "Standard", "Date", "Length_m", "Length_ft",
            "NVP", "OverallDelay_ns", "Temperature_C", "SelectedRate", "HasCurves",
            // appended after the original columns; a field that is not set stays empty
            "Project", "Site", "Building", "Floor", "Room", "Rack", "Patch",
            // the user's own entries from the companion file
            "Customer", "Note"
        };
        sb.AppendLine(string.Join(Separator, head));

        foreach (var r in list)
        {
            string[] row =
            {
                Esc(r.CableId),
                r.ResultText,
                Esc(r.Standard ?? ""),
                r.TimestampLocal == DateTime.MinValue ? "" : r.TimestampLocal.ToString("yyyy-MM-dd HH:mm:ss"),
                F(r.LengthM),
                F(r.LengthF),
                F(r.Nvp),
                F(r.OverallDelayNs),
                r.TemperatureC.HasValue ? F(r.TemperatureC.Value) : "",
                Esc(r.SelectedRate ?? ""),
                r.HasSweeps ? "yes" : "no",
                Esc(r.Project ?? ""),
                Esc(r.Site ?? ""),
                Esc(r.Building ?? ""),
                Esc(r.Floor ?? ""),
                Esc(r.Room ?? ""),
                Esc(r.Rack ?? ""),
                Esc(r.Patch ?? ""),
                Esc(r.Customer ?? ""),
                Esc((r.Note ?? "").Replace("\r", "").Replace("\n", " "))
            };
            sb.AppendLine(string.Join(Separator, row));
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    private static string F(double v) =>
        double.IsNaN(v) ? "" : v.ToString("0.######", CultureInfo.InvariantCulture);

    private static string Esc(string s)
    {
        if (s.IndexOf(Separator) >= 0 || s.Contains('"') || s.Contains('\n'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }
}
