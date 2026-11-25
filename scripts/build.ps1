param([switch]$SkipTests)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$taskDotnet = & (Join-Path $PSScriptRoot 'bootstrap.ps1')
if (-not $SkipTests) {
    & (Join-Path $PSScriptRoot 'test.ps1')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$taskProject=Join-Path $taskRoot 'src/ZoomAnywhere/ZoomAnywhere.csproj'
$taskVersion=([xml](Get-Content -LiteralPath $taskProject -Raw)).Project.PropertyGroup.Version
$taskOutput = Join-Path $taskRoot ('artifacts/ZoomAnywhere-'+$taskVersion+'-win-x64')
& $taskDotnet publish (Join-Path $taskRoot 'src/ZoomAnywhere/ZoomAnywhere.csproj') -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o $taskOutput --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Copy-Item -LiteralPath (Join-Path $taskRoot 'README.md') -Destination $taskOutput -Force
$taskZip = Join-Path $taskRoot ('artifacts/ZoomAnywhere-'+$taskVersion+'-win-x64.zip')
Compress-Archive -LiteralPath $taskOutput -DestinationPath $taskZip -Force
$taskHash = (Get-FileHash -LiteralPath $taskZip -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath ($taskZip + '.sha256') -Value ($taskHash + '  ' + (Split-Path -Leaf $taskZip)) -Encoding ascii
Write-Host ('Portable app: ' + (Join-Path $taskOutput 'ZoomAnywhere.exe'))
Write-Host ('Release ZIP: ' + $taskZip)
