using System.ComponentModel;
using System.Globalization;
using LiqTool.App.Export;
using LiqTool.Core;
using ScottPlot.WinForms;

namespace LiqTool.App;

public sealed class MainForm : Form
{
    private readonly DataGridView _dgvRecords = new();
    private readonly DataGridView _dgvGrades = new();
    private readonly ComboBox _cboGroup = new();
    private readonly Label _lblMeta = new();
    private readonly FormsPlot _plot = new();
    private readonly StatusStrip _status = new();
    private readonly ToolStripStatusLabel _statusLabel = new();
    private SplitContainer _scMain = null!;
    private SplitContainer _scRight = null!;

    private List<TestRecord> _records = new();
    private TestRecord? _current;
    private readonly AppSettings _settings = AppSettings.Load();
    private string _loadedFileName = "";

    public MainForm()
    {
        Text = "LIQ-Tool — LinkIQ Rohdaten-Auswertung";
        Width = 1200;
        Height = 780;
        StartPosition = FormStartPosition.CenterScreen;

        // Add the fill control first, status next, menu last: WinForms docks the
        // most-recently-added edge controls first and lets the fill take the rest.
        BuildLayout();
        BuildMenu();
        UpdateEnabled();
    }

    // ---------- UI construction ----------

    private void BuildMenu()
    {
        var menu = new MenuStrip();

        var file = new ToolStripMenuItem("&Datei");
        file.DropDownItems.Add("&Öffnen (.flw)…", null, (_, _) => OpenFlw());
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add("&Beenden", null, (_, _) => Close());
        menu.Items.Add(file);

        var export = new ToolStripMenuItem("&Export");
        export.DropDownItems.Add("CSV — aktueller Test (Kurven)…", null, (_, _) => ExportCsvCurrent());
        export.DropDownItems.Add("CSV — Zusammenfassung aller Tests…", null, (_, _) => ExportCsvSummary());
        export.DropDownItems.Add(new ToolStripSeparator());
        export.DropDownItems.Add("PDF — aktueller Test…", null, (_, _) => ExportPdfCurrent());
        export.DropDownItems.Add("PDF — alle Tests…", null, (_, _) => ExportPdfAll());
        menu.Items.Add(export);

        var extras = new ToolStripMenuItem("E&xtras");
        extras.DropDownItems.Add("&Einstellungen…", null, (_, _) => OpenSettings());
        menu.Items.Add(extras);

        MainMenuStrip = menu;
        Controls.Add(menu);
    }

    private void BuildLayout()
    {
        // left: record list
        _dgvRecords.Dock = DockStyle.Fill;
        _dgvRecords.ReadOnly = true;
        _dgvRecords.AllowUserToAddRows = false;
        _dgvRecords.AllowUserToDeleteRows = false;
        _dgvRecords.RowHeadersVisible = false;
        _dgvRecords.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _dgvRecords.MultiSelect = false;
        _dgvRecords.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _dgvRecords.Columns.Add(Col("Kabel", 45));
        _dgvRecords.Columns.Add(Col("Ergebnis", 20));
        _dgvRecords.Columns.Add(Col("Länge m", 15));
        _dgvRecords.Columns.Add(Col("Datum", 35));
        _dgvRecords.SelectionChanged += (_, _) => OnRecordSelected();

        // right top: combo + metadata
        var topBar = new Panel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(6) };
        _cboGroup.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboGroup.Width = 220;
        _cboGroup.Left = 6; _cboGroup.Top = 8;
        _cboGroup.SelectedIndexChanged += (_, _) => RedrawPlot();
        _lblMeta.AutoSize = false;
        _lblMeta.Dock = DockStyle.Bottom;
        _lblMeta.Height = 20;
        _lblMeta.TextAlign = ContentAlignment.MiddleLeft;
        topBar.Controls.Add(_cboGroup);
        topBar.Controls.Add(_lblMeta);

        _plot.Dock = DockStyle.Fill;

