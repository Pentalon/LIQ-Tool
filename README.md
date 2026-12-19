# LIQ-Tool

Liest die vollständigen Frequenz-Messkurven aus einer Fluke **LinkIQ** `.flw`-Datei
aus, die LinkWare PC selbst nur als Pass/Fail anzeigt, und gibt sie als **CSV**,
als **PDF im LinkWare-Stil** und als **Kurvenanzeige am Bildschirm** aus.

## Hintergrund

Eine `.flw`-Datei ist eine SQLite-Datenbank. Je Test liegt in
`RecordData.BinRec` ein unkomprimiertes JSON mit den rohen S-Parametern
(Real-/Imaginärteil) über Frequenz:

- Parameter: Insertion Loss (IL), Return Loss (RL), NEXT, je Paar/Paarkombination
- Frequenzachse: 1–420 MHz, 1-MHz-Schritte, ~420 Punkte je Parameter
- Umrechnung in dB: `Loss_dB = -20 · log10(√(r² + i²))`

Das LinkIQ überträgt diese Daten per USB (es meldet sich als *Fluke USBLAN
Adapter*, SSH/Dropbear); LinkWare reduziert sie im Bericht auf den grünen Haken.
Dieses Tool liest die `.flw` **direkt**, ohne Fluke-Software und ohne SSH zur
Laufzeit.

## Aufbau

| Projekt | Framework | Inhalt |
|---|---|---|
| `LiqTool.Core` | net8.0 | `.flw`-Reader (SQLite + JSON), dB-Umrechnung, Modelle, CSV-Export |
| `LiqTool.App`  | net8.0-windows | WinForms-GUI, Kurvenanzeige (ScottPlot), PDF-Report (PDFsharp) |

NuGet-Pakete (werden beim ersten Build automatisch geholt):

- `Microsoft.Data.Sqlite` 8.0.11
- `ScottPlot.WinForms` 5.0.47 (MIT)
- `PDFsharp` 6.1.1 (MIT)

## Version

Die Versionsnummer steht an einer Stelle: `Directory.Build.props`, Eintrag `<Version>` (Schema Haupt.Neben, z. B. `1.0`).
Das .NET-SDK hängt beim Bauen den Git-Commit an; das Programm zeigt beides als `1.0 (f2695c0)` im Fenstertitel,
unter `Hilfe` → `Info` und in der PDF-Fußzeile.

## Sprache / Language

Programm und Bericht gibt es auf Englisch (Standard) und Deutsch: `Tools` → `Settings…` bzw. `Extras` → `Einstellungen…`,
Auswahl `Language` / `Sprache`. Die Umstellung wirkt nach dem Neustart, den das Programm anbietet; die geöffnete Datei
wird dabei wieder geladen. Alle Texte stehen in `src/LiqTool.Core/Loc.cs` (Beschriftungen) bzw. als `Loc.T("deutsch", "english")`
an der Stelle der Verwendung.

## Eigene Angaben (Begleitdatei)

Kunde, Projekt, Ort, Gebäude, Stockwerk, Raum, Rack, Patch und eine Notiz lassen sich je Test eintragen:
`Bearbeiten` → `Projekt und Standort…` oder Doppelklick auf den Detailblock. Die `.flw`-Datei wird dabei nie verändert;
die Angaben stehen in einer Begleitdatei neben ihr, die wie die `.flw` heißt und zusätzlich auf `.liq` endet
(`test1.flw` → `test1.flw.liq`). Sie ist eine JSON-Textdatei, die Tests sind über ihre UUID zugeordnet:

```json
{
  "FormatVersion": 1,
  "Source": "test1.flw",
  "Tests": {
    "4f2f2385-d674-4fe7-911b-5e7c51d90bda": {
      "CableId": "10m Kabel gbit",
      "Customer": "Ordination Muster",
      "Site": "Henndorf",
      "Rack": "R1"
    }
  }
}
```

Ein Feld, das in der Begleitdatei fehlt, zeigt den Wert aus der `.flw`. Die Begleitdatei muss mit der `.flw` mitwandern.

## Build

1. `LIQ-Tool.sln` in **Visual Studio 2026 Community** öffnen.
2. NuGet-Pakete wiederherstellen (passiert automatisch).
3. Startprojekt = `LiqTool.App`, F5.

> Hinweis: Diese Lösung wurde auf Windows **nicht** vorkompiliert geliefert; der
> erste Build läuft bei dir. Die Kernlogik (SQLite-Lesen, JSON-Parsen,
> dB-Umrechnung) wurde gegen eine echte `test1.flw` mit 13 Datensätzen
> verifiziert. Sollten ScottPlot/PDFsharp-APIs in einer neueren Paketversion
> abweichen, sind die betroffenen Stellen `PlotBuilder.cs` und
> `PdfReportBuilder.cs`.

## Bedienung

- **Datei → Öffnen (.flw)**: lädt alle Tests, Liste links.
- Test auswählen → Kurven rechts, Parametergruppe (IL/RL/NEXT) über die Auswahlbox,
  Pass/Fail je Datenrate unten.
- **Export → CSV (aktueller Test)**: Frequenz + dB je Parameter, breit.
- **Export → CSV (Zusammenfassung)**: eine Zeile je Test mit Metadaten und Ergebnis.
- **Export → PDF (aktueller / alle)**: Report mit Kopf, Metadaten, Ergebnis je
  Datenrate und Kurvenbildern.

## Grenzen / offen

- **Keine IEEE-Margins.** Ausgegeben werden die gemessenen dB-Kurven und das
  Geräte-Urteil (Pass/Fail), nicht Wert/Margin gegen die 802.3-Grenzlinien wie
  beim DSX. Das wäre ein Ausbauschritt (Grenzmasken je Datenrate hinterlegen).
- **Kurze Patchkabel:** NEXT kann als Null gespeichert sein (unter Messschwelle);
  solche Kurven werden übersprungen.
- **Wiremap-Abbruch** (Shorts, Crossover): kein Frequenz-Sweep vorhanden, der
  Report zeigt dann nur Metadaten und das Urteil.
- **Seriennummer / SW-Version** stehen nicht im Datensatz-Blob und werden daher
  nicht ausgegeben.
