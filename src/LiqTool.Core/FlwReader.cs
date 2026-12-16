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
            throw new FileNotFoundException("Datei nicht gefunden.", flwPath);

        var records = new List<TestRecord>();

        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = flwPath,
            Mode = SqliteOpenMode.ReadOnly
        };

        using var con = new SqliteConnection(csb.ToString());
        con.Open();

        using var cmd = con.CreateCommand();
        cmd.CommandText = @"
            SELECT r.CableId, r.CableIdLong, r.TimeSpan, r.TestStatus, r.Standard,
                   r.Operator, r.TesterType, r.UUID, r.LengthM, r.LengthF, d.BinRec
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
            try { ts = DateTimeOffset.FromUnixTimeSeconds((long)timeSpan).ToLocalTime().DateTime; }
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
            Uuid = uuid
        };

        if (blob is { Length: > 0 })
        {
            try { ParseBlob(blob, rec); }
            catch { /* keep metadata even if the sweep blob can't be parsed */ }
        }

        return rec.ToRecord();
    }

    // ------- JSON blob parsing -------

    private static void ParseBlob(byte[] blob, TestRecordBuilder rec)
    {
        string text = Encoding.UTF8.GetString(blob).TrimEnd('\0').Trim();
        int lastBrace = text.LastIndexOf('}');
        if (lastBrace >= 0 && lastBrace < text.Length - 1)
            text = text[..(lastBrace + 1)];

        using var doc = JsonDocument.Parse(text);
        if (!TryPath(doc.RootElement, out var mr, "measurementResult", "value", "data"))
            return;

        // --- length / device check block ---
        if (TryPath(mr, out var length, "deviceCheck", "data", "length", "data"))
        {
            rec.Nvp = GetDouble(length, "nvp");
            rec.OverallDelayNs = GetDouble(length, "overallDelay");
            if (TryProp(length, "measTemperature", out var temp) && temp.ValueKind == JsonValueKind.Number)
                rec.TemperatureC = temp.GetDouble();
            rec.SelectedRate = GetDataString(length, "selectedRate");

            ReadPairDelays(length, rec);
        }

        // --- device class / data rates ---
        if (TryPath(mr, out var dr, "deviceClass", "value", "data", "dataRates", "data"))
        {
            ReadGrades(dr, rec);
            ReadSweeps(dr, rec);
        }
    }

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

    private static void ReadGrades(JsonElement dr, TestRecordBuilder rec)
    {
        if (!TryProp(dr, "grades", out var grades) || grades.ValueKind != JsonValueKind.Array)
            return;

        foreach (var entry in grades.EnumerateArray())
        {
            if (entry.GetArrayLength() < 2) continue;
            string rawRate = DataString(entry[0]);

            // entry[1] = { data: { grade: {data}, grades: [[{data:param},{data:gradeStr}]] } }
            if (!TryProp(entry[1], "data", out var gd)) continue;

            string overall = GetDataString(gd, "grade") ?? "Unknown";
            var rg = new RateGrade
            {
                RawRate = rawRate,
                DisplayRate = SweepMath.DisplayRate(rawRate),
                Overall = overall
            };

            if (TryProp(gd, "grades", out var plist) && plist.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in plist.EnumerateArray())
                {
                    if (p.GetArrayLength() < 2) continue;
                    rg.ParamGrades.Add((DataString(p[0]), DataString(p[1])));
                }
            }

            rec.RateGrades.Add(rg);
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
                Uuid = Uuid
            };
            r.PairDelays.AddRange(PairDelays);
            r.RateGrades.AddRange(RateGrades);
            r.Sweeps.AddRange(Sweeps);
            return r;
        }
    }
}
