using AIBrowser.Core.Entities;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AIBrowser.Infrastructure.Persistence.Repositories;

public sealed class BookmarkRepository : IBookmarkRepository
{
    private readonly IDbContextFactory<AIBrowserDbContext> _factory;

    public BookmarkRepository(IDbContextFactory<AIBrowserDbContext> factory) => _factory = factory;

    public async Task<IReadOnlyList<Bookmark>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.Bookmarks.AsNoTracking()
            .Include(b => b.Folder)
            .OrderBy(b => b.SortOrder)
            .ThenBy(b => b.Title)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<BookmarkFolder>> GetFoldersAsync(CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.BookmarkFolders.AsNoTracking().OrderBy(f => f.Name).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Bookmark>> SearchAsync(string query, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        if (string.IsNullOrWhiteSpace(query))
            return await GetAllAsync(ct);

        string q = query.Trim().ToLowerInvariant();
        return await db.Bookmarks.AsNoTracking()
            .Where(b => b.Title.ToLower().Contains(q) || b.Url.ToLower().Contains(q))
            .OrderBy(b => b.Title)
            .ToListAsync(ct);
    }

    public async Task<Bookmark?> GetByUrlAsync(string url, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.Bookmarks.AsNoTracking().FirstOrDefaultAsync(b => b.Url == url, ct);
    }

    public async Task<Bookmark> AddAsync(Bookmark bookmark, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        bookmark.CreatedAtUtc = DateTime.UtcNow;
        bookmark.UpdatedAtUtc = DateTime.UtcNow;
        db.Bookmarks.Add(bookmark);
        await db.SaveChangesAsync(ct);
        return bookmark;
    }

    public async Task UpdateAsync(Bookmark bookmark, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        bookmark.UpdatedAtUtc = DateTime.UtcNow;
        db.Bookmarks.Update(bookmark);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        await db.Bookmarks.Where(b => b.Id == id).ExecuteDeleteAsync(ct);
    }

    public async Task<BookmarkFolder> AddFolderAsync(string name, int? parentId = null, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var folder = new BookmarkFolder { Name = name.Trim(), ParentFolderId = parentId };
        db.BookmarkFolders.Add(folder);
        await db.SaveChangesAsync(ct);
        return folder;
    }

    public async Task DeleteFolderAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        await db.BookmarkFolders.Where(f => f.Id == id).ExecuteDeleteAsync(ct);
    }
}

public sealed class HistoryRepository : IHistoryRepository
{
    private readonly IDbContextFactory<AIBrowserDbContext> _factory;

    public HistoryRepository(IDbContextFactory<AIBrowserDbContext> factory) => _factory = factory;

