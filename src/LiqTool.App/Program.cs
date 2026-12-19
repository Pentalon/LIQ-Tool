using LiqTool.Core;

namespace LiqTool.App;

internal static class Program
{
    /// <param name="args">Optional: path of a .flw file to open right away.</param>
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        // The language is fixed before the first window is built.
        var settings = AppSettings.Load();
        Loc.Language = settings.LanguageChoice;

        string? startFile = args.Length > 0 && File.Exists(args[0]) ? args[0] : null;
        Application.Run(new MainForm(settings, startFile));
    }
}
