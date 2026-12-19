param(
    [string]$Runtime = 'win-x64',
    [switch]$SelfContained = $true,
    [string]$OutputDir = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $root 'artifacts\publish\win-x64'
}

Write-Host "=== Publishing AI Browser By Bipin ($Runtime, self-contained=$SelfContained) ===" -ForegroundColor Cyan
$scArg = if ($SelfContained) { 'true' } else { 'false' }
dotnet publish src/AIBrowser.App/AIBrowser.App.csproj `
    -c Release `
    -r $Runtime `
    --self-contained $scArg `
    -p:PublishSingleFile=false `
    -o $OutputDir

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Published successfully to: $OutputDir" -ForegroundColor Green
