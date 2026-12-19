using LiqTool.Core;

namespace LiqTool.App;

public sealed class SettingsForm : Form
{
    private readonly CheckBox _chkOverview = new();
    private readonly CheckBox _chkOpenOnStart = new();
    private readonly CheckBox _chkSplitPdf = new();
    private readonly CheckBox _chkTwoPages = new();
    private readonly ComboBox _cmbLanguage = new();
    private readonly TextBox _txtTitle = new();
    public AppSettings Settings { get; }

    public SettingsForm(AppSettings settings)
    {
        Settings = settings;

        Text = Loc.T("Einstellungen", "Settings");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        Icon = MainForm.LoadAppIcon() ?? Icon;
        ClientSize = new Size(440, 288);

        var lblTitle = new Label
        {
            Text = Loc.T("Berichtsüberschrift (statt Logo):", "Report heading (instead of a logo):"),
            Left = 16, Top = 18, Width = 400, AutoSize = true
        };
        _txtTitle.Left = 16; _txtTitle.Top = 40; _txtTitle.Width = 408;
        _txtTitle.Text = settings.EffectiveReportTitle;

        _chkOverview.Left = 16; _chkOverview.Top = 82; _chkOverview.Width = 408;
        _chkOverview.AutoSize = true;
        _chkOverview.Text = Loc.T(
            "Übersichts- und Statistikseiten im Mehrfach-PDF einfügen",
            "Include overview and statistics pages in the PDF of all tests");
        _chkOverview.Checked = settings.IncludeOverviewPages;

        _chkSplitPdf.Left = 16; _chkSplitPdf.Top = 110; _chkSplitPdf.Width = 408;
        _chkSplitPdf.AutoSize = true;
        _chkSplitPdf.Text = Loc.T(
            "„PDF — alle Tests“: je Test eine eigene Datei (Name-001.pdf, …)",
            "“PDF — all tests”: one file per test (name-001.pdf, …)");
        _chkSplitPdf.Checked = settings.SplitPdfPerTest;

        _chkTwoPages.Left = 16; _chkTwoPages.Top = 138; _chkTwoPages.Width = 408;
        _chkTwoPages.AutoSize = true;
        _chkTwoPages.Text = Loc.T(
            "PDF: Diagramme auf zwei Seiten (Seite 2: Return Loss und NEXT)",
            "PDF: diagrams on two pages (page 2: Return Loss and NEXT)");
        _chkTwoPages.Checked = settings.CurvesOnTwoPages;

        _chkOpenOnStart.Left = 16; _chkOpenOnStart.Top = 166; _chkOpenOnStart.Width = 408;
        _chkOpenOnStart.AutoSize = true;
        _chkOpenOnStart.Text = Loc.T(
            "Beim Programmstart „Datei öffnen“ anzeigen",
            "Show “Open file” when the program starts");
        _chkOpenOnStart.Checked = settings.OpenFileDialogOnStart;

        // Language of program and report. Index 0 = English, 1 = Deutsch.
        var lblLanguage = new Label
        {
            Text = Loc.T("Sprache:", "Language:"),
            Left = 16, Top = 204, AutoSize = true
        };
        _cmbLanguage.Left = 110; _cmbLanguage.Top = 200; _cmbLanguage.Width = 150;
        _cmbLanguage.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbLanguage.Items.Add("English");
        _cmbLanguage.Items.Add("Deutsch");
        _cmbLanguage.SelectedIndex = settings.LanguageChoice == UiLanguage.German ? 1 : 0;

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 256, Top = 246, Width = 80 };
        var cancel = new Button
        {
            Text = Loc.T("Abbrechen", "Cancel"),
            DialogResult = DialogResult.Cancel, Left = 344, Top = 246, Width = 80
        };
        ok.Click += (_, _) =>
        {
            // An empty heading means "the default heading of the language".
            settings.ReportTitle = string.IsNullOrWhiteSpace(_txtTitle.Text)
                ? AppSettings.DefaultTitleGerman
                : _txtTitle.Text.Trim();
            settings.IncludeOverviewPages = _chkOverview.Checked;
            settings.OpenFileDialogOnStart = _chkOpenOnStart.Checked;
            settings.SplitPdfPerTest = _chkSplitPdf.Checked;
            settings.CurvesOnTwoPages = _chkTwoPages.Checked;
            settings.Language = _cmbLanguage.SelectedIndex == 1 ? "de" : "en";
        };

        Controls.AddRange(new Control[]
        {
            lblTitle, _txtTitle, _chkOverview, _chkSplitPdf, _chkTwoPages, _chkOpenOnStart,
            lblLanguage, _cmbLanguage, ok, cancel
        });
        AcceptButton = ok;
        CancelButton = cancel;
    }
}
