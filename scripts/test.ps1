param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
Write-Host "=== Testing AI Browser By Bipin ($Configuration) ===" -ForegroundColor Cyan
dotnet test AIBrowser.sln -c $Configuration --verbosity normal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host 'All tests passed.' -ForegroundColor Green
