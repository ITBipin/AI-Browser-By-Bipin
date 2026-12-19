<#
.SYNOPSIS
    Direct launcher for AI Browser By Bipin.
.DESCRIPTION
    Launches the compiled/published AI Browser executable directly without opening
    an IDE or running dotnet build every time. Automatically publishes once if
    no built executable exists yet.
.PARAMETER Private
    Open directly in a Private Browsing window.
.PARAMETER Rebuild
    Force a fresh self-contained Release publish before launching.
#>
param(
    [switch]$Private,
    [switch]$Rebuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$publishExe = Join-Path $root 'artifacts\publish\win-x64\AIBrowser.exe'
$installedExe = Join-Path $env:LocalAppData 'Programs\AIBrowserByBipin\AIBrowser.exe'
$releaseExe = Join-Path $root 'src\AIBrowser.App\bin\Release\net10.0-windows\AIBrowser.exe'

$targetExe = $null

if ($Rebuild) {
    Write-Host 'Rebuilding & publishing AI Browser By Bipin...' -ForegroundColor Cyan
    & (Join-Path $PSScriptRoot 'publish.ps1')
    $targetExe = $publishExe
}
elseif (Test-Path $publishExe) {
    $targetExe = $publishExe
}
elseif (Test-Path $installedExe) {
    $targetExe = $installedExe
}
elseif (Test-Path $releaseExe) {
    $targetExe = $releaseExe
}
else {
    Write-Host 'No built executable found yet. Publishing AI Browser By Bipin (one-time)...' -ForegroundColor Yellow
    & (Join-Path $PSScriptRoot 'publish.ps1')
    $targetExe = $publishExe
}

$argList = @()
if ($Private) { $argList += '--private' }

Write-Host "Launching AI Browser By Bipin from: $targetExe" -ForegroundColor Green
if ($argList.Count -gt 0) {
    Start-Process -FilePath $targetExe -ArgumentList $argList -WorkingDirectory (Split-Path -Parent $targetExe)
}
else {
    Start-Process -FilePath $targetExe -WorkingDirectory (Split-Path -Parent $targetExe)
}
