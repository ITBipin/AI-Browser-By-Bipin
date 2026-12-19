$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
Write-Host '=== AI Browser By Bipin — Setup ===' -ForegroundColor Cyan
& "$PSScriptRoot\verify-environment.ps1"
Write-Host 'Restoring NuGet packages...' -ForegroundColor Cyan
dotnet restore AIBrowser.sln
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host 'Setup complete.' -ForegroundColor Green
