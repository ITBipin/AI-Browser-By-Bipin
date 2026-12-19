<#
.SYNOPSIS
    Installs AI Browser By Bipin for the current Windows user (no admin required).
.DESCRIPTION
    Checks WebView2 Runtime prerequisites, copies published release files to
    %LocalAppData%\Programs\AIBrowserByBipin, and creates Desktop & Start Menu shortcuts.
    Does NOT install Ollama or alter Windows system settings silently.
#>
param(
    [string]$SourceDir = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($SourceDir)) {
    $SourceDir = Join-Path $root 'artifacts\publish\win-x64'
}

$exeSource = Join-Path $SourceDir 'AIBrowser.exe'
if (-not (Test-Path $exeSource)) {
    Write-Host "Published executable not found at $exeSource. Run .\scripts\publish.ps1 first." -ForegroundColor Red
    exit 1
}

# Prerequisite check: WebView2 Runtime
$wvPaths = @(
    'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
    'HKCU:\Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
    'HKLM:\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
)
$wvOk = $false
foreach ($p in $wvPaths) {
    if (Test-Path $p) {
        if ((Get-ItemProperty $p -ErrorAction SilentlyContinue).pv) { $wvOk = $true; break }
    }
}
if (-not $wvOk) {
    Write-Host '[WARNING] Microsoft Edge WebView2 Runtime was not detected.' -ForegroundColor Yellow
    Write-Host '          Install Evergreen Runtime from https://developer.microsoft.com/en-us/microsoft-edge/webview2/' -ForegroundColor Yellow
}

$installDir = Join-Path $env:LocalAppData 'Programs\AIBrowserByBipin'
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
Copy-Item -Path (Join-Path $SourceDir '*') -Destination $installDir -Recurse -Force

$exePath = Join-Path $installDir 'AIBrowser.exe'
$wsh = New-Object -ComObject WScript.Shell

# Desktop shortcut
$desktopLnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'AI Browser By Bipin.lnk'
$sc1 = $wsh.CreateShortcut($desktopLnk)
$sc1.TargetPath = $exePath
$sc1.WorkingDirectory = $installDir
$sc1.Description = 'AI Browser By Bipin'
$sc1.IconLocation = "$exePath,0"
$sc1.Save()

# Start Menu shortcut
$startMenuDir = Join-Path ([Environment]::GetFolderPath('Programs')) 'AI Browser By Bipin'
New-Item -ItemType Directory -Force -Path $startMenuDir | Out-Null
$startLnk = Join-Path $startMenuDir 'AI Browser By Bipin.lnk'
$sc2 = $wsh.CreateShortcut($startLnk)
$sc2.TargetPath = $exePath
$sc2.WorkingDirectory = $installDir
$sc2.Description = 'AI Browser By Bipin'
$sc2.IconLocation = "$exePath,0"
$sc2.Save()

Write-Host "Installed AI Browser By Bipin to: $installDir" -ForegroundColor Green
Write-Host "Created Desktop & Start Menu shortcuts." -ForegroundColor Green
