using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace LiqTool.Core;

/// <summary>
/// Reads a LinkWare .flw file (a SQLite database) and extracts LinkIQ test
/// records including the full frequency-domain sweep data stored in the
/// RecordData.BinRec JSON blob.
/// </summary>
public static class FlwReader
{
    /// <summary>Read all (non-deleted) records from a .flw file.</summary>
    public static List<TestRecord> Read(string flwPath)
    {
        if (!File.Exists(flwPath))
            throw new FileNotFoundException(Loc.T("Datei nicht gefunden.", "File not found."), flwPath);

        var records = new List<TestRecord>();

        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = flwPath,
            Mode = SqliteOpenMode.ReadOnly
        };

        using var con = new SqliteConnection(csb.ToString());
        con.Open();

        // Project and location columns: read them where the file has them, so a file
        // from a LinkWare version without one of these columns still loads.
        var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var info = con.CreateCommand())
        {
            info.CommandText = "PRAGMA table_info(Records)";
            using var ir = info.ExecuteReader();
            while (ir.Read()) have.Add(ir.GetString(1));
        }
        string Col(string name) => have.Contains(name) ? "r." + name : "NULL";

        using var cmd = con.CreateCommand();
        cmd.CommandText = $@"
            SELECT r.CableId, r.CableIdLong, r.TimeSpan, r.TestStatus, r.Standard,
                   r.Operator, r.TesterType, r.UUID, r.LengthM, r.LengthF, d.BinRec,
                   {Col("Project")}, {Col("Site")}, {Col("Building")}, {Col("Floor")},
                   {Col("Room")}, {Col("Rack")}, {Col("Patch")}
            FROM Records r
            LEFT JOIN RecordData d ON r.Hash = d.Hash
            WHERE r.Deleted IS NULL
                OR UPPER(TRIM(r.Deleted)) NOT IN ('YES','TRUE','1','Y','DELETED') "; 

        using var rd = cmd.ExecuteReader();
        while (rd.Read())
        {
            var rec = BuildRecord(rd);
            records.Add(rec);
        }

        return records;
    }

    private static TestRecord BuildRecord(SqliteDataReader rd)
    {
        string cableId = rd.IsDBNull(0) ? "(ohne Namen)" : rd.GetString(0);
        string? cableIdLong = rd.IsDBNull(1) ? null : rd.GetString(1);
        double timeSpan = rd.IsDBNull(2) ? 0 : rd.GetDouble(2);
        int status = rd.IsDBNull(3) ? 0 : rd.GetInt32(3);
        string? standard = rd.IsDBNull(4) ? null : rd.GetString(4);
        string? op = rd.IsDBNull(5) ? null : rd.GetString(5);
        string? testerType = rd.IsDBNull(6) ? null : rd.GetString(6);
        string? uuid = rd.IsDBNull(7) ? null : rd.GetString(7);
        double lengthM = rd.IsDBNull(8) ? 0 : rd.GetDouble(8);
        double lengthF = rd.IsDBNull(9) ? 0 : rd.GetDouble(9);
        byte[]? blob = rd.IsDBNull(10) ? null : (byte[])rd["BinRec"];

        DateTime ts = DateTime.MinValue;
        if (timeSpan > 0)
        {
            // No time-zone conversion: the tester stores its clock time as it is, and LinkWare
            // prints it the same way (checked against the Fluke report, 13 of 13 records).
            try { ts = DateTimeOffset.FromUnixTimeSeconds((long)timeSpan).DateTime; }
            catch { /* leave MinValue */ }
        }

        var rec = new TestRecordBuilder
        {
            CableId = cableId,
            CableIdLong = cableIdLong,
            Standard = standard,
            Result = Enum.IsDefined(typeof(TestResult), status) ? (TestResult)status : TestResult.Unknown,
            RawStatus = status,
            TimestampLocal = ts,
            LengthM = lengthM,
            LengthF = lengthF,
            Operator = op,
            TesterType = testerType,
            Uuid = uuid,
            Project = LocationText(rd, 11),
            Site = LocationText(rd, 12),
            Building = LocationText(rd, 13),
            Floor = LocationText(rd, 14),
            Room = LocationText(rd, 15),
            Rack = LocationText(rd, 16),
            Patch = LocationText(rd, 17)
        };

        if (blob is { Length: > 0 })
        {
            try { ParseBlob(blob, rec); }
            catch { /* keep metadata even if the sweep blob can't be parsed */ }
        }

        return rec.ToRecord();
    }

    /// <summary>Text of a project/location column; LinkWare stores "NOT-SET" for an empty field.</summary>
    private static string? LocationText(SqliteDataReader rd, int index)
    {
        if (rd.IsDBNull(index)) return null;
        string s = rd.GetString(index).Trim();
        return s.Length == 0 || s.Equals("NOT-SET", StringComparison.OrdinalIgnoreCase) ? null : s;
    }

    // ------- JSON blob parsing -------

    private static void ParseBlob(byte[] blob, TestRecordBuilder rec)
    {
        string text = Encoding.UTF8.GetString(blob).TrimEnd('\0').Trim();
        int lastBrace = text.LastIndexOf('}');
        if (lastBrace >= 0 && lastBrace < text.Length - 1)
            text = text[..(lastBrace + 1)];

        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;

        // High-level, display-ready blocks (what linkiq-result-get.exe emits).
        ReadSysInfo(root, rec);
        ReadSettings(root, rec);
        ReadResultSummary(root, rec);

        // measurementResult: delays / nvp / selectedRate / temperature + sweep curves.
        if (TryPath(root, out var mr, "measurementResult", "value", "data"))
        {
            if (TryPath(mr, out var length, "deviceCheck", "data", "length", "data"))
            {
                if (rec.Nvp == 0) rec.Nvp = GetDouble(length, "nvp");
                rec.OverallDelayNs = GetDouble(length, "overallDelay");
                if (TryProp(length, "measTemperature", out var temp) && temp.ValueKind == JsonValueKind.Number)
                    rec.TemperatureC = temp.GetDouble();
                if (string.IsNullOrEmpty(rec.SelectedRate))
                    rec.SelectedRate = GetDataString(length, "selectedRate");
                ReadPairDelays(length, rec);
            }

            if (TryPath(mr, out var dr, "deviceClass", "value", "data", "dataRates", "data"))
                ReadSweeps(dr, rec);
        }

        // Fallback: if the speeds block gave no rate rows, derive them from
        // the measurementResult grades (older firmware/exports).
        if (rec.RateGrades.Count == 0 &&
            TryPath(root, out var dr2, "measurementResult", "value", "data",
                    "deviceClass", "value", "data", "dataRates", "data"))
            ReadGradesFallback(dr2, rec);
    }

    private static void ReadSysInfo(JsonElement root, TestRecordBuilder rec)
    {
        if (!TryProp(root, "sysinfo", out var si)) return;
        rec.SerialNumber = GetString(si, "serialNumber");
        rec.DeviceModel = GetString(si, "model");

        // "calDate": "2023-12-12T07:58:19"
        string? cal = GetString(si, "calDate");
        if (!string.IsNullOrWhiteSpace(cal) &&
            DateTime.TryParse(cal, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var calDate))
            rec.CalibrationDate = calDate;

        // "testlimitVersion": "1.0" (accept a number as well)
        if (TryProp(si, "testlimitVersion", out var tl))
            rec.TestLimitVersion = tl.ValueKind switch
            {
                JsonValueKind.String => tl.GetString(),
                JsonValueKind.Number => tl.GetRawText(),
                _ => null
            };

        string? sw = GetString(si, "swVersion");
        if (!string.IsNullOrEmpty(sw))
        {
            // swBuild is stored as a string ("3"); accept a number as well.
            string? build = null;
            if (TryProp(si, "swBuild", out var b))
                build = b.ValueKind switch
                {
                    JsonValueKind.String => b.GetString(),
                    JsonValueKind.Number => b.GetRawText(),
                    _ => null
                };
            rec.SwVersion = string.IsNullOrWhiteSpace(build) ? sw : $"{sw} Build {build}";
        }
    }

    private static void ReadSettings(JsonElement root, TestRecordBuilder rec)
    {
        if (!TryProp(root, "settings", out var s)) return;
        rec.ShieldTest = GetBoolText(s, "shieldRequired");
        rec.CrossoversAllowed = GetBoolText(s, "allowCrossover");
        double nvp = GetDouble(s, "nvp");
        if (nvp > 0) rec.Nvp = nvp;
        string? wc = GetString(s, "wireColor");
        if (!string.IsNullOrEmpty(wc))
            rec.Pinout = wc.Contains("568B", StringComparison.OrdinalIgnoreCase) ? "T568B" : "T568A";
        if (TryProp(s, "saveAsDefaults", out var sd))
        {
            string? pn = GetString(sd, "projectName");
            if (string.IsNullOrWhiteSpace(rec.Project) && !string.IsNullOrWhiteSpace(pn)) rec.Project = pn;
        }
    }

    private static void ReadResultSummary(JsonElement root, TestRecordBuilder rec)
    {
        if (!TryPath(root, out var rv, "result", "_variantValue")) return;

        if (TryProp(rv, "overallStatus", out var os))
            rec.OverallStatusText = GetString(os, "status");

        if (TryProp(rv, "remote", out var rem))
        {
            string? rtype = GetString(rem, "type");
            int rid = TryProp(rem, "id", out var idv) && idv.ValueKind == JsonValueKind.Number ? idv.GetInt32() : -1;
            rec.RemoteIdText = (rtype == "RemoteIdValid" && rid >= 0) ? rid.ToString() : Loc.NoRemoteId;
        }

        if (TryProp(rv, "lengths", out var lengths) &&
            TryProp(lengths, "lengthPairs", out var lp) && lp.ValueKind == JsonValueKind.Array)
        {
            foreach (var e in lp.EnumerateArray())
            {
                string a = TryProp(e, "wireA", out var wa) ? GetIntText(wa, "mappedNumber") : "";
                string b = TryProp(e, "wireB", out var wb) ? GetIntText(wb, "mappedNumber") : "";
                string num = "";
                double raw = 0;
                if (TryProp(e, "length", out var len))
                {
                    num = GetString(len, "number") ?? "";
                    raw = GetDouble(len, "rawData");
                }
                rec.LengthPairs.Add(new LengthPair
                {
                    PairLabel = string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) ? $"{a}{b}" : $"{a},{b}",
                    LengthText = num,
                    LengthRawM = raw
                });
                rec.IsCableTest = true;
            }
        }

        if (TryProp(rv, "wiremap", out var wm) && TryProp(wm, "svg", out var svg) &&
            svg.ValueKind == JsonValueKind.String)
        {
            rec.WiremapSvg = svg.GetString();
            rec.IsCableTest = true;
        }

        if (TryProp(rv, "speeds", out var speeds) && speeds.ValueKind == JsonValueKind.Object)
            ReadSpeeds(speeds, rec);
    }

    private static readonly (string Key, string Disp)[] RateOrder =
    {
        ("std10BaseT", "10BASE-T"), ("std100BaseTx", "100BASE-TX"), ("std1000BaseT", "1000BASE-T"),
        ("std2p5GBaseT", "2.5GBASE-T"), ("std5GBaseT", "5GBASE-T"), ("std10GBaseT", "10GBASE-T")
    };

    private static void ReadSpeeds(JsonElement speeds, TestRecordBuilder rec)
    {
        rec.FailureReason = GetString(speeds, "failureReason");
        string reason = MapFailure(rec.FailureReason);
        string? sel = rec.Standard;

        // Read raw states first. A rate is "Pass"/"PassOther" (qualified),
        // "Fail" (tested and failed), or "InitialValue" (not individually run).
        var raw = new List<(string Key, string Disp, string Val)>();
        foreach (var (key, disp) in RateOrder)
            if (TryProp(speeds, key, out var v) && v.ValueKind == JsonValueKind.String)
                raw.Add((key, disp, v.GetString() ?? ""));

        // Fluke's rendering rule, derived from the LinkWare reports:
        //  - if at least one rate qualified, the un-run rates count as FAIL
        //    (the cable works for some rates but not these);
        //  - if nothing qualified (e.g. a hard wiremap short), they stay "-".
        bool anyPass = raw.Any(x => x.Val is "Pass" or "PassOther");

        foreach (var (key, disp, val) in raw)
        {
            RateState st = val switch
            {
                "Pass" or "PassOther" => RateState.Pass,
                "Fail" => RateState.Fail,
                _ => anyPass ? RateState.Fail : RateState.NotEvaluated
            };
            bool selected = sel != null && string.Equals(sel, disp, StringComparison.OrdinalIgnoreCase);

            rec.RateGrades.Add(new RateGrade
            {
                RawRate = key,
                DisplayRate = disp,
                State = st,
                Selected = selected,
                // The failure reason is printed once, on the configured-limit row.
                FailureDetail = (selected && reason.Length > 0) ? reason : null
            });
        }
    }

    private static string MapFailure(string? r) => r switch
    {
        "Wiremap" => Loc.Field("Belegungsplan"),
        "Next" => "NEXT",
        "InsertionLoss" => Loc.T("Einfügedämpfung", "Insertion loss"),
        "ReturnLoss" => Loc.T("Rückflussdämpfung", "Return loss"),
        null or "" or "None" => "",
        _ => r
    };

    private static void ReadPairDelays(JsonElement length, TestRecordBuilder rec)
    {
        TryProp(length, "delays", out var delays);
        TryProp(length, "delayDiffs", out var diffs);

        var diffByPair = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (diffs.ValueKind == JsonValueKind.Array)
        {
            foreach (var e in diffs.EnumerateArray())
            {
                if (e.GetArrayLength() < 2) continue;
                string pair = DataString(e[0]);
                diffByPair[pair] = e[1].GetDouble();
            }
        }

        if (delays.ValueKind == JsonValueKind.Array)
        {
            foreach (var e in delays.EnumerateArray())
            {
                if (e.GetArrayLength() < 2) continue;
                string pair = DataString(e[0]);
                double d = e[1].GetDouble();
                diffByPair.TryGetValue(pair, out double diff);
                rec.PairDelays.Add(new PairDelay { Pair = pair, DelayNs = d, DelayDiffNs = diff });
            }
        }
    }

    private static void ReadGradesFallback(JsonElement dr, TestRecordBuilder rec)
    {
        if (!TryProp(dr, "grades", out var grades) || grades.ValueKind != JsonValueKind.Array)
            return;

        foreach (var entry in grades.EnumerateArray())
        {
            if (entry.GetArrayLength() < 2) continue;
            string rawRate = DataString(entry[0]);
            if (!TryProp(entry[1], "data", out var gd)) continue;

            string overall = GetDataString(gd, "grade") ?? "Unknown";
            RateState st = overall.Equals("Pass", StringComparison.OrdinalIgnoreCase)
                ? RateState.Pass
                : overall.StartsWith("Failed", StringComparison.OrdinalIgnoreCase)
                    ? RateState.Fail
                    : RateState.NotEvaluated;
            string disp = SweepMath.DisplayRate(rawRate);

            rec.RateGrades.Add(new RateGrade
            {
                RawRate = rawRate,
                DisplayRate = disp,
                State = st,
                Selected = rec.Standard != null && string.Equals(rec.Standard, disp, StringComparison.OrdinalIgnoreCase),
                FailureDetail = st == RateState.Fail && overall.StartsWith("Failed") ? overall[6..] : null
            });
        }
    }

    private static void ReadSweeps(JsonElement dr, TestRecordBuilder rec)
    {
        if (!TryProp(dr, "measSweepResult", out var sweeps) || sweeps.ValueKind != JsonValueKind.Array)
            return;

        foreach (var entry in sweeps.EnumerateArray())
        {
            if (entry.GetArrayLength() < 2) continue;
            string name = DataString(entry[0]);
            var payload = entry[1];

            if (!TryProp(payload, "freqs", out var freqs) || freqs.ValueKind != JsonValueKind.Array || freqs.GetArrayLength() == 0)
                continue;
            if (!TryProp(payload, "meas", out var meas) || meas.ValueKind != JsonValueKind.Array)
                continue;

            var f0 = freqs[0];
            double startHz = GetHz(f0, "start");
            double endHz = GetHz(f0, "end");
            double stepHz = GetHz(f0, "step");

            int n = meas.GetArrayLength();
            var loss = new double[n];
            bool any = false;
            int i = 0;
            foreach (var m in meas.EnumerateArray())
            {
                double re = m.TryGetProperty("r", out var rr) ? rr.GetDouble() : 0.0;
                double im = m.TryGetProperty("i", out var ii) ? ii.GetDouble() : 0.0;
                double db = SweepMath.LossDb(re, im);
                loss[i++] = db;
                if (!double.IsNaN(db)) any = true;
            }

            var freqAxis = (stepHz > 0)
                ? SweepMath.FreqAxisMhz(startHz, stepHz, n)
                : LinSpaceMhz(startHz, endHz, n);

            rec.Sweeps.Add(new SweepParameter
            {
                Name = name,
                Kind = SweepMath.ClassifyKind(name),
                PairLabel = SweepMath.PairLabel(name),
                StartHz = startHz,
                EndHz = endHz,
                StepHz = stepHz,
                FreqMhz = freqAxis,
                LossDb = loss,
                HasData = any
            });
        }
    }

    private static double[] LinSpaceMhz(double startHz, double endHz, int n)
    {
        var f = new double[n];
        if (n == 1) { f[0] = startHz / 1e6; return f; }
        double step = (endHz - startHz) / (n - 1);
        for (int i = 0; i < n; i++) f[i] = (startHz + i * step) / 1e6;
        return f;
    }

    // ------- small JSON helpers -------

    private static bool TryProp(JsonElement e, string name, out JsonElement value)
    {
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out value))
            return true;
        value = default;
        return false;
    }

    private static bool TryPath(JsonElement e, out JsonElement result, params string[] path)
    {
        result = e;
        foreach (var p in path)
        {
            if (!TryProp(result, p, out result))
                return false;
        }
        return true;
    }

    /// <summary>Value of a {data, version} wrapper's "data" as string.</summary>
    private static string DataString(JsonElement wrapper)
    {
        if (wrapper.ValueKind == JsonValueKind.Object && wrapper.TryGetProperty("data", out var d))
            return d.ValueKind == JsonValueKind.String ? d.GetString() ?? "" : d.ToString();
        return wrapper.ValueKind == JsonValueKind.String ? wrapper.GetString() ?? "" : wrapper.ToString();
    }

    private static string? GetDataString(JsonElement parent, string name)
        => TryProp(parent, name, out var e) ? DataString(e) : null;

    private static double GetDouble(JsonElement parent, string name)
        => TryProp(parent, name, out var e) && e.ValueKind == JsonValueKind.Number ? e.GetDouble() : 0.0;

    private static double GetHz(JsonElement parent, string name)
        => TryProp(parent, name, out var e) && TryProp(e, "hz", out var hz) && hz.ValueKind == JsonValueKind.Number
            ? hz.GetDouble() : 0.0;

    private static string? GetString(JsonElement parent, string name)
        => TryProp(parent, name, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static string GetIntText(JsonElement parent, string name)
        => TryProp(parent, name, out var e) && e.ValueKind == JsonValueKind.Number
            ? e.GetInt32().ToString() : "";

    private static string? GetBoolText(JsonElement parent, string name)
    {
        if (!TryProp(parent, name, out var e)) return null;
        return e.ValueKind switch
        {
            JsonValueKind.True => Loc.Yes,
            JsonValueKind.False => Loc.No,
            _ => null
        };
    }

    /// <summary>Mutable builder so Models can expose init-only lists cleanly.</summary>
    private sealed class TestRecordBuilder
    {
        public string CableId = "";
        public string? CableIdLong;
        public string? Standard;
        public TestResult Result;
        public int RawStatus;
        public DateTime TimestampLocal;
        public double LengthM;
        public double LengthF;
        public double Nvp;
        public double OverallDelayNs;
        public double? TemperatureC;
        public string? SelectedRate;
        public string? Operator;
        public string? TesterType;
        public string? Uuid;
        public string? SerialNumber;
        public string? SwVersion;
        public string? DeviceModel;
        public DateTime? CalibrationDate;
        public string? TestLimitVersion;
        public string? WiremapSvg;
        public string? RemoteIdText;
        public string? OverallStatusText;
        public string? FailureReason;
        public bool IsCableTest;
        public string? ShieldTest;
        public string? CrossoversAllowed;
        public string? Pinout;
        public string? Project;
        public string? Site;
        public string? Building;
        public string? Floor;
        public string? Room;
        public string? Rack;
        public string? Patch;
        public List<LengthPair> LengthPairs { get; } = new();
        public List<PairDelay> PairDelays { get; } = new();
        public List<RateGrade> RateGrades { get; } = new();
        public List<SweepParameter> Sweeps { get; } = new();

        public TestRecord ToRecord()
        {
            var r = new TestRecord
            {
                CableId = CableId,
                CableIdLong = CableIdLong,
                Standard = Standard,
                Result = Result,
                RawStatus = RawStatus,
                TimestampLocal = TimestampLocal,
                LengthM = LengthM,
                LengthF = LengthF,
                Nvp = Nvp,
                OverallDelayNs = OverallDelayNs,
                TemperatureC = TemperatureC,
                SelectedRate = SelectedRate,
                Operator = Operator,
                TesterType = TesterType,
                Uuid = Uuid,
                SerialNumber = SerialNumber,
                SwVersion = SwVersion,
                DeviceModel = DeviceModel,
                CalibrationDate = CalibrationDate,
                TestLimitVersion = TestLimitVersion,
                WiremapSvg = WiremapSvg,
                RemoteIdText = RemoteIdText,
                OverallStatusText = OverallStatusText,
                FailureReason = FailureReason,
                IsCableTest = IsCableTest,
                ShieldTest = ShieldTest,
                CrossoversAllowed = CrossoversAllowed,
                Pinout = Pinout,
                FlwProject = Project,
                FlwSite = Site,
                FlwBuilding = Building,
                FlwFloor = Floor,
                FlwRoom = Room,
                FlwRack = Rack,
                FlwPatch = Patch
            };
            r.LengthPairs.AddRange(LengthPairs);
            r.PairDelays.AddRange(PairDelays);
            r.RateGrades.AddRange(RateGrades);
            r.Sweeps.AddRange(Sweeps);
            return r;
        }
    }
}
