param(
    [switch]$Build,
    [switch]$Logs,
    [switch]$Stop
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$ComposeFile = Join-Path $ProjectRoot "docker-compose.debug.yml"

if (-not (Test-Path $ComposeFile)) {
    throw "File docker-compose.debug.yml non trovato in $ProjectRoot"
}

Set-Location $ProjectRoot

if ($Stop) {
    docker compose -f $ComposeFile down
    exit $LASTEXITCODE
}

$composeArgs = @("compose", "-f", $ComposeFile, "up", "-d")
if ($Build) {
    $composeArgs += "--build"
}

docker @composeArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host ""
Write-Host "CastingRadar avviato."
Write-Host "API:     http://localhost:5050"
Write-Host "Adminer: http://localhost:8090"
Write-Host "DB:      localhost:5432"
Write-Host ""
Write-Host "Comandi utili:"
Write-Host "  .\startup.ps1 -Build   Avvia ricostruendo le immagini"
Write-Host "  .\startup.ps1 -Logs    Avvia e segue i log"
Write-Host "  .\startup.ps1 -Stop    Ferma lo stack"

if ($Logs) {
    docker compose -f $ComposeFile logs -f
}
