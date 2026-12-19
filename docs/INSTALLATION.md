# Installation Guide — AI Browser By Bipin

## Prerequisites

- **OS:** Windows 10 (1809+) or Windows 11 (x64).
- **WebView2 Runtime:** Microsoft Edge WebView2 Evergreen Runtime (preinstalled on Windows 11). If missing, download from https://developer.microsoft.com/en-us/microsoft-edge/webview2/.
- **Development only:** .NET 10 SDK.
- **Optional Local AI:** Ollama (https://ollama.com/download).

## User Installation

1. Publish the self-contained release:
   ```powershell
   .\scripts\publish.ps1
   ```
2. Run the per-user installer (creates Desktop & Start Menu shortcuts, no admin required):
   ```powershell
   .\installer\install-user.ps1
   ```
   Optional: Compile `installer\AIBrowser.iss` with Inno Setup (`iscc installer\AIBrowser.iss`) to generate a standalone `.exe` setup wizard.

## Optional Ollama Setup

```powershell
# After installing Ollama manually:
ollama pull llama3.2:3b
```
Then open **Settings > Bipin AI**, select **Ollama**, click **Test Ollama Connection**, and pick the model in the AI sidebar.
