using LiqTool.Core;
using ScottPlot;

namespace LiqTool.App;

/// <summary>
/// Builds ScottPlot plots for a record's swept parameters, grouped by family
/// (Insertion Loss / Return Loss / NEXT / ...). Shared by the on-screen view
/// and the PDF renderer so both look identical.
/// </summary>
public static class PlotBuilder
{
    private static readonly string[] Palette =
    {
        "#1f77b4", "#d62728", "#2ca02c", "#ff7f0e",
        "#9467bd", "#8c564b", "#e377c2", "#17becf"
    };

    /// <summary>Parameter families present in a record, in display order.</summary>
    public static List<ParamKind> GroupsInRecord(TestRecord rec)
    {
        var order = new[]
        {
            ParamKind.InsertionLoss, ParamKind.ReturnLoss, ParamKind.Next,
            ParamKind.PsNext, ParamKind.AcrN, ParamKind.AcrF, ParamKind.Other
        };
        return order.Where(k => rec.Sweeps.Any(s => s.Kind == k && s.HasData)).ToList();
    }

    /// <summary>Configure an existing plot with all curves of one parameter family.</summary>
    public static void Configure(Plot plt, TestRecord rec, ParamKind kind)
    {
        plt.Clear();

        var curves = rec.Sweeps.Where(s => s.Kind == kind && s.HasData).ToList();
        int ci = 0;
        foreach (var s in curves)
        {
            // Drop NaN points so lines don't jump.
            var xs = new List<double>(s.PointCount);
            var ys = new List<double>(s.PointCount);
            for (int i = 0; i < s.PointCount; i++)
            {
                if (double.IsNaN(s.LossDb[i])) continue;
                xs.Add(s.FreqMhz[i]);
                ys.Add(s.LossDb[i]);
            }
            if (xs.Count == 0) continue;

            var sp = plt.Add.Scatter(xs.ToArray(), ys.ToArray());
            sp.LegendText = string.IsNullOrEmpty(s.PairLabel) ? s.Name : s.PairLabel;
            sp.MarkerSize = 0;
            sp.LineWidth = 1.5f;
            sp.Color = ScottPlot.Color.FromHex(Palette[ci % Palette.Length]);
            ci++;
        }

        plt.Title($"{SweepMath.KindLabel(kind)} — {rec.CableId}");
        plt.XLabel("Frequenz (MHz)");
        plt.YLabel("Loss (dB)");
        plt.ShowLegend();
    }

    /// <summary>Render a single-family plot to a PNG file (used by the PDF report).</summary>
    public static void RenderPng(TestRecord rec, ParamKind kind, string pngPath, int width = 900, int height = 480)
    {
        var plt = new Plot();
        Configure(plt, rec, kind);
        plt.SavePng(pngPath, width, height);
    }
}
