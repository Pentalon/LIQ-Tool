namespace LiqTool.App;

public sealed class SettingsForm : Form
{
    private readonly CheckBox _chkOverview = new();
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
        ClientSize = new Size(440, 170);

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

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 256, Top = 128, Width = 80 };
        var cancel = new Button { Text = "Abbrechen", DialogResult = DialogResult.Cancel, Left = 344, Top = 128, Width = 80 };
        ok.Click += (_, _) =>
        {
            settings.ReportTitle = string.IsNullOrWhiteSpace(_txtTitle.Text) ? "Kabeltest-Bericht" : _txtTitle.Text.Trim();
            settings.IncludeOverviewPages = _chkOverview.Checked;
        };

        Controls.AddRange(new Control[] { lblTitle, _txtTitle, _chkOverview, ok, cancel });
        AcceptButton = ok;
        CancelButton = cancel;
    }
}
