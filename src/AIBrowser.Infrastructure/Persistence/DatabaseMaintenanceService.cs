using AIBrowser.Core.Entities;
using AIBrowser.Core.Interfaces;
using AIBrowser.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AIBrowser.Infrastructure.Persistence;

public sealed class DatabaseMaintenanceService : IDatabaseMaintenanceService
{
    private readonly IDbContextFactory<AIBrowserDbContext> _contextFactory;
    private readonly ILogger<DatabaseMaintenanceService> _logger;

    public DatabaseMaintenanceService(
        IDbContextFactory<AIBrowserDbContext> contextFactory,
        ILogger<DatabaseMaintenanceService> logger)
    {
        _contextFactory = contextFactory;
        _logger = logger;
    }

    public async Task InitializeDatabaseAsync(CancellationToken ct = default)
    {
        Directory.CreateDirectory(AppConstants.AppDataFolder);
        await using var db = await _contextFactory.CreateDbContextAsync(ct);

        // Apply EF Core migrations if any exist, otherwise ensure schema matches the model.
        var pending = await db.Database.GetPendingMigrationsAsync(ct);
        var all = db.Database.GetMigrations();
        if (all.Any() && pending.Any())
        {
            await db.Database.MigrateAsync(ct);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(ct);
        }

        // Enable WAL mode for responsive concurrent desktop reads/writes
        try
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not enable SQLite WAL mode");
        }

        // Seed default profile if missing
        if (!await db.Profiles.AnyAsync(ct))
        {
            db.Profiles.Add(new BrowserProfile
            {
                Name = "Default",
                FolderName = "default",
                IsDefault = true,
                IsPrivate = false,
                CreatedAtUtc = DateTime.UtcNow,
                LastUsedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }

        // Seed a couple of starter bookmarks on a brand-new database
        if (!await db.Bookmarks.AnyAsync(ct) && !await db.Settings.AnyAsync(s => s.Key == SettingKeys.FirstRunCompleted, ct))
        {
            db.Bookmarks.AddRange(
                new Bookmark { Title = "Microsoft Learn", Url = "https://learn.microsoft.com", SortOrder = 0 },
                new Bookmark { Title = "GitHub", Url = "https://github.com", SortOrder = 1 },
                new Bookmark { Title = "DuckDuckGo", Url = "https://duckduckgo.com", SortOrder = 2 },
                new Bookmark { Title = "Ollama", Url = "https://ollama.com", SortOrder = 3 });
            await db.SaveChangesAsync(ct);
        }

        _logger.LogInformation("Database initialized successfully.");
    }

    public async Task BackupDatabaseAsync(string destinationPath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        string? dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        await using var db = await _contextFactory.CreateDbContextAsync(ct);
        await db.Database.ExecuteSqlAsync($"VACUUM INTO {destinationPath};", ct);
        _logger.LogInformation("Database backed up to {Destination}", destinationPath);
    }

    public async Task ClearAllBrowsingDataAsync(bool history, bool downloads, bool aiConversations, CancellationToken ct = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(ct);

        if (history)
            await db.BrowsingHistory.ExecuteDeleteAsync(ct);
        if (downloads)
            await db.Downloads.ExecuteDeleteAsync(ct);
        if (aiConversations)
        {
            await db.AIMessages.ExecuteDeleteAsync(ct);
            await db.AIConversations.ExecuteDeleteAsync(ct);
        }

        _logger.LogInformation("Cleared browsing data (history={History}, downloads={Downloads}, ai={AI})",
            history, downloads, aiConversations);
    }
}
