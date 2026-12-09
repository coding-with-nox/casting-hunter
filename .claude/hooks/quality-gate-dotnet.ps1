# Quality gate backend/test: build + test della solution .NET.
$ErrorActionPreference = 'Continue'
if ($env:CLAUDE_PROJECT_DIR) { Set-Location $env:CLAUDE_PROJECT_DIR }
$build = & dotnet build CastingRadar.slnx 2>&1
if ($LASTEXITCODE -ne 0) {
  [Console]::Error.WriteLine("BUILD FALLITA. Correggi prima di dichiararti finito:`n$($build -join "`n")")
  exit 2
}
$test = & dotnet test CastingRadar.slnx --no-build 2>&1
if ($LASTEXITCODE -ne 0) {
  [Console]::Error.WriteLine("TEST FALLITI. Correggi prima di dichiararti finito:`n$($test -join "`n")")
  exit 2
}
exit 0
