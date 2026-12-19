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

    /// <summary>
    /// Signal bandwidth of the data rates (half the symbol rate), drawn as vertical markers:
    /// 100BASE-TX 31.25 MHz (fundamental of the MLT-3 signal), 1000BASE-T 62.5 MHz,
    /// 2.5GBASE-T 100 MHz, 5GBASE-T 200 MHz, 10GBASE-T 400 MHz.
    /// 10BASE-T (10 MHz) is left out: it would sit on the left edge of a 0–420 MHz axis.
    /// </summary>
    private static readonly (double Mhz, string Label)[] RateMarkers =
    {
        (31.25, "100M"), (62.5, "1G"), (100, "2.5G"), (200, "5G"), (400, "10G")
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
    /// <param name="compact">
    /// Report mode: no title and no X label (the PDF prints "MHz" itself), the
    /// family name becomes the rotated Y label, legend horizontal in the upper left.
    /// </param>
    public static void Configure(Plot plt, TestRecord rec, ParamKind kind, bool compact = false)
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

        // Same frequency axis for every family of a record (0 .. highest swept
        // frequency, 420 MHz on the LinkIQ), so the plots line up for comparison
        // even where a family has no data at the upper end (e.g. insertion loss).
        double xMax = rec.Sweeps.Where(s => s.PointCount > 0).Select(s => s.FreqMhz[^1]).DefaultIfEmpty(420).Max();
        plt.Axes.AutoScale();
        plt.Axes.SetLimitsX(0, xMax);

        // Data-rate markers: dashed line with its label above the data area,
        // so it collides neither with the legend nor with the tick labels.
#pragma warning disable CS0618 // Label is marked obsolete in newer ScottPlot versions, but exists in all of them
        foreach (var (mhz, label) in RateMarkers)
        {
            if (mhz > xMax) continue;
            var vl = plt.Add.VerticalLine(mhz);
            vl.Color = ScottPlot.Color.FromHex("#7A7A7A");
            vl.LineWidth = 1;
            vl.LinePattern = ScottPlot.LinePattern.Dashed;
            vl.Text = label;
            vl.Label.FontSize = 10;
            vl.LabelOppositeAxis = true;
        }
#pragma warning restore CS0618
        plt.Axes.Top.MinimumSize = 18;   // room for the marker labels

        if (compact)
        {
            plt.YLabel($"{SweepMath.KindLabel(kind)} (dB)");
            plt.Axes.Left.Label.FontSize = 12;
            plt.ShowLegend(ScottPlot.Alignment.UpperLeft);
            plt.Legend.Orientation = ScottPlot.Orientation.Horizontal;
            plt.Legend.FontSize = 11;
        }
        else
        {
            plt.Title($"{SweepMath.KindLabel(kind)} — {rec.CableId}");
            plt.XLabel(LiqTool.Core.Loc.T("Frequenz (MHz)", "Frequency (MHz)"));
            plt.YLabel("Loss (dB)");
            plt.ShowLegend(ScottPlot.Alignment.UpperLeft);
            plt.Legend.Orientation = ScottPlot.Orientation.Horizontal;
        }
    }

    /// <summary>Render a single-family plot to a PNG file (used by the PDF report).</summary>
    public static void RenderPng(TestRecord rec, ParamKind kind, string pngPath, int width = 900, int height = 480)
    {
        var plt = new Plot();
        Configure(plt, rec, kind, compact: true);
        plt.SavePng(pngPath, width, height);
    }
}
