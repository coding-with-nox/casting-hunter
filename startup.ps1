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
    # Termina il processo npm run dev se attivo
    Get-Process -Name "node" -ErrorAction SilentlyContinue | Where-Object {
        $_.MainWindowTitle -eq "" -and $_.CommandLine -like "*vite*"
    } | Stop-Process -Force -ErrorAction SilentlyContinue
    exit $LASTEXITCODE
}

$running = docker compose -f $ComposeFile ps -q 2>$null
if ($running) {
    Write-Host "Stack attivo - eseguo down..."
    docker compose -f $ComposeFile down
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$composeArgs = @("compose", "-f", $ComposeFile, "up", "-d")
if ($Build) {
    $composeArgs += "--build"
}

docker @composeArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Attendo API su http://localhost:5050/health..."
$maxWait = 120
$elapsed = 0
while ($elapsed -lt $maxWait) {
    try {
        $r = Invoke-WebRequest -Uri "http://localhost:5050/health" -TimeoutSec 2 -UseBasicParsing -ErrorAction Stop
        if ($r.StatusCode -eq 200) { Write-Host "API pronta."; break }
    } catch {}
    Start-Sleep -Seconds 3
    $elapsed += 3
    Write-Host "  ...attendo ($elapsed/$maxWait s)"
}
if ($elapsed -ge $maxWait) { Write-Warning "API non risponde dopo $maxWait s, avvio frontend comunque." }

$FrontendDir = Join-Path $ProjectRoot "frontend"
Write-Host "Avvio frontend (npm run dev)..."
Start-Process -FilePath "cmd.exe" -ArgumentList "/c cd `"$FrontendDir`" && npm run dev" -WindowStyle Normal

Write-Host ""
Write-Host "CastingRadar avviato."
Write-Host "API:     http://localhost:5050"
Write-Host "Frontend: http://localhost:5173"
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
