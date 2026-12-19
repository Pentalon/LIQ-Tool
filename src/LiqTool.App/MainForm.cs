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
    private readonly TabControl _tabs = new();
    private readonly Panel _plotHost = new();   // plot + reading aid; moves to the active tab
    private readonly Panel _hint = new();       // "besser" arrow right of the plot
    private readonly PictureBox _picWiremap = new();

    // Details of the selected test (same fields as the header band of the PDF report).
    private readonly TableLayoutPanel _details = new();
    private readonly Dictionary<string, Label> _detailValues = new();
    private static readonly string[] DetailKeys =
    {
        "Kabelkennung", "Testzusammenfassung", "Datum/Uhrzeit", "Grenze", "Länge", "NVP",
        "Laufzeit", "Temperatur",
        "Schirmungstest", "Crossovers erlaubt", "Pinbelegung", "Gerät", "Seriennummer", "Software-Version",
        "Kalibrierdatum", "Grenzwert-Version",
        // project and location of the link, as in the footer of the report
        "Projekt", "Ort", "Gebäude", "Stockwerk", "Raum", "Rack", "Patch"
    };
    private readonly Label _lblWiremap = new();

    // One tab per measurement family; a family without data gets a greyed-out tab.
    private static readonly ParamKind[] TabKinds =
        { ParamKind.InsertionLoss, ParamKind.ReturnLoss, ParamKind.Next };
    private readonly bool[] _tabAvailable = new bool[TabKinds.Length];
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
        Text = $"{AppInfo.Name} {AppInfo.VersionWithCommit} {AppInfo.Credits} — LinkIQ Rohdaten-Auswertung";
        Width = 1200;
        Height = 900;   // room for the details block, Belegungsplan and the list of tests
        StartPosition = FormStartPosition.CenterScreen;
        RestoreWindowPlacement();
        Icon = LoadAppIcon() ?? Icon;

        // Add the fill control first, status next, menu last: WinForms docks the
        // most-recently-added edge controls first and lets the fill take the rest.
        BuildLayout();
        BuildMenu();
        UpdateEnabled();
    }

    /// <summary>The program icon from the embedded resource; null if it cannot be loaded.</summary>
    internal static Icon? LoadAppIcon()
    {
        try
        {
            using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("LiqTool.App.liq-tool.ico");
            return stream is null ? null : new Icon(stream);
        }
        catch
        {
            return null;
        }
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

        var help = new ToolStripMenuItem("&Hilfe");
        help.DropDownItems.Add("&Info…", null, (_, _) =>
        {
            using var dlg = new AboutForm();
            dlg.ShowDialog(this);
        });
        menu.Items.Add(help);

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

        // right top: the chart with one tab per family (test details are in the left column)
        _plot.Dock = DockStyle.Fill;

        // reading aid right of the plot: arrow up/down plus the word "besser"
        _hint.Dock = DockStyle.Right;
        _hint.Width = 28;
        _hint.BackColor = SystemColors.Control;   // same grey as the area around the plot
        _hint.Paint += PaintHint;
        _hint.Resize += (_, _) => _hint.Invalidate();

        _plotHost.Dock = DockStyle.Fill;
        _plotHost.BackColor = SystemColors.Control;
        _plotHost.Controls.Add(_plot);   // fill, added first
        _plotHost.Controls.Add(_hint);

        _tabs.Dock = DockStyle.Fill;
        _tabs.Padding = new Point(14, 4);
        _tabs.DrawMode = TabDrawMode.OwnerDrawFixed;   // needed to grey out a tab caption
        _tabs.ShowToolTips = true;
        foreach (var kind in TabKinds)
            _tabs.TabPages.Add(new TabPage(SweepMath.KindLabel(kind))
            {
                // shown when hovering the tab caption: meaning of the value and which direction is good
                ToolTipText = SweepMath.KindHint(kind)
            });
        _tabs.TabPages[0].Controls.Add(_plotHost);
        _tabs.DrawItem += DrawTabHeader;
        _tabs.Selecting += (_, e) =>
        {
            // A tab without data cannot be opened.
            if (e.TabPageIndex >= 0 && e.TabPageIndex < _tabAvailable.Length && !_tabAvailable[e.TabPageIndex])
                e.Cancel = true;
        };
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            _tabs.SelectedTab?.Controls.Add(_plotHost);   // the single plot (with its hint) moves to the active tab
            RedrawPlot();
        };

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
        rightTop.Controls.Add(_tabs);

        _scRight = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        _scRight.Panel1.Controls.Add(rightTop);
        _scRight.Panel2.Controls.Add(_dgvGrades);

        _scMain = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
        // left: test details on top, then the Belegungsplan (wiremap), then the list of tests
        _details.Dock = DockStyle.Top;
        _details.AutoSize = true;
        _details.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _details.Padding = new Padding(4);
        _details.ColumnCount = 2;
        _details.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _details.RowCount = DetailKeys.Length;
        for (int i = 0; i < DetailKeys.Length; i++)
        {
            _details.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var key = new Label { Text = DetailKeys[i] + ":", AutoSize = true, Margin = new Padding(0, 1, 8, 1) };
            var value = new Label { Text = "–", AutoSize = true, Margin = new Padding(0, 1, 0, 1) };
            if (i < 2) value.Font = new Font(Font, FontStyle.Bold);   // cable name and verdict
            _details.Controls.Add(key, 0, i);
            _details.Controls.Add(value, 1, i);
            _detailValues[DetailKeys[i]] = value;
        }

        _lblWiremap.Dock = DockStyle.Top;
        _lblWiremap.Height = 24;
        _lblWiremap.AutoSize = false;
        _lblWiremap.TextAlign = ContentAlignment.MiddleLeft;
        _lblWiremap.Padding = new Padding(4, 0, 0, 0);
        _lblWiremap.Font = new Font(Font, FontStyle.Bold);
        _lblWiremap.Text = "Belegungsplan: –";
        _lblWiremap.ForeColor = SystemColors.GrayText;

        _picWiremap.Dock = DockStyle.Top;
        _picWiremap.Height = 186;
        _picWiremap.SizeMode = PictureBoxSizeMode.Zoom;
        _picWiremap.BackColor = Color.White;

        var left = new Panel { Dock = DockStyle.Fill };
        left.Controls.Add(_dgvRecords);    // fill, added first
        left.Controls.Add(_picWiremap);    // below the caption
        left.Controls.Add(_lblWiremap);    // above the picture
        left.Controls.Add(_details);       // top-most
        // keep the picture at the aspect ratio of the wiremap drawing (425 x 240)
        left.Resize += (_, _) => _picWiremap.Height = Math.Max(60, left.ClientSize.Width * 240 / 425);

        _scMain.Panel1.Controls.Add(left);
        _scMain.Panel2.Controls.Add(_scRight);

        Controls.Add(_scMain);

        _status.Items.Add(_statusLabel);
        _statusLabel.Text = "Bereit. Datei über Datei → Öffnen laden.";
        Controls.Add(_status);
    }

    private void DrawTabHeader(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _tabs.TabPages.Count) return;
        bool available = e.Index < _tabAvailable.Length && _tabAvailable[e.Index];
        bool selected = e.Index == _tabs.SelectedIndex;

        using var back = new SolidBrush(selected ? SystemColors.Window : SystemColors.Control);
        e.Graphics.FillRectangle(back, e.Bounds);
        TextRenderer.DrawText(e.Graphics, _tabs.TabPages[e.Index].Text, e.Font ?? _tabs.Font, e.Bounds,
            available ? SystemColors.ControlText : SystemColors.GrayText,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    /// <summary>
    /// Same reading aid as in the PDF: the word "besser" written vertically and an
    /// arrow pointing up (higher value is better) or down (lower value is better).
    /// </summary>
    private void PaintHint(object? sender, PaintEventArgs e)
    {
        int idx = _tabs.SelectedIndex;
        if (_current is null || idx < 0 || idx >= TabKinds.Length || !_tabAvailable[idx]) return;
        bool up = SweepMath.HigherIsBetter(TabKinds[idx]);

        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        const float arrowLen = 36, gap = 6, headW = 10, headH = 11;
        using var font = new Font(Font, FontStyle.Bold);
        float textLen = g.MeasureString("besser", font).Width;
        float cx = _hint.ClientSize.Width / 2f;
        float top = (_hint.ClientSize.Height - (arrowLen + gap + textLen)) / 2f;

        var color = Color.FromArgb(64, 64, 64);
        using var brush = new SolidBrush(color);
        using var pen = new Pen(color, 1.6f);

        // arrow on the side it points to: above the word for "up", below it for "down"
        float arrowTop = up ? top : top + textLen + gap;
        float textCy = up ? top + arrowLen + gap + textLen / 2 : top + textLen / 2;

        if (up)
        {
            g.DrawLine(pen, cx, arrowTop + headH - 1, cx, arrowTop + arrowLen);
            g.FillPolygon(brush, new[]
            {
                new PointF(cx, arrowTop),
                new PointF(cx - headW / 2, arrowTop + headH),
                new PointF(cx + headW / 2, arrowTop + headH)
            });
        }
        else
        {
            float tip = arrowTop + arrowLen;
            g.DrawLine(pen, cx, arrowTop, cx, tip - headH + 1);
            g.FillPolygon(brush, new[]
            {
                new PointF(cx, tip),
                new PointF(cx - headW / 2, tip - headH),
                new PointF(cx + headW / 2, tip - headH)
            });
        }

        // the word, rotated to read bottom-to-top like the axis label on the left
        var state = g.Save();
        g.TranslateTransform(cx, textCy);
        g.RotateTransform(-90);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("besser", font, brush, 0, 0, sf);
        g.Restore(state);
    }

    private static DataGridViewTextBoxColumn Col(string header, int fillWeight) =>
        new() { HeaderText = header, FillWeight = fillWeight, SortMode = DataGridViewColumnSortMode.NotSortable };

    /// <summary>
    /// Puts the window where it was when the program was closed last. Falls back to the
    /// centred default if nothing is saved or the saved place is on a screen that is gone.
    /// </summary>
    private void RestoreWindowPlacement()
    {
        var s = _settings;
        if (s.WindowX is int x && s.WindowY is int y &&
            s.WindowWidth is int w && s.WindowHeight is int h && w >= 400 && h >= 300)
        {
            var saved = new Rectangle(x, y, w, h);
            // usable only if a graspable part of it lies on a screen connected right now
            bool onScreen = Screen.AllScreens.Any(screen =>
            {
                var part = Rectangle.Intersect(screen.WorkingArea, saved);
                return part.Width >= 120 && part.Height >= 80;
            });
            if (onScreen)
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = saved;
            }
        }
        if (s.WindowMaximized) WindowState = FormWindowState.Maximized;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel) return;

        // For a maximized or minimized window, RestoreBounds is its normal size and place.
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        _settings.WindowX = bounds.X;
        _settings.WindowY = bounds.Y;
        _settings.WindowWidth = bounds.Width;
        _settings.WindowHeight = bounds.Height;
        _settings.WindowMaximized = WindowState == FormWindowState.Maximized;
        _settings.Save();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // Set splitter positions once the controls have a real size.
        TrySetSplitter(_scMain, 330);
        TrySetSplitter(_scRight, 460);

        // Queued instead of called directly, so the main window is drawn before the dialog opens.
        if (_settings.OpenFileDialogOnStart)
            BeginInvoke((MethodInvoker)OpenFlw);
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

        // Which families does this record have data for?
        for (int i = 0; i < TabKinds.Length; i++)
        {
            ParamKind kind = TabKinds[i];
            _tabAvailable[i] = _current.Sweeps.Any(s => s.Kind == kind && s.HasData);
        }

        // Stay on the current tab if it has data, otherwise go to the first that has.
        int sel = _tabs.SelectedIndex;
        if (sel < 0 || sel >= _tabAvailable.Length || !_tabAvailable[sel])
        {
            int first = Array.IndexOf(_tabAvailable, true);
            if (first >= 0) _tabs.SelectedIndex = first;
        }
        _tabs.Invalidate();   // repaint captions (grey / normal)

        ShowDetails();
        ShowWiremap();

        FillGrades();
        RedrawPlot();
        UpdateEnabled();
    }

    private void ShowDetails()
    {
        void Set(string key, string? value) =>
            _detailValues[key].Text = string.IsNullOrWhiteSpace(value) ? "–" : value;

        var r = _current;
        if (r is null)
        {
            foreach (var label in _detailValues.Values) label.Text = "–";
            _detailValues["Testzusammenfassung"].ForeColor = SystemColors.ControlText;
            return;
        }

        Set("Kabelkennung", r.CableId);
        Set("Testzusammenfassung", r.ResultText);
        _detailValues["Testzusammenfassung"].ForeColor = r.Result switch
        {
            TestResult.Pass => Color.ForestGreen,
            TestResult.Fail => Color.Firebrick,
            _ => Color.DimGray
        };
        Set("Datum/Uhrzeit", r.TimestampLocal == DateTime.MinValue
            ? null : r.TimestampLocal.ToString("dd-MM-yyyy HH:mm:ss"));
        Set("Grenze", r.Standard);
        Set("Länge", r.LengthM.ToString("0.0", CultureInfo.CurrentCulture) + " m");
        Set("NVP", r.Nvp > 0 ? $"{(r.Nvp <= 1 ? r.Nvp * 100 : r.Nvp):0}%" : null);
        Set("Laufzeit", r.OverallDelayNs > 0
            ? r.OverallDelayNs.ToString("0.0", CultureInfo.CurrentCulture) + " ns" : null);
        Set("Temperatur", r.TemperatureC.HasValue
            ? r.TemperatureC.Value.ToString("0.0", CultureInfo.CurrentCulture) + " °C" : null);
        Set("Schirmungstest", r.ShieldTest);
        Set("Crossovers erlaubt", r.CrossoversAllowed);
        Set("Pinbelegung", r.Pinout);
        Set("Gerät", r.DeviceName);
        Set("Seriennummer", r.SerialNumber);
        Set("Software-Version", r.SwVersion);
        Set("Kalibrierdatum", r.CalibrationDate?.ToString("dd-MM-yyyy"));
        Set("Grenzwert-Version", r.TestLimitVersion);
        Set("Projekt", OrNotSet(r.Project));
        Set("Ort", OrNotSet(r.Site));
        Set("Gebäude", OrNotSet(r.Building));
        Set("Stockwerk", OrNotSet(r.Floor));
        Set("Raum", OrNotSet(r.Room));
        Set("Rack", OrNotSet(r.Rack));
        Set("Patch", OrNotSet(r.Patch));
    }

    private static string OrNotSet(string? value) => string.IsNullOrWhiteSpace(value) ? "Nicht gesetzt" : value;

    private void ShowWiremap()
    {
        var old = _picWiremap.Image;
        _picWiremap.Image = null;
        old?.Dispose();

        if (_current is null || string.IsNullOrWhiteSpace(_current.WiremapSvg))
        {
            _lblWiremap.Text = "Belegungsplan: –";
            _lblWiremap.ForeColor = SystemColors.GrayText;
            return;
        }

        // Render at twice the control width so the zoomed picture stays sharp.
        int width = Math.Max(300, _picWiremap.ClientSize.Width) * 2;
        _picWiremap.Image = SvgRenderer.TryRenderToBitmap(_current.WiremapSvg, width);

        bool pass = _current.WiremapPassed;
        _lblWiremap.Text =
            $"Belegungsplan ({_current.Pinout ?? "T568A"}): {(pass ? "ERFOLGREICH" : "FEHLGESCHLAGEN")}" +
            $"    Remote-ID: {_current.RemoteIdText ?? "-"}";
        _lblWiremap.ForeColor = pass ? Color.ForestGreen : Color.Firebrick;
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
        _hint.Invalidate();   // arrow direction depends on the active tab
        int idx = _tabs.SelectedIndex;
        if (_current is null || idx < 0 || idx >= TabKinds.Length || !_tabAvailable[idx])
        {
            _plot.Plot.Clear();
            _plot.Plot.Title("");
            _plot.Refresh();
            return;
        }
        PlotBuilder.Configure(_plot.Plot, _current, TabKinds[idx]);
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
            PdfReportBuilder.Build(new[] { _current! }, dlg.FileName, _settings.ReportTitle, false, SourceName(),
                _settings.CurvesOnTwoPages);
            Done(dlg.FileName);
        });
    }

    private void ExportPdfAll()
    {
        if (_records.Count == 0) return;
        bool split = _settings.SplitPdfPerTest;
        using var dlg = new SaveFileDialog
        {
            Filter = "PDF (*.pdf)|*.pdf",
            FileName = "LinkIQ-Report.pdf",
            // When splitting, the chosen name is only the stem of the numbered files,
            // so the dialog's own overwrite question would ask about the wrong file.
            OverwritePrompt = !split,
            Title = split ? "Basisname für die nummerierten PDF-Dateien" : "PDF speichern"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        if (split)
        {
            ExportPdfSplit(dlg.FileName);
            return;
        }

        Guard(() =>
        {
            PdfReportBuilder.Build(_records, dlg.FileName, _settings.ReportTitle,
                _settings.IncludeOverviewPages, SourceName(), _settings.CurvesOnTwoPages);
            Done(dlg.FileName);
        });
    }

    /// <summary>
    /// One PDF per test, in the order of the list: "&lt;chosen name&gt;-001.pdf", "-002.pdf", …
    /// Each file holds that one test only (no overview or statistics page).
    /// </summary>
    private void ExportPdfSplit(string chosenPath)
    {
        string dir = Path.GetDirectoryName(chosenPath) ?? "";
        string stem = Path.GetFileNameWithoutExtension(chosenPath);
        int digits = Math.Max(3, _records.Count.ToString().Length);

        var targets = new List<string>();
        for (int i = 0; i < _records.Count; i++)
            targets.Add(Path.Combine(dir, stem + "-" + (i + 1).ToString().PadLeft(digits, '0') + ".pdf"));

        int existing = targets.Count(t => File.Exists(t));
        if (existing > 0 &&
            MessageBox.Show(this,
                $"{existing} der {targets.Count} Zieldateien sind bereits vorhanden.\n\nÜberschreiben?",
                "Dateien vorhanden", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        Guard(() =>
        {
            for (int i = 0; i < _records.Count; i++)
                PdfReportBuilder.Build(new[] { _records[i] }, targets[i], _settings.ReportTitle, false, SourceName(),
                    _settings.CurvesOnTwoPages);

            _statusLabel.Text = $"{targets.Count} PDF-Dateien gespeichert in {dir}";
            string range = targets.Count == 1
                ? Path.GetFileName(targets[0])
                : Path.GetFileName(targets[0]) + " … " + Path.GetFileName(targets[targets.Count - 1]);
            if (MessageBox.Show(this,
                    $"{targets.Count} PDF-Dateien gespeichert:\n{range}\n\nin {dir}\n\nOrdner öffnen?",
                    "Fertig", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir) { UseShellExecute = true }); }
                catch { /* ignore */ }
            }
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
}
