$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$taskRoot = Split-Path -Parent $PSScriptRoot
$taskSdkRoot = Join-Path $taskRoot '.tools/dotnet'
$taskDotnet = Join-Path $taskSdkRoot 'dotnet.exe'
if (-not (Test-Path -LiteralPath $taskDotnet)) {
    New-Item -ItemType Directory -Force -Path $taskSdkRoot | Out-Null
    $taskArchive = Join-Path $taskRoot '.tools/dotnet-sdk-10.0.404-win-x64.zip'
    $taskExpectedHash = '330ddd2665b43cd2e428216a0d8ea1ac7bb19b5434fdc530e62010dc3b52823a620bf95489d628e1ed6f5122401793ee4887cca4a019122361a1231497f632ee'
    if (-not (Test-Path -LiteralPath $taskArchive)) {
        Write-Host 'Downloading the official .NET 10.0.404 SDK into .tools...'
        Invoke-WebRequest -UseBasicParsing -Uri 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.404/dotnet-sdk-10.0.404-win-x64.zip' -OutFile $taskArchive
    }
    if ((Get-FileHash -LiteralPath $taskArchive -Algorithm SHA512).Hash -ne $taskExpectedHash) {
        throw 'SDK SHA-512 verification failed. Remove the downloaded archive before retrying.'
    }
    Expand-Archive -LiteralPath $taskArchive -DestinationPath $taskSdkRoot -Force
}
$env:DOTNET_ROOT = $taskSdkRoot
$env:DOTNET_CLI_HOME = Join-Path $taskRoot '.tools/dotnet-home'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_NOLOGO = '1'
return $taskDotnet
