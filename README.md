# Kontoauszug OCR

Windows-Desktop-Anwendung zur Erkennung von Buchungen aus PDF-Kontoauszügen und Bildern.

## Voraussetzungen
- Visual Studio 2022 oder neuer
- Workload **.NET-Desktopentwicklung**
- .NET 8 SDK

## Start
1. Repository klonen oder in Visual Studio über **Git > Repository klonen** öffnen.
2. `KontoauszugOCR.sln` öffnen.
3. NuGet-Pakete wiederherstellen.
4. Projekt `KontoauszugOCR` als Startprojekt auswählen und mit F5 starten.

## Aktueller Stand
Dies ist ein lauffähiger Projektgrundstock mit WPF-Oberfläche, Dateiauswahl, PDF-Seitenimport (PDFium) und OCR-Vorbereitung. Die Erkennung von Buchungszeilen aus unterschiedlichen Banklayouts sowie ein DATEV-EXTF-Export sind als nächste Ausbaustufen vorgesehen.

## Datenschutz
Kontoauszüge enthalten sensible Finanzdaten. Die Verarbeitung erfolgt lokal auf dem Rechner. Vor einem DATEV-Import müssen erkannte Buchungen geprüft werden.

## Lizenz
Private Nutzung. Eine Weiterverteilung ist ohne Zustimmung nicht vorgesehen.
