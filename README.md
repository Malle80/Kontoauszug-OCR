# Kontoauszug OCR

Windows-Desktop-Anwendung zur Erkennung von Buchungen aus PDF-Kontoauszügen und Bildern.

## Voraussetzungen
- Visual Studio 2022 oder neuer
- Workload **.NET-Desktopentwicklung**
- .NET 8 SDK
- Microsoft Visual C++ Redistributable 2015–2022 (x64)

## Einrichtung und Start
1. Repository klonen oder in Visual Studio über **Git > Repository klonen** öffnen.
2. `KontoauszugOCR.sln` öffnen.
3. Im Repository-Hauptordner PowerShell öffnen und beide Einrichtungsskripte ausführen:

   ```powershell
   .\scripts\Download-TesseractLanguage.ps1
   .\scripts\Download-TesseractNative.ps1
   ```

   Falls die Skriptausführung blockiert wird:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\Download-TesseractLanguage.ps1
   powershell -ExecutionPolicy Bypass -File .\scripts\Download-TesseractNative.ps1
   ```

4. In Visual Studio NuGet-Pakete wiederherstellen.
5. **Erstellen > Projektmappe neu erstellen** wählen.
6. Projekt `KontoauszugOCR` als Startprojekt auswählen und mit F5 starten.

Das Sprachdaten-Skript lädt `deu.traineddata` herunter. Das Native-Skript extrahiert die benötigten x64-DLLs aus dem offiziellen Tesseract-NuGet-Paket 5.2.0 in den Projektordner. Die Projektdatei kopiert Sprachdaten und DLLs beim Build in den Ausgabeordner.

## Aktueller Stand
Dies ist ein Projektgrundstock mit WPF-Oberfläche, Dateiauswahl, PDF-Seitenimport (PDFium) und OCR-Vorbereitung. Die Erkennung von Buchungszeilen aus unterschiedlichen Banklayouts sowie ein DATEV-EXTF-Export sind als nächste Ausbaustufen vorgesehen.

## Datenschutz
Kontoauszüge enthalten sensible Finanzdaten. Die Verarbeitung erfolgt lokal auf dem Rechner. Vor einem DATEV-Import müssen erkannte Buchungen geprüft werden.

## Lizenz
Private Nutzung. Eine Weiterverteilung ist ohne Zustimmung nicht vorgesehen.
