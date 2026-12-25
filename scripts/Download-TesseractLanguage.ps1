param(
    [switch]$Force
)

$ErrorActionPreference = "Stop"

# Repository root is the parent folder of this script's directory.
$repoRoot = Split-Path -Parent $PSScriptRoot
$tessdataDir = Join-Path $repoRoot "src\KontoauszugOCR\tessdata"
$targetFile = Join-Path $tessdataDir "deu.traineddata"
$tempFile = Join-Path $env:TEMP "deu.traineddata.download"

$url = "https://github.com/tesseract-ocr/tessdata/raw/main/deu.traineddata"

New-Item -ItemType Directory -Force -Path $tessdataDir | Out-Null

if ((Test-Path $targetFile) -and -not $Force) {
    Write-Host "Die deutsche Sprachdatei ist bereits vorhanden:"
    Write-Host $targetFile
    Write-Host "Zum erneuten Herunterladen: .\scripts\Download-TesseractLanguage.ps1 -Force"
    exit 0
}

try {
    Write-Host "Lade die deutsche Tesseract-Sprachdatei herunter ..."
    Invoke-WebRequest -Uri $url -OutFile $tempFile

    $fileInfo = Get-Item $tempFile
    if ($fileInfo.Length -lt 1000000) {
        throw "Die heruntergeladene Datei ist unerwartet klein ($($fileInfo.Length) Bytes). Der Download wird nicht übernommen."
    }

    Move-Item -Path $tempFile -Destination $targetFile -Force
    Write-Host "Fertig. Sprachdatei gespeichert unter:"
    Write-Host $targetFile
    Write-Host ""
    Write-Host "Öffne jetzt KontoauszugOCR.sln in Visual Studio und wähle Erstellen > Projektmappe neu erstellen."
}
catch {
    if (Test-Path $tempFile) {
        Remove-Item $tempFile -Force
    }
    Write-Error "Download fehlgeschlagen: $_"
    exit 1
}
finally {
    if (Test-Path $tempFile) {
        Remove-Item $tempFile -Force
    }
}
