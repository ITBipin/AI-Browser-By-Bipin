using AIBrowser.Core.Entities;
using AIBrowser.Core.Enums;

namespace AIBrowser.Core.Interfaces;

public interface ISettingsService
{
    Task InitializeAsync(CancellationToken ct = default);
    string Get(string key, string defaultValue = "");
    bool GetBool(string key, bool defaultValue = false);
    int GetInt(string key, int defaultValue = 0);
    double GetDouble(string key, double defaultValue = 0);
    T GetEnum<T>(string key, T defaultValue) where T : struct, Enum;
    Task SetAsync(string key, string value, CancellationToken ct = default);
    Task SetManyAsync(IDictionary<string, string> values, CancellationToken ct = default);
    event EventHandler<string>? SettingChanged;
}

public interface ICredentialVault
{
    Task SetSecretAsync(string key, string secret, CancellationToken ct = default);
    Task<string?> GetSecretAsync(string key, CancellationToken ct = default);
    Task DeleteSecretAsync(string key, CancellationToken ct = default);
    Task<bool> HasSecretAsync(string key, CancellationToken ct = default);
}

public interface IBookmarkRepository
{
    Task<IReadOnlyList<Bookmark>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<BookmarkFolder>> GetFoldersAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Bookmark>> SearchAsync(string query, CancellationToken ct = default);
    Task<Bookmark?> GetByUrlAsync(string url, CancellationToken ct = default);
    Task<Bookmark> AddAsync(Bookmark bookmark, CancellationToken ct = default);
    Task UpdateAsync(Bookmark bookmark, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task<BookmarkFolder> AddFolderAsync(string name, int? parentId = null, CancellationToken ct = default);
    Task DeleteFolderAsync(int id, CancellationToken ct = default);
}

public interface IHistoryRepository
{
    Task<IReadOnlyList<BrowsingHistory>> GetRecentAsync(int count = 200, CancellationToken ct = default);
    Task<IReadOnlyList<BrowsingHistory>> GetFrequentAsync(int count = 8, CancellationToken ct = default);
    Task<IReadOnlyList<BrowsingHistory>> SearchAsync(string query, DateTime? fromUtc = null, DateTime? toUtc = null, CancellationToken ct = default);
    Task RecordVisitAsync(string url, string title, string? faviconUrl = null, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task ClearRangeAsync(DateTime? sinceUtc, CancellationToken ct = default);
}

public interface IDownloadRepository
{
    Task<IReadOnlyList<DownloadRecord>> GetAllAsync(CancellationToken ct = default);
    Task<DownloadRecord> AddAsync(DownloadRecord record, CancellationToken ct = default);
    Task UpdateAsync(DownloadRecord record, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task ClearCompletedAsync(CancellationToken ct = default);
}

public interface IAIConversationService
{
    Task<IReadOnlyList<AIConversation>> GetConversationsAsync(int limit = 50, CancellationToken ct = default);
    Task<AIConversation?> GetConversationWithMessagesAsync(int id, CancellationToken ct = default);
    Task<AIConversation> CreateConversationAsync(string title, AssistantMode mode, AIProviderType provider, string model, string? sourceUrl = null, CancellationToken ct = default);
    Task<AIMessage> AddMessageAsync(int conversationId, AIMessageRole role, string content, string? contextSummary = null, string? modelUsed = null, CancellationToken ct = default);
    Task DeleteConversationAsync(int id, CancellationToken ct = default);
    Task ClearAllAsync(CancellationToken ct = default);
}

public interface IResearchNoteRepository
{
    Task<IReadOnlyList<SavedResearchNote>> GetAllAsync(CancellationToken ct = default);
    Task<SavedResearchNote> AddAsync(SavedResearchNote note, CancellationToken ct = default);
    Task UpdateAsync(SavedResearchNote note, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

public interface IAgentAuditRepository
{
    Task AddAsync(AgentActionAudit audit, CancellationToken ct = default);
    Task<IReadOnlyList<AgentActionAudit>> GetRecentAsync(int count = 100, CancellationToken ct = default);
}

public interface IDatabaseMaintenanceService
{
    Task InitializeDatabaseAsync(CancellationToken ct = default);
    Task BackupDatabaseAsync(string destinationPath, CancellationToken ct = default);
    Task ClearAllBrowsingDataAsync(bool history, bool downloads, bool aiConversations, CancellationToken ct = default);
}
