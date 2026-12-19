using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LiqTool.Core;

/// <summary>The fields a user can add or override per test in the companion file.</summary>
public enum EditField
{
    Customer,
    Project,
    Site,
    Building,
    Floor,
    Room,
    Rack,
    Patch,
    Note
}

/// <summary>
/// The user's own entries for one test. A field that is null is "not overridden":
/// the program then shows the value of the .flw file (project, location) or nothing (customer, note).
/// </summary>
public sealed class SidecarEntry
{
    /// <summary>Cable ID of the test; only there to make the file readable, the key is the UUID.</summary>
    public string? CableId { get; set; }

    public string? Customer { get; set; }
    public string? Project { get; set; }
    public string? Site { get; set; }
    public string? Building { get; set; }
    public string? Floor { get; set; }
    public string? Room { get; set; }
    public string? Rack { get; set; }
    public string? Patch { get; set; }
    public string? Note { get; set; }

    public string? Get(EditField field) => field switch
    {
        EditField.Customer => Customer,
        EditField.Project => Project,
        EditField.Site => Site,
        EditField.Building => Building,
        EditField.Floor => Floor,
        EditField.Room => Room,
        EditField.Rack => Rack,
        EditField.Patch => Patch,
        EditField.Note => Note,
        _ => null
    };

    /// <summary>Sets a field; an empty or blank text clears it (null).</summary>
    public void Set(EditField field, string? value)
    {
        value = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        switch (field)
        {
            case EditField.Customer: Customer = value; break;
            case EditField.Project: Project = value; break;
            case EditField.Site: Site = value; break;
            case EditField.Building: Building = value; break;
            case EditField.Floor: Floor = value; break;
            case EditField.Room: Room = value; break;
            case EditField.Rack: Rack = value; break;
            case EditField.Patch: Patch = value; break;
            case EditField.Note: Note = value; break;
        }
    }

    /// <summary>True if no field carries a value.</summary>
    [JsonIgnore]
    public bool IsEmpty => Enum.GetValues<EditField>().All(f => string.IsNullOrWhiteSpace(Get(f)));
}

/// <summary>
/// Companion file of a .flw file: "&lt;name&gt;.flw.liq", JSON, next to the .flw.
/// It holds what the user adds in LIQ-Tool; the .flw itself is never written to.
/// Tests are matched by their UUID from the .flw.
/// </summary>
public sealed class SidecarFile
{
    public const string Extension = ".liq";

    public int FormatVersion { get; set; } = 1;

    /// <summary>Name of the .flw file these entries belong to (information only).</summary>
    public string? Source { get; set; }

    /// <summary>Entries by test key (UUID).</summary>
    public Dictionary<string, SidecarEntry> Tests { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // keep umlauts and "&" readable in the file instead of \uXXXX
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string PathFor(string flwPath) => flwPath + Extension;

    /// <summary>Key of a test: its UUID, or cable ID plus time if the file has no UUID.</summary>
    public static string KeyFor(TestRecord record) =>
        !string.IsNullOrWhiteSpace(record.Uuid)
            ? record.Uuid!
            : $"{record.CableId}|{record.TimestampLocal:yyyyMMddHHmmss}";

    /// <summary>
    /// Reads the companion file of a .flw. Returns an empty object if there is none;
    /// throws if the file exists but cannot be read.
    /// </summary>
    public static SidecarFile Load(string flwPath)
    {
        string path = PathFor(flwPath);
        if (!File.Exists(path)) return new SidecarFile();

        var file = JsonSerializer.Deserialize<SidecarFile>(File.ReadAllText(path, Encoding.UTF8), Options)
                   ?? throw new InvalidDataException(Loc.T("Die Datei ist leer.", "The file is empty."));
        file.Tests ??= new Dictionary<string, SidecarEntry>();
        return file;
    }

    /// <summary>Hands every record its entry (or none).</summary>
    public void ApplyTo(IEnumerable<TestRecord> records)
    {
        foreach (var record in records)
            record.Edits = Tests.TryGetValue(KeyFor(record), out var entry) ? entry : null;
    }

    /// <summary>
    /// Takes over the entries of the records and writes the file. Entries of tests that are
    /// not among the records (e.g. removed from the .flw later) stay in the file.
    /// </summary>
    public void Save(string flwPath, IEnumerable<TestRecord> records)
    {
        foreach (var record in records)
        {
            string key = KeyFor(record);
            if (record.Edits is null || record.Edits.IsEmpty)
            {
                Tests.Remove(key);
            }
            else
            {
                record.Edits.CableId = record.CableId;
                Tests[key] = record.Edits;
            }
        }
        Source = Path.GetFileName(flwPath);
        File.WriteAllText(PathFor(flwPath), JsonSerializer.Serialize(this, Options), new UTF8Encoding(false));
    }
}
