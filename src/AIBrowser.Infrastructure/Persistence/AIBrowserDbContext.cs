using AIBrowser.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace AIBrowser.Infrastructure.Persistence;

public class AIBrowserDbContext : DbContext
{
    public AIBrowserDbContext(DbContextOptions<AIBrowserDbContext> options) : base(options) { }

    public DbSet<BookmarkFolder> BookmarkFolders => Set<BookmarkFolder>();
    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();
    public DbSet<BrowsingHistory> BrowsingHistory => Set<BrowsingHistory>();
    public DbSet<DownloadRecord> Downloads => Set<DownloadRecord>();
    public DbSet<BrowserSetting> Settings => Set<BrowserSetting>();
    public DbSet<BrowserProfile> Profiles => Set<BrowserProfile>();
    public DbSet<AIConversation> AIConversations => Set<AIConversation>();
    public DbSet<AIMessage> AIMessages => Set<AIMessage>();
    public DbSet<SavedResearchNote> ResearchNotes => Set<SavedResearchNote>();
    public DbSet<AgentActionAudit> AgentActionAudits => Set<AgentActionAudit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<BookmarkFolder>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(150).IsRequired();
            entity.HasOne(e => e.ParentFolder)
                  .WithMany(e => e.SubFolders)
                  .HasForeignKey(e => e.ParentFolderId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => e.Name);
        });

        modelBuilder.Entity<Bookmark>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(300).IsRequired();
            entity.Property(e => e.Url).HasMaxLength(2048).IsRequired();
            entity.Property(e => e.FaviconUrl).HasMaxLength(2048);
            entity.HasOne(e => e.Folder)
                  .WithMany(f => f.Bookmarks)
                  .HasForeignKey(e => e.FolderId)
                  .OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(e => e.Url);
            entity.HasIndex(e => e.Title);
        });

        modelBuilder.Entity<BrowsingHistory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(300);
            entity.Property(e => e.Url).HasMaxLength(2048).IsRequired();
            entity.HasIndex(e => e.Url);
            entity.HasIndex(e => e.VisitedAtUtc);
            entity.HasIndex(e => e.VisitCount);
        });

        modelBuilder.Entity<DownloadRecord>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FileName).HasMaxLength(300).IsRequired();
            entity.Property(e => e.SourceUrl).HasMaxLength(2048).IsRequired();
            entity.Property(e => e.DestinationPath).HasMaxLength(1024).IsRequired();
            entity.HasIndex(e => e.StartedAtUtc);
        });

        modelBuilder.Entity<BrowserSetting>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Key).HasMaxLength(150).IsRequired();
            entity.HasIndex(e => e.Key).IsUnique();
        });

        modelBuilder.Entity<BrowserProfile>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.FolderName).HasMaxLength(100).IsRequired();
            entity.HasIndex(e => e.FolderName).IsUnique();
        });

        modelBuilder.Entity<AIConversation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(250).IsRequired();
            entity.Property(e => e.Model).HasMaxLength(150);
            entity.HasIndex(e => e.UpdatedAtUtc);
            entity.HasMany(e => e.Messages)
                  .WithOne(m => m.Conversation)
                  .HasForeignKey(m => m.ConversationId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AIMessage>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Content).IsRequired();
            entity.Property(e => e.ContextSummary).HasMaxLength(500);
            entity.Property(e => e.ModelUsed).HasMaxLength(150);
            entity.HasIndex(e => e.ConversationId);
            entity.HasIndex(e => e.CreatedAtUtc);
        });

        modelBuilder.Entity<SavedResearchNote>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(300).IsRequired();
            entity.Property(e => e.ContentMarkdown).IsRequired();
            entity.HasIndex(e => e.UpdatedAtUtc);
        });

        modelBuilder.Entity<AgentActionAudit>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.SessionId).HasMaxLength(64).IsRequired();
            entity.Property(e => e.ActionId).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Summary).HasMaxLength(500);
            entity.HasIndex(e => e.TimestampUtc);
            entity.HasIndex(e => e.ActionId);
        });
    }
}
