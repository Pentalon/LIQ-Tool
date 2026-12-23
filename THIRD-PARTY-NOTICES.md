# Third-party notices

LIQ-Tool itself is licensed under the MIT License (see `LICENSE`).

The released `LIQ-Tool.exe` is a self-contained single file. Besides LIQ-Tool it contains the
components listed below, each under its own license. The list was taken from the files that are
actually bundled in the executable. The full license texts are available at the linked projects.

| Component | Used for | License | Project |
|---|---|---|---|
| ScottPlot, ScottPlot.WinForms 5.0.47 | charts | MIT | https://github.com/ScottPlot/ScottPlot |
| PDFsharp 6.1.1 | PDF generation | MIT | https://github.com/empira/PDFsharp |
| SVG.NET (Svg) 3.4.7 | rendering the wire map | MS-PL | https://github.com/svg-net/SVG |
| ExCSS | dependency of SVG.NET | MIT | https://github.com/TylerBrinks/ExCSS |
| Microsoft.Data.Sqlite 8.0.11 | reading the `.flw` file | MIT | https://github.com/dotnet/efcore |
| SQLitePCLRaw | SQLite access layer | Apache-2.0 | https://github.com/ericsink/SQLitePCL.raw |
| SQLite (`e_sqlite3`) | database engine | Public Domain | https://www.sqlite.org/copyright.html |
| SkiaSharp, SkiaSharp.Views, SkiaSharp.HarfBuzz, HarfBuzzSharp | drawing (via ScottPlot) | MIT | https://github.com/mono/SkiaSharp |
| Skia (`libSkiaSharp`) | native graphics library | BSD-3-Clause | https://skia.org |
| HarfBuzz (`libHarfBuzzSharp`) | native text shaping | MIT ("Old MIT") | https://github.com/harfbuzz/harfbuzz |
| OpenTK, OpenTK.GLControl | dependency of ScottPlot.WinForms | MIT | https://github.com/opentk/opentk |
| Microsoft.Extensions.* (Logging, DependencyInjection, Options, Primitives) | dependencies of PDFsharp | MIT | https://github.com/dotnet/runtime |
| .NET 8 runtime and Windows Desktop runtime (Windows Forms, WPF) | runtime, bundled | MIT | https://github.com/dotnet |

## Trademarks

Fluke, Fluke Networks, LinkIQ and LinkWare are trademarks of Fluke Corporation. LIQ-Tool is an
independent project. It is not a Fluke product and is not affiliated with, endorsed by or
supported by Fluke Corporation. The names are used only to say which files the program reads.
