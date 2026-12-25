# Tesseract Sprachdaten

Die OCR-Sprachdateien werden nicht mit Git ausgeliefert.

## Deutsche Sprachdatei automatisch herunterladen

Im Hauptordner des Repositorys PowerShell öffnen und ausführen:

```powershell
.\scripts\Download-TesseractLanguage.ps1
```

Das Skript lädt `deu.traineddata` von der offiziellen Tesseract-Projektseite herunter und legt sie hier ab:

`src/KontoauszugOCR/tessdata/deu.traineddata`

Bereits vorhandene Dateien bleiben unverändert. Für einen erneuten Download:

```powershell
.\scripts\Download-TesseractLanguage.ps1 -Force
```

Optional kann zusätzlich `eng.traineddata` für englische Texte abgelegt werden.

Die Projektdatei kopiert alle `*.traineddata`-Dateien beim nächsten Build automatisch nach:

`bin/Debug/net8.0-windows/tessdata/`

Danach in Visual Studio **Erstellen > Projektmappe neu erstellen** wählen und die App erneut starten.
