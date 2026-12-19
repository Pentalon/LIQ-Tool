namespace LiqTool.Core;

/// <summary>Overall record verdict as stored by the LinkIQ (Records.TestStatus).</summary>
public enum TestResult
{
    Unknown = 0,
    Pass = 1,     // ERFOLGREICH
    Fail = 6,     // FEHLGESCHLAGEN
    Info = 8      // Switch/PoE, informational
}

/// <summary>Per-data-rate state as shown in the "Datenraten" table.</summary>
public enum RateState
{
    NotEvaluated = 0,  // "-"   (speeds = InitialValue)
    Pass,              // ERFOLGREICH
    Fail               // FEHLGESCHLAGEN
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

/// <summary>State of one data rate in the "Datenraten" table.</summary>
public sealed class RateGrade
{
    public required string RawRate { get; init; }      // "std10GBaseT"
    public required string DisplayRate { get; init; }  // "10GBASE-T"
    public RateState State { get; init; }
    public bool Selected { get; init; }                // the configured limit
    public string? FailureDetail { get; init; }        // "Belegungsplan", "NEXT", ...

    public bool IsPass => State == RateState.Pass;

    public string StatusText => State switch
    {
        RateState.Pass => Loc.Pass,
        RateState.Fail => Loc.Fail,
        _ => "-"
    };
}

/// <summary>Per-pair length from the result summary (number already localized).</summary>
public sealed class LengthPair
{
    public required string PairLabel { get; init; }   // "1,2"
    public required string LengthText { get; init; }  // "38,0"
    public double LengthRawM { get; init; }
}

/// <summary>Per-pair propagation delay data (from measurementResult).</summary>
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

    // --- from /sysinfo ---
    public string? SerialNumber { get; init; }
    public string? SwVersion { get; init; }       // "2.2 Build 3"
    public string? DeviceModel { get; init; }
    public DateTime? CalibrationDate { get; init; }      // sysinfo "calDate"
    public string? TestLimitVersion { get; init; }       // sysinfo "testlimitVersion", e.g. "1.0"

    /// <summary>
    /// Name of the tester that serial number and software version belong to, e.g. "Fluke LinkIQ":
    /// the model as the tester reports it (sysinfo, else the Records table) with the manufacturer
    /// in front. The file itself does not name the manufacturer. Null if no model is known.
    /// </summary>
    public string? DeviceName
    {
        get
        {
            string? model = !string.IsNullOrWhiteSpace(DeviceModel) ? DeviceModel : TesterType;
            if (string.IsNullOrWhiteSpace(model)) return null;
            model = model.Trim();
            return model.StartsWith("Fluke", StringComparison.OrdinalIgnoreCase) ? model : "Fluke " + model;
        }
    }

    // --- from /result/_variantValue + /settings ---
    public string? WiremapSvg { get; init; }
    public string? RemoteIdText { get; init; }    // "1" / "Keine Remote-ID"
    public string? OverallStatusText { get; init; }
    public string? FailureReason { get; init; }
    public bool IsCableTest { get; init; }
    public string? ShieldTest { get; init; }      // "JA"/"NEIN"
    public string? CrossoversAllowed { get; init; }
    public string? Pinout { get; init; }          // "T568A"

    // --- project and location as stored in the .flw (Records table; null = not set) ---
    public string? FlwProject { get; init; }
    public string? FlwSite { get; init; }        // "Ort"
    public string? FlwBuilding { get; init; }    // "Gebäude"
    public string? FlwFloor { get; init; }       // "Stockwerk"
    public string? FlwRoom { get; init; }        // "Raum"
    public string? FlwRack { get; init; }
    public string? FlwPatch { get; init; }

    /// <summary>The user's own entries for this test from the companion file; null if there are none.</summary>
    public SidecarEntry? Edits { get; set; }

    // --- what program and report show: the user's entry if there is one, else the .flw value ---
    public string? Project => Value(EditField.Project);
    public string? Site => Value(EditField.Site);
    public string? Building => Value(EditField.Building);
    public string? Floor => Value(EditField.Floor);
    public string? Room => Value(EditField.Room);
    public string? Rack => Value(EditField.Rack);
    public string? Patch => Value(EditField.Patch);
    public string? Customer => Value(EditField.Customer);   // companion file only
    public string? Note => Value(EditField.Note);           // companion file only

    /// <summary>Value of a field in the .flw; null if not set or not a .flw field (customer, note).</summary>
    public string? FlwValue(EditField field) => field switch
    {
        EditField.Project => FlwProject,
        EditField.Site => FlwSite,
        EditField.Building => FlwBuilding,
        EditField.Floor => FlwFloor,
        EditField.Room => FlwRoom,
        EditField.Rack => FlwRack,
        EditField.Patch => FlwPatch,
        _ => null
    };

    /// <summary>Value to show for a field: the user's entry, else the .flw value, else null.</summary>
    public string? Value(EditField field)
    {
        string? own = Edits?.Get(field);
        return string.IsNullOrWhiteSpace(own) ? FlwValue(field) : own;
    }

    public List<LengthPair> LengthPairs { get; } = new();
    public List<PairDelay> PairDelays { get; } = new();
    public List<RateGrade> RateGrades { get; } = new();
    public List<SweepParameter> Sweeps { get; } = new();

    public bool HasSweeps => Sweeps.Count > 0;

    /// <summary>Wiremap verdict: failed only when the device names the wiremap as failure reason.</summary>
    public bool WiremapPassed => !string.Equals(FailureReason, "Wiremap", StringComparison.OrdinalIgnoreCase);

    public string ResultText => Result switch
    {
        TestResult.Pass => Loc.Pass,
        TestResult.Fail => Loc.Fail,
        TestResult.Info => "INFO",
        _ => "-"
    };

    /// <summary>Short result label for compact UI columns.</summary>
    public string ResultShort => Result switch
    {
        TestResult.Pass => "PASS",
        TestResult.Fail => "FAIL",
        TestResult.Info => "INFO",
        _ => "-"
    };
}
