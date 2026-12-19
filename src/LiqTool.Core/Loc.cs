using System.Globalization;

namespace LiqTool.Core;

/// <summary>Language of program and report.</summary>
public enum UiLanguage
{
    English = 0,
    German = 1
}

/// <summary>
/// The texts of program and report in the selected language.
/// The language is set once at program start (from the settings) and does not change while
/// the program runs: a new choice takes effect with the restart the program offers.
/// Short labels are looked up by their German wording with <see cref="Field"/>; whole
/// sentences give both wordings at the place of use with <see cref="T"/>.
/// </summary>
public static class Loc
{
    public static UiLanguage Language { get; set; } = UiLanguage.English;

    public static bool IsGerman => Language == UiLanguage.German;

    /// <summary>The text for the current language.</summary>
    public static string T(string german, string english) => IsGerman ? german : english;

    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    /// <summary>Number format of the language: decimal comma for German, decimal point for English.</summary>
    public static CultureInfo Numbers => IsGerman ? De : En;

    // ---- words used in several places ----
    public static string Pass => T("ERFOLGREICH", "PASS");
    public static string Fail => T("FEHLGESCHLAGEN", "FAIL");
    public static string Yes => T("JA", "YES");
    public static string No => T("NEIN", "NO");
    public static string NotSet => T("Nicht gesetzt", "Not set");
    public static string NoRemoteId => T("Keine Remote-ID", "No remote ID");
    public static string Better => T("besser", "better");

    /// <summary>English wording of every label, keyed by the German one.</summary>
    private static readonly Dictionary<string, string> FieldEnglish = new(StringComparer.Ordinal)
    {
        // header band of the report / details block of the program
        ["Kabelkennung"] = "Cable ID",
        ["Testzusammenfassung"] = "Test summary",
        ["Datum/Uhrzeit"] = "Date/Time",
        ["Grenze"] = "Limit",
        ["Länge"] = "Length",
        ["NVP"] = "NVP",
        ["Laufzeit"] = "Delay",
        ["Temperatur"] = "Temperature",
        ["Schirmungstest"] = "Shield test",
        ["Crossovers erlaubt"] = "Crossovers allowed",
        ["Pinbelegung"] = "Pinout",
        ["Gerät"] = "Device",
        ["Seriennummer"] = "Serial number",
        ["Software-Version"] = "Software version",
        ["Kalibrierdatum"] = "Calibration date",
        ["Grenzwert-Version"] = "Limit version",
        // project and location (footer of the report); customer and note come from the companion file
        ["Kunde"] = "Customer",
        ["Notiz"] = "Note",
        ["Projekt"] = "Project",
        ["Ort"] = "Site",
        ["Gebäude"] = "Building",
        ["Stockwerk"] = "Floor",
        ["Raum"] = "Room",
        ["Rack"] = "Rack",
        ["Patch"] = "Patch",
        ["Datei"] = "File",
        ["Seite"] = "Page",
        // boxes and tables
        ["Belegungsplan"] = "Wire map",
        ["Remote-ID"] = "Remote ID",
        ["Paar"] = "Pair",
        ["Länge (m)"] = "Length (m)",
        ["Rate"] = "Rate",
        ["Status"] = "Status",
        ["Grund für Fehler"] = "Failure reason",
        ["Übersicht"] = "Summary",
        ["Grenzwert"] = "Limit",
        ["Reserve"] = "Margin",
        // lists in the program
        ["Kabel"] = "Cable",
        ["Ergebnis"] = "Result",
        ["Länge m"] = "Length m",
        ["Datum"] = "Date",
        ["Datenrate"] = "Data rate",
        ["Details"] = "Details"
    };

    /// <summary>
    /// A label in the current language, given by its German wording, e.g. Field("Seriennummer").
    /// A wording missing from the table is returned unchanged.
    /// </summary>
    public static string Field(string german) =>
        IsGerman ? german : (FieldEnglish.TryGetValue(german, out var english) ? english : german);
}
