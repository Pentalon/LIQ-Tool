namespace LiqTool.Core;

/// <summary>Overall record verdict as stored by the LinkIQ (Records.TestStatus).</summary>
public enum TestResult
{
    Unknown = 0,
    Pass = 1,     // ERFOLGREICH
    Fail = 6,     // FEHLGESCHLAGEN
    Info = 8      // Switch/PoE, informational
}

/// <summary>Measurement family a swept parameter belongs to.</summary>
public enum ParamKind
{
    Other = 0,
    InsertionLoss,   // IL
    ReturnLoss,      // RL
    Next,            // NEXT (near-end crosstalk)
    PsNext,          // PSNEXT
    AcrN,            // ACR-N
    AcrF             // ACR-F
}

/// <summary>
/// One swept parameter (e.g. IL on pair 1,2 or NEXT between 1,2 and 3,6),
/// as a frequency axis in MHz plus the loss in dB per point.
/// Loss dB uses the convention loss = -20*log10(|S|); higher is better for
/// RL/NEXT, lower is better for IL. Points where the stored magnitude is zero
/// (parameter not measured for this link) are set to double.NaN.
/// </summary>
public sealed class SweepParameter
{
    public required string Name { get; init; }        // raw name, e.g. "NEXT1236"
    public ParamKind Kind { get; init; }
    public required string PairLabel { get; init; }   // "1,2" or "1,2-3,6"
    public double StartHz { get; init; }
    public double EndHz { get; init; }
    public double StepHz { get; init; }
    public required double[] FreqMhz { get; init; }
    public required double[] LossDb { get; init; }

    /// <summary>True if at least one point carries real (non-NaN) data.</summary>
    public bool HasData { get; init; }

    public int PointCount => FreqMhz.Length;
}

/// <summary>Pass/Fail of one data rate and of each of its contributing parameters.</summary>
public sealed class RateGrade
{
    public required string RawRate { get; init; }      // "Std10GBaseT"
    public required string DisplayRate { get; init; }  // "10GBASE-T"
    public required string Overall { get; init; }      // "Pass", "FailedNEXT", ...
    public List<(string Param, string Grade)> ParamGrades { get; } = new();

    public bool IsPass => string.Equals(Overall, "Pass", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Per-pair length / delay data.</summary>
public sealed class PairDelay
{
    public required string Pair { get; init; }   // "One".."Four"
    public double DelayNs { get; init; }
    public double DelayDiffNs { get; init; }
}

/// <summary>A single cable test record from the .flw database.</summary>
public sealed class TestRecord
{
    public required string CableId { get; init; }
    public string? CableIdLong { get; init; }
    public string? Standard { get; init; }        // configured limit, e.g. "10GBASE-T"
    public TestResult Result { get; init; }
    public int RawStatus { get; init; }
    public DateTime TimestampLocal { get; init; } // from Records.TimeSpan (Unix seconds)
    public double LengthM { get; init; }
    public double LengthF { get; init; }
    public double Nvp { get; init; }
    public double OverallDelayNs { get; init; }
    public double? TemperatureC { get; init; }
    public string? SelectedRate { get; init; }
    public string? Operator { get; init; }
    public string? TesterType { get; init; }
    public string? Uuid { get; init; }
    public string? MainSerial { get; init; }
    public string? SoftwareVersion { get; init; }

    public List<PairDelay> PairDelays { get; } = new();
    public List<RateGrade> RateGrades { get; } = new();
    public List<SweepParameter> Sweeps { get; } = new();

    public bool HasSweeps => Sweeps.Count > 0;

    public string ResultText => Result switch
    {
        TestResult.Pass => "PASS",
        TestResult.Fail => "FAIL",
        TestResult.Info => "INFO",
        _ => "-"
    };
}
