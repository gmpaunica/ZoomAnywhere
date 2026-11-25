param([switch]$Native)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$taskDotnet = & (Join-Path $PSScriptRoot 'bootstrap.ps1')
& $taskDotnet run --project (Join-Path $taskRoot 'tests/ZoomAnywhere.Tests') -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if ($Native) {
    $taskReport = Join-Path $taskRoot 'artifacts/native-probe.txt'
    New-Item -ItemType Directory -Force -Path (Split-Path $taskReport) | Out-Null
    & $taskDotnet run --project (Join-Path $taskRoot 'src/ZoomAnywhere') -c Release -- --native-probe $taskReport
    $taskExit = $LASTEXITCODE
    Get-Content -LiteralPath $taskReport
    if ($taskExit -ne 0) { exit $taskExit }
}
