using System.Text;

namespace LiqTool.Core;

/// <summary>
/// Helpers for turning the raw complex sweep samples stored by the LinkIQ into
/// dB curves, and for classifying/labelling parameter names.
/// </summary>
public static class SweepMath
{
    /// <summary>
    /// Convert a complex magnitude to loss in dB: loss = -20*log10(|S|).
    /// Returns NaN when the magnitude is zero or negative (parameter not measured).
    /// </summary>
    public static double LossDb(double re, double im)
    {
        double mag = Math.Sqrt(re * re + im * im);
        if (mag <= 0.0 || double.IsNaN(mag))
            return double.NaN;
        return -20.0 * Math.Log10(mag);
    }

    /// <summary>Build the frequency axis in MHz from start/step and a point count.</summary>
    public static double[] FreqAxisMhz(double startHz, double stepHz, int count)
    {
        var f = new double[count];
        for (int i = 0; i < count; i++)
            f[i] = (startHz + i * stepHz) / 1_000_000.0;
        return f;
    }

    /// <summary>Classify a raw parameter name (e.g. "NEXT1236") into its family.</summary>
    public static ParamKind ClassifyKind(string name)
    {
        string n = name.ToUpperInvariant();
        if (n.StartsWith("PSNEXT")) return ParamKind.PsNext;
        if (n.StartsWith("NEXT")) return ParamKind.Next;
        if (n.StartsWith("ACRN") || n.StartsWith("ACR-N")) return ParamKind.AcrN;
        if (n.StartsWith("ACRF") || n.StartsWith("ACR-F")) return ParamKind.AcrF;
        if (n.StartsWith("IL")) return ParamKind.InsertionLoss;
        if (n.StartsWith("RL")) return ParamKind.ReturnLoss;
        return ParamKind.Other;
    }

    /// <summary>Human label for a parameter family.</summary>
    public static string KindLabel(ParamKind kind) => kind switch
    {
        ParamKind.InsertionLoss => "Insertion Loss",
        ParamKind.ReturnLoss => "Return Loss",
        ParamKind.Next => "NEXT",
        ParamKind.PsNext => "PSNEXT",
        ParamKind.AcrN => "ACR-N",
        ParamKind.AcrF => "ACR-F",
        _ => "Other"
    };

    /// <summary>
    /// True if a higher dB value is the better one (RL, NEXT, ACR); false for
    /// insertion loss, where less attenuation is better.
    /// </summary>
    public static bool HigherIsBetter(ParamKind kind) => kind != ParamKind.InsertionLoss;

    /// <summary>
    /// One-line reading aid for a parameter family: what the dB value means
    /// and whether a high or a low value is the good one.
    /// </summary>
    public static string KindHint(ParamKind kind) => kind switch
    {
        ParamKind.InsertionLoss => Loc.T(
            "Insertion Loss (Einfügedämpfung): wie stark das Nutzsignal auf dem Weg gedämpft wird. " +
            "Gut ist ein niedriger Wert.",
            "Insertion Loss: how much the wanted signal is attenuated along the link. " +
            "A low value is good."),
        ParamKind.ReturnLoss => Loc.T(
            "Return Loss (Rückflussdämpfung): wie stark Reflexionen gedämpft sind. " +
            "Gut ist ein hoher Wert.",
            "Return Loss: how much reflections are attenuated. " +
            "A high value is good."),
        ParamKind.Next => Loc.T(
            "NEXT (Nahnebensprechen): wie stark das Übersprechen vom Nachbarpaar gedämpft ankommt. " +
            "Gut ist ein hoher Wert.",
            "NEXT (near-end crosstalk): how much the crosstalk from the neighbouring pair is attenuated " +
            "when it arrives. A high value is good."),
        _ => ""
    };

    /// <summary>
    /// Turn the digits of a parameter name into a readable pair label:
    /// "12" -> "1,2"; "1236" -> "1,2-3,6".
    /// </summary>
    public static string PairLabel(string name)
    {
        var digits = new string(name.Where(char.IsDigit).ToArray());
        if (digits.Length == 0) return string.Empty;

        var pairs = new List<string>();
        for (int i = 0; i + 1 < digits.Length; i += 2)
            pairs.Add($"{digits[i]},{digits[i + 1]}");
        // Odd trailing digit (shouldn't happen) is appended as-is.
        if (digits.Length % 2 == 1)
            pairs.Add(digits[^1].ToString());

        return string.Join("-", pairs);
    }

    /// <summary>Map a raw rate token ("Std10GBaseT") to a display name ("10GBASE-T").</summary>
    public static string DisplayRate(string rawRate) => rawRate switch
    {
        "Std10BaseT" => "10BASE-T",
        "Std100BaseTX" => "100BASE-TX",
        "Std1000BaseT" => "1000BASE-T",
        "Std2p5GBaseT" => "2.5GBASE-T",
        "Std5GBaseT" => "5GBASE-T",
        "Std10GBaseT" => "10GBASE-T",
        "WiremapOnly2Pair" => "Wiremap (2 pair)",
        "WiremapOnly4Pair" => "Wiremap (4 pair)",
        _ => rawRate
    };
}
