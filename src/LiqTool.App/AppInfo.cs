using System.Reflection;

namespace LiqTool.App;

/// <summary>
/// Program name and version for title bar, info dialog and PDF footer.
/// The number itself is set in Directory.Build.props; nothing here needs editing for a new version.
/// </summary>
internal static class AppInfo
{
    public const string Name = "LIQ-Tool";

    /// <summary>Shown after the version in the window title and in the PDF footer.</summary>
    public const string Credits = "by Pentalon & Claude";

    /// <summary>Version as set in Directory.Build.props, e.g. "1.0".</summary>
    public static string Version { get; }

    /// <summary>Short Git commit the program was built from, e.g. "f2695c0"; empty if the build had no Git information.</summary>
    public static string Commit { get; }

    /// <summary>"1.0 (f2695c0)", or just "1.0" when the commit is unknown.</summary>
    public static string VersionWithCommit => Commit.Length > 0 ? $"{Version} ({Commit})" : Version;

    static AppInfo()
    {
        var asm = typeof(AppInfo).Assembly;

        // The SDK writes "<Version>+<full commit hash>" into this attribute.
        string info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        int plus = info.IndexOf('+');
        string version = plus >= 0 ? info.Substring(0, plus) : info;
        string commit = plus >= 0 ? info.Substring(plus + 1) : "";

        if (version.Length == 0)
        {
            var v = asm.GetName().Version;
            version = v is null ? "?" : $"{v.Major}.{v.Minor}";
        }

        Version = version;
        Commit = commit.Length > 7 ? commit.Substring(0, 7) : commit;
    }
}
