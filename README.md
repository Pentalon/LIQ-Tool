# LIQ-Tool

**[⬇ Download the latest release (Windows .exe)](https://github.com/Pentalon/LIQ-Tool/releases/latest)**
&nbsp;·&nbsp; **[📄 Sample report (PDF)](docs/sample-report.pdf)**
&nbsp;·&nbsp; **[🖥 Screenshot](pics/LIQ-Tool%20V1.6%20Screen.jpg)**
&nbsp;·&nbsp; [Deutsche Beschreibung](#deutsch)

<a href="pics/LIQ-Tool%20V1.6%20Screen.jpg"><img src="pics/LIQ-Tool%20V1.6%20Screen.jpg" alt="LIQ-Tool main window: details of the selected test, wire map, list of tests, Insertion Loss curves and the result per data rate" width="900"></a>

*The program with a loaded result file: details, wire map and list of tests on the left, the curves and the result per data rate on the right. Click to enlarge.*

<a href="docs/sample-report.pdf"><img src="docs/sample-report.png" alt="Sample report: one test with wire map, lengths, the three diagrams and the data rates" width="440"></a>

*The report of one test, as LIQ-Tool creates it. Click the picture to open the [sample PDF](docs/sample-report.pdf).*

LIQ-Tool reads the result files (`.flw`) of the Fluke Networks **LinkIQ** cable tester and shows
what the standard report leaves out: the full frequency curves of every test. The tester measures
Insertion Loss, Return Loss and NEXT from 1 to 420 MHz, but the LinkWare PC report reduces this to
pass or fail. LIQ-Tool displays the curves, prints them in a one-page PDF report and exports them
as CSV.

> LIQ-Tool is an independent project. It is not a Fluke product and is not affiliated with,
> endorsed by or supported by Fluke Corporation. Fluke, LinkIQ and LinkWare are trademarks of
> Fluke Corporation.

## Download and start

1. Open the [latest release](https://github.com/Pentalon/LIQ-Tool/releases/latest) and download the ZIP file.
2. Unpack it and start `LIQ-Tool.exe`.

There is nothing to install: the program is a single file and brings its own .NET runtime.
It runs on Windows 10 and Windows 11.

**Windows warning.** The file is not code-signed. When you start a downloaded copy for the first
time, Windows may show "Windows protected your PC". Choose *More info* → *Run anyway* if you trust
the download.

**Checking the download (SHA-256).** GitHub shows a SHA-256 checksum next to every file of a
release. To compare it with your download, run this in PowerShell and compare the result with the
value on the release page:

```powershell
Get-FileHash .\LIQ-Tool.zip -Algorithm SHA256
```

A matching checksum tells you the file arrived unchanged.

## What it does

- Opens a `.flw` file exported from LinkWare PC and lists all tests in it.
- Shows Insertion Loss, Return Loss and NEXT of the selected test as curves over frequency, with
  markers at the signal bandwidth of each data rate (100M, 1G, 2.5G, 5G, 10G) and a hint whether
  higher or lower values are better.
- Shows the wire map as drawn by the tester, the length per pair, and pass/fail per data rate.
- **PDF report** in the layout of the LinkWare report, with the curves added. One page per test,
  or two pages with larger diagrams. All tests in one PDF, or one numbered file per test.
- **CSV export** of the curves of one test (frequency and dB per parameter) and a summary of all tests.
- Own entries per test (customer, project, site, building, floor, room, rack, patch, note), kept in
  a companion file. The `.flw` file is never changed.
- English and German, for the program and the report.

## Using it

| Menu | Function |
|---|---|
| `File` → `Open (.flw)…` | Load a result file. A `.flw` can also be dropped onto the `.exe`. |
| `Edit` → `Project and location…` | Own entries for the selected test (also by double-clicking the details block). |
| `Export` → `CSV — current test (curves)…` | Curves of the selected test. |
| `Export` → `CSV — summary of all tests…` | One line per test. |
| `Export` → `PDF — current test…` / `PDF — all tests…` | Report. |
| `Tools` → `Settings…` | Report heading, overview pages, one file per test, diagrams on two pages, open dialog at start, language. |
| `Help` → `About…` | Version and libraries. |

A change of language takes effect after the restart the program offers; the open file is loaded again.

### Own entries (companion file)

Entries made with `Edit` → `Project and location…` are stored next to the `.flw` in a file of the
same name with `.liq` added (`site.flw` → `site.flw.liq`). It is a JSON text file; tests are matched
by their UUID from the `.flw`:

```json
{
  "FormatVersion": 1,
  "Source": "site.flw",
  "Tests": {
    "00000000-0000-0000-0000-000000000000": {
      "CableId": "Panel A / Port 01",
      "Customer": "Example Customer",
      "Site": "Main office",
      "Rack": "R1"
    }
  }
}
```

A field missing here shows the value of the `.flw`. Keep the companion file together with the
`.flw`. LinkWare does not read it.

## Limits

- **No limit lines or margins.** The program shows the measured curves and the tester's own
  pass/fail verdict. It does not compare the curves with the limits of the standards.
- **Switch/PoE tests** are listed, but their details are not evaluated yet.
- **Tests that stop at the wire map** (shorts, crossed pairs) contain no frequency sweep; the
  report then shows the wire map and the verdict only.
- **Very short patch cables:** NEXT may be stored as zero (below the measuring threshold); such
  curves are left out.
- The marker frequencies are the signal bandwidths of the data rates, not the frequency up to which
  a standard specifies the cabling.

## For developers

A `.flw` file is an SQLite database. Table `Records` holds one row per test (cable ID, time, result,
project and location); table `RecordData` holds, per test, a JSON document with the raw data of the
tester, among them the complex S-parameters per frequency. They are converted with
`Loss_dB = -20 · log10(√(r² + i²))`.

| Project | Framework | Content |
|---|---|---|
| `LiqTool.Core` | net8.0 | `.flw` reader, conversion, models, CSV export, companion file, texts of both languages |
| `LiqTool.App` | net8.0-windows | Windows Forms program, charts (ScottPlot), PDF report (PDFsharp), wire map (SVG.NET) |

**Build:** open `LIQ-Tool.sln` in Visual Studio 2022 or newer (or use the .NET 8 SDK), set
`LiqTool.App` as startup project and run. NuGet packages are restored automatically.

**Version:** one place, `Directory.Build.props`, entry `<Version>`. The .NET SDK appends the Git
commit; the program shows both, e.g. `1.6 (ee63749)`.

**Texts:** labels are in `src/LiqTool.Core/Loc.cs`; sentences are written as
`Loc.T("deutsch", "english")` where they are used.

## License

LIQ-Tool is released under the [MIT License](LICENSE). The executable contains third-party
components under their own licenses, listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Made by Pentalon & Claude.

---

<a name="deutsch"></a>

# LIQ-Tool (Deutsch)

**[⬇ Aktuelle Version herunterladen (Windows .exe)](https://github.com/Pentalon/LIQ-Tool/releases/latest)**
&nbsp;·&nbsp; **[📄 Beispielbericht (PDF)](docs/sample-report.pdf)**
&nbsp;·&nbsp; **[🖥 Bildschirmfoto](pics/LIQ-Tool%20V1.6%20Screen.jpg)**

<a href="pics/LIQ-Tool%20V1.6%20Screen.jpg"><img src="pics/LIQ-Tool%20V1.6%20Screen.jpg" alt="Hauptfenster von LIQ-Tool: Details zum gewählten Test, Belegungsplan, Testliste, Kurven der Insertion Loss und das Ergebnis je Datenrate" width="900"></a>

*Das Programm mit geladener Ergebnisdatei (hier in englischer Sprache): links Details, Belegungsplan und Testliste, rechts die Kurven und das Ergebnis je Datenrate. Ein Klick vergrößert das Bild.*

<a href="docs/sample-report.pdf"><img src="docs/sample-report.png" alt="Beispielbericht: ein Test mit Belegungsplan, Längen, den drei Diagrammen und den Datenraten" width="440"></a>

*Der Bericht eines Tests, wie LIQ-Tool ihn erzeugt (hier in englischer Sprache). Ein Klick auf das Bild öffnet das [Beispiel-PDF](docs/sample-report.pdf).*

LIQ-Tool liest die Ergebnisdateien (`.flw`) des Kabeltesters Fluke Networks **LinkIQ** und zeigt,
was der Standardbericht weglässt: die vollständigen Frequenzkurven jedes Tests. Das Gerät misst
Insertion Loss, Return Loss und NEXT von 1 bis 420 MHz, der Bericht von LinkWare PC macht daraus
nur bestanden oder nicht bestanden. LIQ-Tool zeigt die Kurven an, druckt sie in einen einseitigen
PDF-Bericht und gibt sie als CSV aus.

> LIQ-Tool ist ein unabhängiges Projekt. Es ist kein Produkt von Fluke und steht in keiner
> Verbindung zur Fluke Corporation; es wird von ihr weder unterstützt noch empfohlen. Fluke,
> LinkIQ und LinkWare sind Marken der Fluke Corporation.

## Herunterladen und starten

1. Die [aktuelle Version](https://github.com/Pentalon/LIQ-Tool/releases/latest) öffnen und die ZIP-Datei laden.
2. Entpacken und `LIQ-Tool.exe` starten.

Eine Installation ist nicht nötig: Das Programm ist eine einzelne Datei und bringt die
.NET-Laufzeit mit. Es läuft unter Windows 10 und Windows 11.

**Windows-Warnung.** Die Datei ist nicht signiert. Beim ersten Start einer heruntergeladenen Kopie
kann Windows „Der Computer wurde durch Windows geschützt" anzeigen. Mit *Weitere Informationen* →
*Trotzdem ausführen* startet das Programm, wenn du dem Download vertraust.

**Download prüfen (SHA-256).** GitHub zeigt neben jeder Datei einer Version eine
SHA-256-Prüfsumme. Zum Vergleich mit der geladenen Datei in PowerShell ausführen und das Ergebnis
mit dem Wert auf der Versionsseite vergleichen:

```powershell
Get-FileHash .\LIQ-Tool.zip -Algorithm SHA256
```

Stimmt die Prüfsumme überein, ist die Datei unverändert angekommen.

## Funktionen

- Öffnet eine aus LinkWare PC exportierte `.flw`-Datei und listet alle Tests darin auf.
- Zeigt Insertion Loss, Return Loss und NEXT des gewählten Tests als Kurven über der Frequenz, mit
  Marken bei der Signalbandbreite jeder Datenrate (100M, 1G, 2.5G, 5G, 10G) und dem Hinweis, ob
  hohe oder niedrige Werte besser sind.
- Zeigt den Belegungsplan, wie ihn das Gerät zeichnet, die Länge je Paar und das Ergebnis je Datenrate.
- **PDF-Bericht** im Aufbau des LinkWare-Berichts, ergänzt um die Kurven. Eine Seite je Test oder
  zwei Seiten mit größeren Diagrammen. Alle Tests in einem PDF oder je Test eine nummerierte Datei.
- **CSV-Export** der Kurven eines Tests (Frequenz und dB je Parameter) und eine Zusammenfassung aller Tests.
- Eigene Angaben je Test (Kunde, Projekt, Ort, Gebäude, Stockwerk, Raum, Rack, Patch, Notiz) in
  einer Begleitdatei. Die `.flw`-Datei wird nie verändert.
- Englisch und Deutsch, für Programm und Bericht.

## Bedienung

Das Programm startet auf Englisch. Auf Deutsch stellt man es unter `Tools` → `Settings…` →
`Language` um; die Umstellung wirkt nach dem Neustart, den das Programm anbietet.

| Menü | Funktion |
|---|---|
| `Datei` → `Öffnen (.flw)…` | Ergebnisdatei laden. Eine `.flw` lässt sich auch auf die `.exe` ziehen. |
| `Bearbeiten` → `Projekt und Standort…` | Eigene Angaben zum gewählten Test (auch per Doppelklick auf den Detailblock). |
| `Export` → `CSV — aktueller Test (Kurven)…` | Kurven des gewählten Tests. |
| `Export` → `CSV — Zusammenfassung aller Tests…` | Eine Zeile je Test. |
| `Export` → `PDF — aktueller Test…` / `PDF — alle Tests…` | Bericht. |
| `Extras` → `Einstellungen…` | Berichtsüberschrift, Übersichtsseiten, je Test eine Datei, Diagramme auf zwei Seiten, Öffnen-Dialog beim Start, Sprache. |
| `Hilfe` → `Info…` | Version und Bibliotheken. |

### Eigene Angaben (Begleitdatei)

Was unter `Bearbeiten` → `Projekt und Standort…` eingetragen wird, steht neben der `.flw` in einer
Datei gleichen Namens mit dem Zusatz `.liq` (`objekt.flw` → `objekt.flw.liq`). Sie ist eine
JSON-Textdatei; die Tests sind über ihre UUID aus der `.flw` zugeordnet. Ein Beispiel steht im
englischen Teil.

Ein Feld, das dort fehlt, zeigt den Wert aus der `.flw`. Die Begleitdatei muss bei der `.flw`
bleiben. LinkWare liest sie nicht.

## Grenzen

- **Keine Grenzlinien, keine Reserve.** Das Programm zeigt die gemessenen Kurven und das Urteil
  des Geräts. Es vergleicht die Kurven nicht mit den Grenzwerten der Normen.
- **Switch/PoE-Tests** werden aufgelistet, ihre Einzelheiten aber noch nicht ausgewertet.
- **Tests, die beim Belegungsplan abbrechen** (Kurzschluss, vertauschte Paare), enthalten keine
  Frequenzmessung; der Bericht zeigt dann nur Belegungsplan und Urteil.
- **Sehr kurze Patchkabel:** NEXT kann als null gespeichert sein (unter der Messschwelle); solche
  Kurven entfallen.
- Die Marken stehen bei der Signalbandbreite der Datenraten, nicht bei der Frequenz, bis zu der
  eine Norm die Verkabelung spezifiziert.

## Für Entwickler

Eine `.flw`-Datei ist eine SQLite-Datenbank. Die Tabelle `Records` enthält je Test eine Zeile
(Kabelkennung, Zeit, Ergebnis, Projekt und Standort), die Tabelle `RecordData` je Test ein
JSON-Dokument mit den Rohdaten des Geräts, darunter die komplexen S-Parameter je Frequenz.
Umgerechnet wird mit `Loss_dB = -20 · log10(√(r² + i²))`.

| Projekt | Framework | Inhalt |
|---|---|---|
| `LiqTool.Core` | net8.0 | `.flw`-Leser, Umrechnung, Modelle, CSV-Export, Begleitdatei, Texte beider Sprachen |
| `LiqTool.App` | net8.0-windows | Windows-Forms-Programm, Diagramme (ScottPlot), PDF-Bericht (PDFsharp), Belegungsplan (SVG.NET) |

**Bauen:** `LIQ-Tool.sln` in Visual Studio 2022 oder neuer öffnen (oder das .NET-8-SDK verwenden),
`LiqTool.App` als Startprojekt setzen und starten. Die NuGet-Pakete werden automatisch geholt.

**Version:** eine Stelle, `Directory.Build.props`, Eintrag `<Version>`. Das .NET-SDK hängt den
Git-Commit an; das Programm zeigt beides, z. B. `1.6 (ee63749)`.

**Texte:** Beschriftungen stehen in `src/LiqTool.Core/Loc.cs`; Sätze stehen als
`Loc.T("deutsch", "english")` an der Stelle der Verwendung.

## Lizenz

LIQ-Tool steht unter der [MIT-Lizenz](LICENSE). Die EXE enthält Bibliotheken Dritter unter deren
eigenen Lizenzen, aufgelistet in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Erstellt von Pentalon & Claude.
