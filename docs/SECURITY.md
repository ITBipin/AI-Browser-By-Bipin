# Security & Privacy Architecture

## Enforced Controls

1. **Navigation Validation (`UrlValidator`):** Allows only `http`, `https`, `aibrowser`, and `about`. Blocks `javascript:`, `vbscript:`, `file:`, `data:`, `blob:`, `powershell:`, `cmd:`, `ms-msdt:`, and unknown external protocols.
2. **WebView2 Hardening:** Disables host objects (`AreHostObjectsAllowed = false`), web message bridge (`IsWebMessageEnabled = false`), password autosave, and general autofill.
3. **Default-Deny Permissions:** Microphone, Camera, Geolocation, Notifications, Clipboard Read, and MIDI SysEx are denied by default unless explicitly enabled in Settings.
4. **Download Safety:** Never executes downloaded files automatically; flags potentially dangerous executable/script extensions (`.exe`, `.msi`, `.ps1`, `.bat`, `.cmd`, `.js`, etc.); prevents silent overwrites via unique filenames.
5. **Credential Storage:** Cloud API keys (OpenAI, Azure OpenAI) are encrypted with **Windows DPAPI (`CurrentUser` scope)** inside `%LocalAppData%\AIBrowserByBipin\vault.dat` — never saved in SQLite plaintext.
6. **Log Redaction:** Serilog `SecretRedactingEnricher` automatically redacts API keys, bearer tokens, AWS keys, JWTs, password literals, and cookie headers.
7. **AI Prompt Injection Defense:**
   - Webpage content is wrapped in escaped `<untrusted_webpage_content>` delimiters.
   - `PromptInjectionDetector` flags override, exfiltration, role-impersonation, and bypass attempts as a supplementary warning.
   - `AgentActionAllowlist` enforces exact allowed action IDs, parameter validation, and URL checks outside the LLM.
   - Sensitive agent actions (`add_bookmark`, `close_tab`) require explicit user approval via `ApprovalDialog`.
   - No LLM can ever invoke PowerShell, CMD, filesystem writes, arbitrary native commands, or financial transactions.
8. **Cloud AI Consent:** First transmission to cloud providers (OpenAI / Azure OpenAI) requires explicit user consent via `CloudConsentDialog`.

## Honest Limitations

- **Private Browsing:** Isolates cookies, storage, history, and AI chats locally and cleans up the ephemeral profile folder on window close. It does **not** provide internet anonymity — websites, ISPs, employers, and network administrators can still observe network traffic.
- **Prompt Injection:** Heuristic scanning is a supplementary signal; deterministic allowlisting and approval dialogs provide the hard boundary.
- **WebView2 Extension Ecosystem:** WebView2 does not provide full Google Chrome extension compatibility.
