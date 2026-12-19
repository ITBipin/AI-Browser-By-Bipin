# Bipin AI Design

## Operating Modes

### Ask Mode (Read-Oriented)
- Conversational Q&A, webpage summarization, Hindi translation, structured note generation, FAQ extraction, and multi-tab comparison.
- Extracts only visible readable text via a safe read-only script that strips `<script>`, `<style>`, `<input type="password">`, hidden elements, nav/footer boilerplate.
- Deduplicates repeated lines, applies `SensitiveDataFilter`, scans for prompt injection, and enforces the configured character budget.
- Never performs browser mutations.

### Agent Mode (Permission-Controlled)
Allowlisted actions in `AgentActionAllowlist`:
- `open_new_tab`, `navigate`, `search`, `switch_tab`, `extract_page_content`, `compare_tabs`, `create_research_note`, `scroll_page`, `highlight_text`
- Requiring explicit confirmation: `close_tab`, `add_bookmark`

Every step is validated against the allowlist and `UrlValidator`, optionally confirmed through `ApprovalDialog`, executed with `CancellationToken` (Stop button), and recorded in the `AgentActionAudits` SQLite table.

## Providers

1. **Ollama (Local AI):** Default endpoint `http://localhost:11434`. Lists installed models via `/api/tags`, streams NDJSON via `/api/chat`. Never installs Ollama or pulls models silently.
2. **OpenAI (Optional Cloud):** HTTPS-only endpoint, API key stored in DPAPI vault, SSE streaming via `/chat/completions`.
3. **Azure OpenAI (Optional Cloud):** HTTPS endpoint + deployment name + API version, key stored in DPAPI vault, SSE streaming.
