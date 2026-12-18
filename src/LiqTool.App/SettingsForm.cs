namespace LiqTool.App;

public sealed class SettingsForm : Form
{
    private readonly CheckBox _chkOverview = new();
    private readonly CheckBox _chkOpenOnStart = new();
    private readonly CheckBox _chkSplitPdf = new();
    private readonly CheckBox _chkTwoPages = new();
    private readonly TextBox _txtTitle = new();
    public AppSettings Settings { get; }

    public SettingsForm(AppSettings settings)
    {
        Settings = settings;

        Text = "Einstellungen";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        Icon = MainForm.LoadAppIcon() ?? Icon;
        ClientSize = new Size(440, 254);

        var lblTitle = new Label
        {
            Text = "Berichtsüberschrift (statt Logo):",
            Left = 16, Top = 18, Width = 400, AutoSize = true
        };
        _txtTitle.Left = 16; _txtTitle.Top = 40; _txtTitle.Width = 408;
        _txtTitle.Text = settings.ReportTitle;

        _chkOverview.Left = 16; _chkOverview.Top = 82; _chkOverview.Width = 408;
        _chkOverview.AutoSize = true;
        _chkOverview.Text = "Übersichts- und Statistikseiten im Mehrfach-PDF einfügen";
        _chkOverview.Checked = settings.IncludeOverviewPages;

        _chkSplitPdf.Left = 16; _chkSplitPdf.Top = 110; _chkSplitPdf.Width = 408;
        _chkSplitPdf.AutoSize = true;
        _chkSplitPdf.Text = "„PDF — alle Tests“: je Test eine eigene Datei (Name-001.pdf, …)";
        _chkSplitPdf.Checked = settings.SplitPdfPerTest;

        _chkTwoPages.Left = 16; _chkTwoPages.Top = 138; _chkTwoPages.Width = 408;
        _chkTwoPages.AutoSize = true;
        _chkTwoPages.Text = "PDF: Diagramme auf zwei Seiten (Seite 2: Return Loss und NEXT)";
        _chkTwoPages.Checked = settings.CurvesOnTwoPages;

        _chkOpenOnStart.Left = 16; _chkOpenOnStart.Top = 166; _chkOpenOnStart.Width = 408;
        _chkOpenOnStart.AutoSize = true;
        _chkOpenOnStart.Text = "Beim Programmstart „Datei öffnen“ anzeigen";
        _chkOpenOnStart.Checked = settings.OpenFileDialogOnStart;

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 256, Top = 212, Width = 80 };
        var cancel = new Button { Text = "Abbrechen", DialogResult = DialogResult.Cancel, Left = 344, Top = 212, Width = 80 };
        ok.Click += (_, _) =>
        {
            settings.ReportTitle = string.IsNullOrWhiteSpace(_txtTitle.Text) ? "Kabeltest-Bericht" : _txtTitle.Text.Trim();
            settings.IncludeOverviewPages = _chkOverview.Checked;
            settings.OpenFileDialogOnStart = _chkOpenOnStart.Checked;
            settings.SplitPdfPerTest = _chkSplitPdf.Checked;
            settings.CurvesOnTwoPages = _chkTwoPages.Checked;
        };

        Controls.AddRange(new Control[] { lblTitle, _txtTitle, _chkOverview, _chkSplitPdf, _chkTwoPages, _chkOpenOnStart, ok, cancel });
        AcceptButton = ok;
        CancelButton = cancel;
    }
}
