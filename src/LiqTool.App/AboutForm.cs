namespace LiqTool.App;

/// <summary>Menu Hilfe → Info: program version, commit and the libraries used.</summary>
public sealed class AboutForm : Form
{
    public AboutForm()
    {
        Text = "Info";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Icon = MainForm.LoadAppIcon() ?? Icon;
        ClientSize = new Size(440, 268);

        var picture = new PictureBox
        {
            Left = 16, Top = 16, Width = 64, Height = 64,
            SizeMode = PictureBoxSizeMode.Zoom
        };
        var appIcon = MainForm.LoadAppIcon();
        if (appIcon is not null)
        {
            using var large = new Icon(appIcon, 64, 64);
            picture.Image = large.ToBitmap();
            appIcon.Dispose();
        }

        var lblName = new Label
        {
            Text = AppInfo.Name,
            Left = 96, Top = 14, AutoSize = true,
            Font = new Font(Font.FontFamily, 14f, FontStyle.Bold)
        };
        var lblVersion = new Label
        {
            Text = $"Version {AppInfo.VersionWithCommit} {AppInfo.Credits}",
            Left = 98, Top = 44, AutoSize = true,
            // Without this a label takes "&" as the marker for a shortcut key and does not draw it.
            UseMnemonic = false
        };
        var lblAbout = new Label
        {
            Text = "Auswertung der Rohdaten aus LinkIQ-Ergebnisdateien (.flw)",
            Left = 98, Top = 64, AutoSize = true
        };

        var lblLibs = new Label
        {
            Text = "Verwendete Bibliotheken:",
            Left = 16, Top = 104, AutoSize = true
        };
        var txtLibs = new TextBox
        {
            Left = 16, Top = 124, Width = 408, Height = 92,
            Multiline = true, ReadOnly = true, TabStop = false,
            BorderStyle = BorderStyle.FixedSingle,
            Text = string.Join(Environment.NewLine,
                "ScottPlot — Diagramme — MIT",
                "PDFsharp — PDF-Erzeugung — MIT",
                "SVG.NET — Belegungsplan — Ms-PL",
                "Microsoft.Data.Sqlite — Lesen der .flw-Datei — MIT")
        };

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 344, Top = 228, Width = 80 };

        Controls.AddRange(new Control[] { picture, lblName, lblVersion, lblAbout, lblLibs, txtLibs, ok });
        AcceptButton = ok;
        CancelButton = ok;
    }
}
