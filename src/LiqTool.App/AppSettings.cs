using System.Text.Json;
using System.Text.Json.Serialization;
using LiqTool.Core;

namespace LiqTool.App;

/// <summary>
/// User settings, persisted to %APPDATA%\LIQ-Tool\settings.json.
/// </summary>
public sealed class AppSettings
{
    /// <summary>Include the Fluke-style overview + statistics pages in the multi-record PDF.</summary>
    public bool IncludeOverviewPages { get; set; } = true;

    /// <summary>Language of program and report: "en" (default) or "de".</summary>
    public string Language { get; set; } = "en";

    [JsonIgnore]
    public UiLanguage LanguageChoice =>
        string.Equals(Language, "de", StringComparison.OrdinalIgnoreCase) ? UiLanguage.German : UiLanguage.English;

    public const string DefaultTitleGerman = "Kabeltest-Bericht";
    public const string DefaultTitleEnglish = "Cable Test Report";

    /// <summary>Heading shown in place of the Fluke logo in the report.</summary>
    public string ReportTitle { get; set; } = DefaultTitleGerman;

    /// <summary>
    /// The heading to print: the user's own text, or, while the stored text is still one of the
    /// two default headings (or empty), the default heading of the current language.
    /// </summary>
    [JsonIgnore]
    public string EffectiveReportTitle =>
        string.IsNullOrWhiteSpace(ReportTitle) || ReportTitle == DefaultTitleGerman || ReportTitle == DefaultTitleEnglish
            ? Loc.T(DefaultTitleGerman, DefaultTitleEnglish)
            : ReportTitle;

    /// <summary>Show the "open .flw" dialog right after the program has started.</summary>
    public bool OpenFileDialogOnStart { get; set; } = true;

    /// <summary>
    /// "PDF — alle Tests": false = all reports in one file; true = one file per test,
    /// numbered at the end of the name (Name-001.pdf, Name-002.pdf, …).
    /// </summary>
    public bool SplitPdfPerTest { get; set; } = false;

    /// <summary>
    /// PDF layout of a cable test. false = all diagrams on one page. true = two pages:
    /// page 1 with the first diagram (Insertion Loss) at full height, page 2 with the
    /// remaining diagrams (Return Loss, NEXT) between the same header and footer.
    /// </summary>
    public bool CurvesOnTwoPages { get; set; } = false;

    // Main window as it was when the program was closed last (normal, i.e. not maximized, bounds).
    // null = never saved, the program then starts centred at its default size.
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }
    public int? WindowWidth { get; set; }
    public int? WindowHeight { get; set; }
    public bool WindowMaximized { get; set; }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "LIQ-Tool", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                var s = JsonSerializer.Deserialize<AppSettings>(json);
                if (s != null) return s;
            }
        }
        catch { /* fall back to defaults */ }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            string dir = Path.GetDirectoryName(FilePath)!;
            Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this,
                new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* best effort */ }
    }
}
