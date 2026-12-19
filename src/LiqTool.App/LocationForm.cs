using LiqTool.Core;

namespace LiqTool.App;

/// <summary>
/// Menu Bearbeiten → Projekt und Standort: the user's own entries for one test
/// (customer, project, location, note). They go into the companion file, never into the .flw.
/// </summary>
public sealed class LocationForm : Form
{
    /// <summary>The fields in dialog order, with the German wording that Loc.Field turns into the label.</summary>
    private static readonly (EditField Field, string Key)[] Fields =
    {
        (EditField.Customer, "Kunde"),
        (EditField.Project, "Projekt"),
        (EditField.Site, "Ort"),
        (EditField.Building, "Gebäude"),
        (EditField.Floor, "Stockwerk"),
        (EditField.Room, "Raum"),
        (EditField.Rack, "Rack"),
        (EditField.Patch, "Patch"),
        (EditField.Note, "Notiz")
    };

    private readonly TextBox[] _text = new TextBox[Fields.Length];
    private readonly CheckBox[] _forAll = new CheckBox[Fields.Length];

    public LocationForm(TestRecord record, string companionFileName)
    {
        Text = Loc.T("Projekt und Standort", "Project and location") + " — " + record.CableId;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Icon = MainForm.LoadAppIcon() ?? Icon;

        const int labelX = 16, textX = 120, textW = 262, checkX = 404;

        var captionAll = new Label
        {
            Text = Loc.T("für alle Tests", "for all tests"),
            Left = checkX - 14, Top = 14, AutoSize = true
        };
        Controls.Add(captionAll);

        int y = 40;
        for (int i = 0; i < Fields.Length; i++)
        {
            bool isNote = Fields[i].Field == EditField.Note;

            Controls.Add(new Label
            {
                Text = Loc.Field(Fields[i].Key) + ":",
                Left = labelX, Top = y + 3, AutoSize = true
            });

            var box = new TextBox
            {
                Left = textX, Top = y, Width = textW,
                Text = record.Value(Fields[i].Field) ?? "",
                TabIndex = i * 2
            };
            if (isNote)
            {
                box.Multiline = true;
                box.AcceptsReturn = true;      // Enter makes a new line here instead of closing the dialog
                box.ScrollBars = ScrollBars.Vertical;
                box.Height = 62;
            }
            _text[i] = box;
            Controls.Add(box);

            var check = new CheckBox
            {
                Left = checkX, Top = y + 2, Width = 20, Height = 20,
                TabIndex = i * 2 + 1,
                AccessibleName = Loc.T("für alle Tests übernehmen", "apply to all tests")
            };
            _forAll[i] = check;
            Controls.Add(check);

            y += isNote ? 70 : 28;
        }

        var hint = new Label
        {
            Text = Loc.T(
                "Ein leeres Feld zeigt wieder den Wert aus der .flw-Datei.\n" +
                $"Gespeichert wird in {companionFileName}; die .flw-Datei bleibt unverändert.",
                "An empty field shows the value of the .flw file again.\n" +
                $"Saved to {companionFileName}; the .flw file is not changed."),
            Left = labelX, Top = y + 2, AutoSize = true,
            ForeColor = SystemColors.GrayText,
            UseMnemonic = false      // a file name may contain "&"
        };
        Controls.Add(hint);
        y += 44;

        var ok = new Button
        {
            Text = "OK", DialogResult = DialogResult.OK,
            Left = 296, Top = y, Width = 80, TabIndex = 100
        };
        var cancel = new Button
        {
            Text = Loc.T("Abbrechen", "Cancel"), DialogResult = DialogResult.Cancel,
            Left = 384, Top = y, Width = 80, TabIndex = 101
        };
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;

        ClientSize = new Size(480, y + 40);
    }

    public int FieldCount => Fields.Length;

    public EditField FieldAt(int index) => Fields[index].Field;

    /// <summary>Text of a field as entered, trimmed.</summary>
    public string ValueAt(int index) => _text[index].Text.Trim();

    /// <summary>True if the field's value is to go to every test of the file.</summary>
    public bool ForAllAt(int index) => _forAll[index].Checked;
}