    public async Task<IReadOnlyList<BrowsingHistory>> GetRecentAsync(int count = 200, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.BrowsingHistory.AsNoTracking()
            .OrderByDescending(h => h.VisitedAtUtc)
            .Take(count)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<BrowsingHistory>> GetFrequentAsync(int count = 8, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.BrowsingHistory.AsNoTracking()
            .OrderByDescending(h => h.VisitCount)
            .ThenByDescending(h => h.VisitedAtUtc)
            .Take(count)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<BrowsingHistory>> SearchAsync(string query, DateTime? fromUtc = null, DateTime? toUtc = null, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var q = db.BrowsingHistory.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            string term = query.Trim().ToLowerInvariant();
            q = q.Where(h => h.Title.ToLower().Contains(term) || h.Url.ToLower().Contains(term));
        }

        if (fromUtc.HasValue)
            q = q.Where(h => h.VisitedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue)
            q = q.Where(h => h.VisitedAtUtc <= toUtc.Value);

        return await q.OrderByDescending(h => h.VisitedAtUtc).Take(300).ToListAsync(ct);
    }

    public async Task RecordVisitAsync(string url, string title, string? faviconUrl = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            url.StartsWith("aibrowser://", StringComparison.OrdinalIgnoreCase) ||
            url.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
            return;

        await using var db = await _factory.CreateDbContextAsync(ct);
        var existing = await db.BrowsingHistory.FirstOrDefaultAsync(h => h.Url == url, ct);
        if (existing is not null)
        {
            existing.VisitCount++;
            existing.VisitedAtUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(title))
                existing.Title = title;
            if (!string.IsNullOrWhiteSpace(faviconUrl))
                existing.FaviconUrl = faviconUrl;
        }
        else
        {
            db.BrowsingHistory.Add(new BrowsingHistory
            {
                Url = url,
                Title = string.IsNullOrWhiteSpace(title) ? url : title,
                FaviconUrl = faviconUrl,
                VisitCount = 1,
                VisitedAtUtc = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        await db.BrowsingHistory.Where(h => h.Id == id).ExecuteDeleteAsync(ct);
    }

    public async Task ClearRangeAsync(DateTime? sinceUtc, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        if (sinceUtc.HasValue)
            await db.BrowsingHistory.Where(h => h.VisitedAtUtc >= sinceUtc.Value).ExecuteDeleteAsync(ct);
        else
            await db.BrowsingHistory.ExecuteDeleteAsync(ct);
    }
}

public sealed class DownloadRepository : IDownloadRepository
{
    private readonly IDbContextFactory<AIBrowserDbContext> _factory;

    public DownloadRepository(IDbContextFactory<AIBrowserDbContext> factory) => _factory = factory;

    public async Task<IReadOnlyList<DownloadRecord>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.Downloads.AsNoTracking().OrderByDescending(d => d.StartedAtUtc).ToListAsync(ct);
    }

    public async Task<DownloadRecord> AddAsync(DownloadRecord record, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        db.Downloads.Add(record);
        await db.SaveChangesAsync(ct);
        return record;
    }

    public async Task UpdateAsync(DownloadRecord record, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        db.Downloads.Update(record);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        await db.Downloads.Where(d => d.Id == id).ExecuteDeleteAsync(ct);
    }

    public async Task ClearCompletedAsync(CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        await db.Downloads.Where(d => d.State == DownloadState.Completed || d.State == DownloadState.Cancelled).ExecuteDeleteAsync(ct);
    }
}

public sealed class AIConversationService : IAIConversationService
{
    private readonly IDbContextFactory<AIBrowserDbContext> _factory;

    public AIConversationService(IDbContextFactory<AIBrowserDbContext> factory) => _factory = factory;

    public async Task<IReadOnlyList<AIConversation>> GetConversationsAsync(int limit = 50, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.AIConversations.AsNoTracking()
            .OrderByDescending(c => c.UpdatedAtUtc)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<AIConversation?> GetConversationWithMessagesAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.AIConversations.AsNoTracking()
            .Include(c => c.Messages.OrderBy(m => m.CreatedAtUtc))
            .FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<AIConversation> CreateConversationAsync(
        string title, AssistantMode mode, AIProviderType provider, string model, string? sourceUrl = null, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var conv = new AIConversation
        {
            Title = string.IsNullOrWhiteSpace(title) ? "New conversation" : title.Trim(),
            Mode = mode,
            Provider = provider,
            Model = model,
            SourceUrl = sourceUrl,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        db.AIConversations.Add(conv);
        await db.SaveChangesAsync(ct);
        return conv;
    }

    public async Task<AIMessage> AddMessageAsync(
        int conversationId, AIMessageRole role, string content, string? contextSummary = null, string? modelUsed = null, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var msg = new AIMessage
        {
            ConversationId = conversationId,
            Role = role,
            Content = content,
            ContextSummary = contextSummary,
            ModelUsed = modelUsed,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.AIMessages.Add(msg);
        await db.AIConversations.Where(c => c.Id == conversationId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAtUtc, DateTime.UtcNow), ct);
        await db.SaveChangesAsync(ct);
        return msg;
    }

    public async Task DeleteConversationAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        await db.AIConversations.Where(c => c.Id == id).ExecuteDeleteAsync(ct);
    }

    public async Task ClearAllAsync(CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        await db.AIMessages.ExecuteDeleteAsync(ct);
        await db.AIConversations.ExecuteDeleteAsync(ct);
    }
}

public sealed class ResearchNoteRepository : IResearchNoteRepository
{
    private readonly IDbContextFactory<AIBrowserDbContext> _factory;

    public ResearchNoteRepository(IDbContextFactory<AIBrowserDbContext> factory) => _factory = factory;

    public async Task<IReadOnlyList<SavedResearchNote>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.ResearchNotes.AsNoTracking().OrderByDescending(n => n.UpdatedAtUtc).ToListAsync(ct);
    }

    public async Task<SavedResearchNote> AddAsync(SavedResearchNote note, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        note.CreatedAtUtc = DateTime.UtcNow;
        note.UpdatedAtUtc = DateTime.UtcNow;
        db.ResearchNotes.Add(note);
        await db.SaveChangesAsync(ct);
        return note;
    }

    public async Task UpdateAsync(SavedResearchNote note, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        note.UpdatedAtUtc = DateTime.UtcNow;
        db.ResearchNotes.Update(note);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        await db.ResearchNotes.Where(n => n.Id == id).ExecuteDeleteAsync(ct);
    }
}

public sealed class AgentAuditRepository : IAgentAuditRepository
{
    private readonly IDbContextFactory<AIBrowserDbContext> _factory;

    public AgentAuditRepository(IDbContextFactory<AIBrowserDbContext> factory) => _factory = factory;

    public async Task AddAsync(AgentActionAudit audit, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        audit.TimestampUtc = DateTime.UtcNow;
        db.AgentActionAudits.Add(audit);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AgentActionAudit>> GetRecentAsync(int count = 100, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.AgentActionAudits.AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(count)
            .ToListAsync(ct);
    }
}
