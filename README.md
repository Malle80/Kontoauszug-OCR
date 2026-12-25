# Kontoauszug OCR

Windows-Desktop-Anwendung zur Erkennung von Buchungen aus PDF-Kontoauszügen und Bildern.

## Voraussetzungen
- Visual Studio 2022 oder neuer
- Workload **.NET-Desktopentwicklung**
- .NET 8 SDK

## Start
1. Repository klonen oder in Visual Studio über **Git > Repository klonen** öffnen.
2. `KontoauszugOCR.sln` öffnen.
3. Im Repository-Ordner ein PowerShell-Fenster öffnen und einmalig den Download der deutschen OCR-Sprachdatei starten:

   ```powershell
   .\scripts\Download-TesseractLanguage.ps1
   ```

   Falls Windows die Skriptausführung für diese Sitzung blockiert, verwende:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\Download-TesseractLanguage.ps1
   ```

4. In Visual Studio NuGet-Pakete wiederherstellen.
5. Projekt `KontoauszugOCR` als Startprojekt auswählen und mit F5 starten.

Das Skript lädt `deu.traineddata` von der offiziellen Tesseract-Projektseite herunter und speichert sie automatisch im richtigen Ordner. Bereits vorhandene Dateien werden nicht überschrieben. Mit `-Force` kann der Download erzwungen werden.

## Aktueller Stand
Dies ist ein Projektgrundstock mit WPF-Oberfläche, Dateiauswahl, PDF-Seitenimport (PDFium) und OCR-Vorbereitung. Die Erkennung von Buchungszeilen aus unterschiedlichen Banklayouts sowie ein DATEV-EXTF-Export sind als nächste Ausbaustufen vorgesehen.

## Datenschutz
Kontoauszüge enthalten sensible Finanzdaten. Die Verarbeitung erfolgt lokal auf dem Rechner. Vor einem DATEV-Import müssen erkannte Buchungen geprüft werden.

## Lizenz
Private Nutzung. Eine Weiterverteilung ist ohne Zustimmung nicht vorgesehen.
