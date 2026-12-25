$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectDir = Join-Path $repoRoot "src\KontoauszugOCR"
$download = Join-Path $env:TEMP "tesseract-5.2.0.nupkg"
$extract = Join-Path $env:TEMP "tesseract-5.2.0-extracted"
$target = Join-Path $projectDir "x64"
$url = "https://api.nuget.org/v3-flatcontainer/tesseract/5.2.0/tesseract.5.2.0.nupkg"

try {
    Write-Host "Lade das offizielle Tesseract-NuGet-Paket 5.2.0 ..."
    Invoke-WebRequest -Uri $url -OutFile $download

    if (Test-Path $extract) { Remove-Item $extract -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $extract | Out-Null
    Expand-Archive -Path $download -DestinationPath $extract -Force

    $names = @("leptonica-1.82.0.dll", "tesseract50.dll")
    New-Item -ItemType Directory -Force -Path $target | Out-Null

    foreach ($name in $names) {
        $found = Get-ChildItem -Path $extract -Filter $name -File -Recurse | Select-Object -First 1
        if (-not $found) {
            throw "Die Datei '$name' wurde im NuGet-Paket nicht gefunden."
        }
        Copy-Item -Path $found.FullName -Destination (Join-Path $target $name) -Force
        Write-Host "Kopiert: $name"
    }

    Write-Host ""
    Write-Host "Native x64-Bibliotheken wurden abgelegt unter:"
    Write-Host $target
    Write-Host "Jetzt in Visual Studio: Git > Pull, danach Projektmappe neu erstellen."
}
catch {
    Write-Error "Einrichten der Tesseract-Bibliotheken fehlgeschlagen: $_"
    exit 1
}
finally {
    if (Test-Path $download) { Remove-Item $download -Force }
    if (Test-Path $extract) { Remove-Item $extract -Recurse -Force }
}