        // right bottom: grades
        _dgvGrades.Dock = DockStyle.Fill;
        _dgvGrades.ReadOnly = true;
        _dgvGrades.AllowUserToAddRows = false;
        _dgvGrades.RowHeadersVisible = false;
        _dgvGrades.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _dgvGrades.Columns.Add(Col("Datenrate", 40));
        _dgvGrades.Columns.Add(Col("Ergebnis", 25));
        _dgvGrades.Columns.Add(Col("Details", 35));

        var rightTop = new Panel { Dock = DockStyle.Fill };
        rightTop.Controls.Add(_plot);
        rightTop.Controls.Add(topBar);

        _scRight = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        _scRight.Panel1.Controls.Add(rightTop);
        _scRight.Panel2.Controls.Add(_dgvGrades);

        _scMain = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
        _scMain.Panel1.Controls.Add(_dgvRecords);
        _scMain.Panel2.Controls.Add(_scRight);

        Controls.Add(_scMain);

        _status.Items.Add(_statusLabel);
        _statusLabel.Text = "Bereit. Datei über Datei → Öffnen laden.";
        Controls.Add(_status);
    }

    private static DataGridViewTextBoxColumn Col(string header, int fillWeight) =>
        new() { HeaderText = header, FillWeight = fillWeight, SortMode = DataGridViewColumnSortMode.NotSortable };

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // Set splitter positions once the controls have a real size.
        TrySetSplitter(_scMain, 330);
        TrySetSplitter(_scRight, 460);
    }

    private static void TrySetSplitter(SplitContainer sc, int distance)
    {
        try
        {
            int max = (sc.Orientation == Orientation.Vertical ? sc.Width : sc.Height)
                      - sc.Panel2MinSize - sc.SplitterWidth;
            if (distance >= sc.Panel1MinSize && distance <= max)
                sc.SplitterDistance = distance;
        }
        catch { /* leave default */ }
    }

    // ---------- actions ----------

    private void OpenFlw()
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "LinkWare-Datei (*.flw)|*.flw|Alle Dateien (*.*)|*.*",
            Title = ".flw öffnen"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            Cursor = Cursors.WaitCursor;
            _records = FlwReader.Read(dlg.FileName);
            _loadedFileName = Path.GetFileName(dlg.FileName);
            PopulateRecords();
            _statusLabel.Text = $"{_records.Count} Test(s) geladen aus {_loadedFileName}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Konnte die Datei nicht lesen:\n" + ex.Message,
                "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Cursor = Cursors.Default;
            UpdateEnabled();
        }
    }

    private void PopulateRecords()
    {
        _dgvRecords.Rows.Clear();
        foreach (var r in _records)
        {
            int idx = _dgvRecords.Rows.Add(
                r.CableId,
                r.ResultShort,
                r.LengthM.ToString("0.0", CultureInfo.CurrentCulture),
                r.TimestampLocal == DateTime.MinValue ? "" : r.TimestampLocal.ToString("dd.MM.yyyy HH:mm"));
            _dgvRecords.Rows[idx].Tag = r;
            var cell = _dgvRecords.Rows[idx].Cells[1];
            cell.Style.ForeColor = r.Result switch
            {
                TestResult.Pass => Color.ForestGreen,
                TestResult.Fail => Color.Firebrick,
                _ => Color.DimGray
            };
        }
        if (_dgvRecords.Rows.Count > 0)
            _dgvRecords.Rows[0].Selected = true;
    }

    private void OnRecordSelected()
    {
        if (_dgvRecords.SelectedRows.Count == 0) { _current = null; return; }
        _current = _dgvRecords.SelectedRows[0].Tag as TestRecord;
        if (_current == null) return;

        // parameter groups
        _cboGroup.Items.Clear();
        var groups = PlotBuilder.GroupsInRecord(_current);
        foreach (var g in groups)
            _cboGroup.Items.Add(new GroupItem(g));
        if (_cboGroup.Items.Count > 0)
            _cboGroup.SelectedIndex = 0;
        else
            _plot.Plot.Clear();

        FillGrades();
        FillMeta();
        RedrawPlot();
        UpdateEnabled();
    }

    private void FillMeta()
    {
        if (_current is null) { _lblMeta.Text = ""; return; }
        string temp = _current.TemperatureC.HasValue
            ? $"{_current.TemperatureC.Value.ToString("0.#", CultureInfo.CurrentCulture)} °C" : "-";
        _lblMeta.Text =
            $"Limit: {_current.Standard ?? "-"}    Länge: {_current.LengthM:0.0} m    " +
            $"NVP: {_current.Nvp:0.##}    Delay: {_current.OverallDelayNs:0.#} ns    Temp: {temp}    " +
            $"Ergebnis: {_current.ResultText}";
    }

    private void FillGrades()
    {
        _dgvGrades.Rows.Clear();
        if (_current is null) return;
        foreach (var g in _current.RateGrades)
        {
            string rate = g.Selected ? g.DisplayRate + "  (gewählt)" : g.DisplayRate;
            int idx = _dgvGrades.Rows.Add(rate, g.StatusText, g.FailureDetail ?? "");
            _dgvGrades.Rows[idx].Cells[1].Style.ForeColor = g.State switch
            {
                RateState.Pass => Color.ForestGreen,
                RateState.Fail => Color.Firebrick,
                _ => Color.DimGray
            };
        }
    }

    private void RedrawPlot()
    {
        if (_current is null || _cboGroup.SelectedItem is not GroupItem gi)
        {
            _plot.Plot.Clear();
            _plot.Refresh();
            return;
        }
        PlotBuilder.Configure(_plot.Plot, _current, gi.Kind);
        _plot.Plot.Axes.AutoScale();
        _plot.Refresh();
    }

    private void ExportCsvCurrent()
    {
        if (_current is null) return;
        using var dlg = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            FileName = Sanitize(_current.CableId) + ".csv"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Guard(() => { CsvExporter.ExportCurves(_current!, dlg.FileName); Done(dlg.FileName); });
    }

    private void ExportCsvSummary()
    {
        if (_records.Count == 0) return;
        using var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "Zusammenfassung.csv" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Guard(() => { CsvExporter.ExportSummary(_records, dlg.FileName); Done(dlg.FileName); });
    }

    private void ExportPdfCurrent()
    {
        if (_current is null) return;
        using var dlg = new SaveFileDialog { Filter = "PDF (*.pdf)|*.pdf", FileName = Sanitize(_current.CableId) + ".pdf" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Guard(() =>
        {
            PdfReportBuilder.Build(new[] { _current! }, dlg.FileName, _settings.ReportTitle, false, SourceName());
            Done(dlg.FileName);
        });
    }

    private void ExportPdfAll()
    {
        if (_records.Count == 0) return;
        using var dlg = new SaveFileDialog { Filter = "PDF (*.pdf)|*.pdf", FileName = "LinkIQ-Report.pdf" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Guard(() =>
        {
            PdfReportBuilder.Build(_records, dlg.FileName, _settings.ReportTitle,
                _settings.IncludeOverviewPages, SourceName());
            Done(dlg.FileName);
        });
    }

    private string SourceName() => string.IsNullOrEmpty(_loadedFileName) ? "LinkIQ" : _loadedFileName;

    private void OpenSettings()
    {
        using var dlg = new SettingsForm(_settings);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _settings.Save();
    }

    private void Guard(Action a)
    {
        try { Cursor = Cursors.WaitCursor; a(); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Export fehlgeschlagen:\n" + ex.Message,
                "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { Cursor = Cursors.Default; }
    }

    private void Done(string path)
    {
        _statusLabel.Text = "Gespeichert: " + path;
        if (MessageBox.Show(this, "Gespeichert:\n" + path + "\n\nDatei öffnen?",
                "Fertig", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
            catch { /* ignore */ }
        }
    }

    private void UpdateEnabled()
    {
        bool has = _records.Count > 0;
        foreach (ToolStripMenuItem top in MainMenuStrip!.Items)
            if (top.Text == "&Export")
                foreach (ToolStripItem it in top.DropDownItems)
                    it.Enabled = has;
    }

    private static string Sanitize(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            s = s.Replace(c, '_');
        return s;
    }

    private sealed class GroupItem
    {
        public ParamKind Kind { get; }
        public GroupItem(ParamKind kind) => Kind = kind;
        public override string ToString() => SweepMath.KindLabel(Kind);
    }
}
