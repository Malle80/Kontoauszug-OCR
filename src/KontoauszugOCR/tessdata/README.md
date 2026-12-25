# Tesseract Sprachdaten

Die OCR-Sprachdateien werden nicht mit Git ausgeliefert. Lade die deutsche Sprachdatei herunter:

- [deu.traineddata – Deutsch (offizielles Tesseract-Projekt)](https://github.com/tesseract-ocr/tessdata/raw/main/deu.traineddata)

Speichere die heruntergeladene Datei exakt hier:

`src/KontoauszugOCR/tessdata/deu.traineddata`

Optional kannst du zusätzlich `eng.traineddata` für englische Texte ablegen.

Die Projektdatei kopiert alle `*.traineddata`-Dateien beim nächsten Build automatisch nach:

`bin/Debug/net8.0-windows/tessdata/`

Danach in Visual Studio **Erstellen > Projektmappe neu erstellen** wählen und die App erneut starten.
