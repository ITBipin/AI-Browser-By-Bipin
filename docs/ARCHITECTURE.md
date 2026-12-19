# Architecture — AI Browser By Bipin

## Solution Layout

```text
AIBrowser.sln
├── src/
│   ├── AIBrowser.Shared         # AppConstants, SettingKeys, SearchEngineInfo DTO, StringExtensions
│   ├── AIBrowser.Core           # Entities, Enums, Models, Interfaces, deterministic Security helpers
│   ├── AIBrowser.Infrastructure # EF Core SQLite, Repositories, SettingsService, DPAPI Vault, Serilog
│   ├── AIBrowser.Browser        # WebView2 runtime check, Profiles, Permissions, Tabs, Navigation, Downloads, Bookmarks, History
│   ├── AIBrowser.AI             # Ollama, OpenAI, Azure OpenAI, Orchestrator, Context Extractor, Ask/Agent Modes, Research
│   └── AIBrowser.App            # WPF shell, custom chrome, Themes, Converters, Views, MainWindow
├── tests/
│   ├── AIBrowser.Core.Tests
│   ├── AIBrowser.Browser.Tests
│   ├── AIBrowser.AI.Tests
│   ├── AIBrowser.Security.Tests
│   └── AIBrowser.Integration.Tests
├── scripts/                     # verify-environment, setup, build, test, publish
├── installer/                   # install-user.ps1, AIBrowser.iss (Inno Setup)
└── docs/
```

## Architectural Principles

- **Clean Architecture & Dependency Rule:** `Shared` and `Core` have zero UI, database, or WebView2 dependencies.
- **Independent Tab Lifecycle:** `TabManager` is decoupled from WPF/WebView2 controls for unit testing. Each open tab owns its own `WebView2` control inside `MainWindow`, sharing a profile environment (`default` or ephemeral `private-<id>`).
- **Optional AI Isolation:** Browsing never depends on AI availability. All providers implement `IAIProvider`, with `DisabledAIProvider` as fallback.
- **Security Outside the LLM:** `UrlValidator`, `PromptInjectionDetector`, `SensitiveDataFilter`, `AgentActionAllowlist`, and `DialogActionApprovalService` enforce rules deterministically in application code.
