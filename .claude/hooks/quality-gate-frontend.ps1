# Quality gate frontend: build (tsc + vite) + lint nel client React.
$ErrorActionPreference = 'Continue'
if ($env:CLAUDE_PROJECT_DIR) { Set-Location $env:CLAUDE_PROJECT_DIR }
Set-Location frontend
$build = & npm run build 2>&1
if ($LASTEXITCODE -ne 0) {
  [Console]::Error.WriteLine("BUILD FRONTEND FALLITA. Correggi prima di dichiararti finito:`n$($build -join "`n")")
  exit 2
}
$lint = & npm run lint 2>&1
if ($LASTEXITCODE -ne 0) {
  [Console]::Error.WriteLine("LINT FALLITO. Correggi prima di dichiararti finito:`n$($lint -join "`n")")
  exit 2
}
exit 0
