using System.IO;
using AIBrowser.Browser.WebView;
using AIBrowser.Core.Entities;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AIBrowser.Integration.Tests;

public class PersistenceIntegrationTests
{
    [Fact]
    public async Task SqlitePersistence_EndToEndCrudAndMaintenance_Works()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"aibrowser_int_{Guid.NewGuid():N}.db");
        string backupPath = Path.Combine(Path.GetTempPath(), $"aibrowser_bkp_{Guid.NewGuid():N}.db");
        try
        {
            var sc = new ServiceCollection();
            sc.AddLogging();
            sc.AddAIBrowserInfrastructure(dbPath);
            using var sp = sc.BuildServiceProvider();

            var maint = sp.GetRequiredService<IDatabaseMaintenanceService>();
            await maint.InitializeDatabaseAsync();

            var settings = sp.GetRequiredService<ISettingsService>();
            await settings.InitializeAsync();
            await settings.SetAsync("Test.Key", "Hello");
            Assert.Equal("Hello", settings.Get("Test.Key"));

            var bookmarks = sp.GetRequiredService<IBookmarkRepository>();
            var bm = await bookmarks.AddAsync(new Bookmark { Title = "Docs", Url = "https://learn.microsoft.com" });
            Assert.True(bm.Id > 0);
            Assert.NotEmpty(await bookmarks.SearchAsync("Docs"));

            var history = sp.GetRequiredService<IHistoryRepository>();
            await history.RecordVisitAsync("https://example.com", "Example");
            await history.RecordVisitAsync("https://example.com", "Example Updated");
            var recent = await history.GetRecentAsync(10);
            Assert.Equal(2, recent.First(h => h.Url == "https://example.com").VisitCount);

            var convs = sp.GetRequiredService<IAIConversationService>();
            var conv = await convs.CreateConversationAsync("Test Chat", AssistantMode.Ask, AIProviderType.Ollama, "llama3.2");
            await convs.AddMessageAsync(conv.Id, AIMessageRole.User, "Hello");
            var loaded = await convs.GetConversationWithMessagesAsync(conv.Id);
            Assert.NotNull(loaded);
            Assert.Single(loaded!.Messages);

            var notes = sp.GetRequiredService<IResearchNoteRepository>();
            await notes.AddAsync(new SavedResearchNote { Title = "Note 1", ContentMarkdown = "# Summary" });
            Assert.Single(await notes.GetAllAsync());

            await maint.BackupDatabaseAsync(backupPath);
            Assert.True(File.Exists(backupPath));

            await maint.ClearAllBrowsingDataAsync(history: true, downloads: false, aiConversations: true);
            Assert.Empty(await history.GetRecentAsync(10));
            Assert.Empty(await convs.GetConversationsAsync(10));
        }
        finally
        {
            foreach (var f in new[] { dbPath, dbPath + "-wal", dbPath + "-shm", backupPath })
            {
                try { if (File.Exists(f)) File.Delete(f); } catch { }
            }
        }
    }

    [Fact]
    public void WebView2RuntimeChecker_ReturnsStatusWithoutThrowing()
    {
        var status = WebView2RuntimeChecker.Check();
        Assert.False(string.IsNullOrWhiteSpace(status.Message));
    }
}
