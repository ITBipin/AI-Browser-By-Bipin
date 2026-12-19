# Database Design — SQLite + EF Core

Database file location: `%LocalAppData%\AIBrowserByBipin\aibrowser.db` (WAL journal mode enabled).

## Entities

- `BookmarkFolders` — Hierarchical bookmark folders.
- `Bookmarks` — Saved URLs with title, favicon, sort order, optional folder link (indexed on `Url`, `Title`).
- `BrowsingHistory` — Non-private visits with visit counts and timestamps (indexed on `Url`, `VisitedAtUtc`, `VisitCount`).
- `Downloads` — Download records including dangerous-extension flag and private flag.
- `Settings` — Key/value application settings (unique index on `Key`).
- `Profiles` — Browser profile metadata (`Default`).
- `AIConversations` / `AIMessages` — Non-private Ask Mode conversation history (cascade delete).
- `ResearchNotes` — Saved Markdown research notes.
- `AgentActionAudits` — Audit trail of Agent Mode actions (permission level, status, timestamp).

## Security & Backups

- API keys and passwords are **never** stored in SQLite.
- Private browsing history and AI chats are **never** persisted.
- Use **Settings > Privacy & Security > Backup Database...** to export a consistent snapshot via `VACUUM INTO`.
