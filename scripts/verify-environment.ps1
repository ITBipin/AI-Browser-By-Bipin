$ErrorActionPreference = 'Stop'
Write-Host '=== AI Browser By Bipin — Environment Verification ===' -ForegroundColor Cyan

# Check .NET SDK
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    Write-Host '[FAIL] .NET SDK not found. Install .NET 10 SDK.' -ForegroundColor Red
    exit 1
}
$sdks = dotnet --list-sdks
Write-Host '[OK] Installed .NET SDKs:' -ForegroundColor Green
$sdks | ForEach-Object { Write-Host "     $_" }
if (-not ($sdks -match '^10\.')) {
    Write-Host '[WARN] .NET 10 SDK not listed. Building requires .NET 10 SDK.' -ForegroundColor Yellow
}

# Check Microsoft Edge WebView2 Runtime
$wvPaths = @(
    'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
    'HKCU:\Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
    'HKLM:\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
)
$wvFound = $false
foreach ($p in $wvPaths) {
    if (Test-Path $p) {
        $info = Get-ItemProperty $p -ErrorAction SilentlyContinue
        if ($info.pv) {
            Write-Host "[OK] WebView2 Runtime detected: $($info.pv)" -ForegroundColor Green
            $wvFound = $true
            break
        }
    }
}
if (-not $wvFound) {
    Write-Host '[WARN] WebView2 Runtime not detected. Install Evergreen Runtime from:' -ForegroundColor Yellow
    Write-Host '       https://developer.microsoft.com/en-us/microsoft-edge/webview2/'
}

# Check optional Ollama
$ollama = Get-Command ollama -ErrorAction SilentlyContinue
if ($ollama) {
    Write-Host "[OK] Ollama CLI detected (optional local AI): $($ollama.Source)" -ForegroundColor Green
} else {
    Write-Host '[INFO] Ollama not installed (optional). Normal browsing works without it.' -ForegroundColor Gray
}

Write-Host 'Environment verification complete.' -ForegroundColor Cyan
