param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
Write-Host "=== Building AI Browser By Bipin ($Configuration) ===" -ForegroundColor Cyan
dotnet build AIBrowser.sln -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Retrying build with restore...' -ForegroundColor Yellow
    dotnet build AIBrowser.sln -c $Configuration
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
Write-Host 'Build succeeded.' -ForegroundColor Green
