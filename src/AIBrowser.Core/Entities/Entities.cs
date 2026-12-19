using AIBrowser.Core.Enums;

namespace AIBrowser.Core.Entities;

public class BookmarkFolder
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? ParentFolderId { get; set; }
    public BookmarkFolder? ParentFolder { get; set; }
    public ICollection<BookmarkFolder> SubFolders { get; set; } = new List<BookmarkFolder>();
    public ICollection<Bookmark> Bookmarks { get; set; } = new List<Bookmark>();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class Bookmark
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? FaviconUrl { get; set; }
    public int? FolderId { get; set; }
    public BookmarkFolder? Folder { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class BrowsingHistory
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? FaviconUrl { get; set; }
    public int VisitCount { get; set; } = 1;
    public DateTime VisitedAtUtc { get; set; } = DateTime.UtcNow;
}

public class DownloadRecord
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public long TotalBytes { get; set; }
    public long ReceivedBytes { get; set; }
    public DownloadState State { get; set; } = DownloadState.InProgress;
    public string? MimeType { get; set; }
    public string? ErrorMessage { get; set; }
    public bool IsDangerous { get; set; }
    public bool IsPrivate { get; set; }
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}

public class BrowserSetting
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class BrowserProfile
{
    public int Id { get; set; }
    public string Name { get; set; } = "Default";
    public string FolderName { get; set; } = "default";
    public bool IsDefault { get; set; }
    public bool IsPrivate { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastUsedAtUtc { get; set; } = DateTime.UtcNow;
}

public class AIConversation
{
    public int Id { get; set; }
    public string Title { get; set; } = "New conversation";
    public AssistantMode Mode { get; set; } = AssistantMode.Ask;
    public AIProviderType Provider { get; set; } = AIProviderType.Ollama;
    public string Model { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<AIMessage> Messages { get; set; } = new List<AIMessage>();
}

public class AIMessage
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public AIConversation? Conversation { get; set; }
    public AIMessageRole Role { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? ContextSummary { get; set; }
    public string? ModelUsed { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class SavedResearchNote
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ContentMarkdown { get; set; } = string.Empty;
    public string? Tags { get; set; }
    public string? SourcesJson { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class AgentActionAudit
{
    public int Id { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public string ActionId { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public ActionPermissionLevel PermissionLevel { get; set; }
    public ActionExecutionStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
