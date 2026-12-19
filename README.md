# AI Browser — By Bipin

**AI Browser By Bipin** is a modern, independent Windows desktop browser built on **.NET 10**, **WPF**, **MVVM**, and **Microsoft Edge WebView2 (Chromium)** with an optional integrated **Bipin AI** assistant supporting local (**Ollama**) and cloud (**OpenAI**, **Azure OpenAI**) providers.

> **Developer / Publisher:** Bipin Bihari  
> **Assistant:** Bipin AI  
> **Independence Notice:** This project is completely independent of Google Chrome and any external personal application code. Normal web browsing works immediately without configuring AI.

---

## Key Features

- **Modern Chromium/WebView2 Browsing:** Multi-tab browsing, independent WebView2 instance per tab, address & search bar, back/forward/reload/stop/home, HTTPS security indicator, zoom controls, full-screen (`F11`), keyboard shortcuts, error page, and customizable search engine.
- **New Tab Dashboard:** Clock & greeting, search bar, direct Ask Bipin AI entry, quick shortcuts, bookmarks bar, and frequently visited sites (no external telemetry).
- **Bookmarks, History & Downloads:** SQLite persistence via EF Core, searchable Library window, Netscape HTML bookmark export, download manager with duplicate-filename handling and executable warnings.
- **Private Browsing Window (`Ctrl+Shift+N`):** Isolated WebView2 user-data profile/cookies, no normal history or AI conversation persistence, automatic cleanup on close.
- **Bipin AI Assistant (Optional):**
  - **Ask Mode (Read-oriented):** Summarize pages, summarize in Hindi, extract key points/FAQs, generate structured notes, explain text/code, and compare multiple open tabs.
  - **Agent Mode (Permission-controlled):** Action allowlist, deterministic validation outside the LLM, plan preview, explicit approval dialog for sensitive actions (bookmarks, closing tabs), Stop button, and SQLite audit log.
- **AI Providers:** Local **Ollama**, optional **OpenAI**, and optional **Azure OpenAI**. API keys are encrypted with **Windows DPAPI** (never stored in SQLite plaintext).
- **Security & Privacy:** Prompt-injection detection and untrusted-content delimiters, secret redaction in logs and extracted context, sensitive web permissions denied by default, external protocol blocking.

---

## Quick Start

```powershell
# 1. Verify .NET 10 SDK & WebView2 Runtime
.\scripts\verify-environment.ps1

# 2. Restore dependencies
.\scripts\setup.ps1

# 3. Build Release
.\scripts\build.ps1

# 4. Run all automated tests
.\scripts\test.ps1

# 5. Launch AI Browser By Bipin directly (no rebuild needed)
.\run.ps1
# or for Private Window:
.\run.ps1 -Private
# or rebuild + launch:
.\run.ps1 -Rebuild

# (Optional) Launch from source via .NET CLI
dotnet run --project src/AIBrowser.App

# 6. Publish self-contained win-x64 release
.\scripts\publish.ps1

# 7. Install for current user (Desktop & Start Menu shortcuts)
.\installer\install-user.ps1
```

---

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+T` | New tab |
| `Ctrl+W` | Close active tab |
| `Ctrl+Shift+T` | Reopen last closed tab |
| `Ctrl+L` | Focus address bar |
| `Ctrl+R` | Reload page |
| `Ctrl+D` | Toggle bookmark |
| `Ctrl+H` | Open History |
| `Ctrl+J` | Open Downloads |
| `Ctrl+Shift+N` | Open Private Window |
| `Ctrl+Tab` / `Ctrl+Shift+Tab` | Next / Previous tab |
| `Ctrl++` / `Ctrl+-` / `Ctrl+0` | Zoom in / out / reset |
| `F11` | Toggle full-screen / maximized |

---

## Documentation

- [ARCHITECTURE.md](docs/ARCHITECTURE.md)
- [SECURITY.md](docs/SECURITY.md)
- [AI_DESIGN.md](docs/AI_DESIGN.md)
- [DATABASE.md](docs/DATABASE.md)
- [INSTALLATION.md](docs/INSTALLATION.md)
- [USER_GUIDE.md](docs/USER_GUIDE.md)
- [TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md)
