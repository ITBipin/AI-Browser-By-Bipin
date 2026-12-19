using System.IO;
using AIBrowser.Browser.Bookmarks;
using AIBrowser.Browser.Downloads;
using AIBrowser.Browser.History;
using AIBrowser.Browser.Permissions;
using AIBrowser.Browser.Tabs;
using AIBrowser.Core.Entities;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Shared.Constants;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AIBrowser.Browser.Tests;

public class BrowserManagerTests
{
    [Fact]
    public void TabManager_LifecycleAndNavigation_Works()
    {
        var tm = new TabManager(isPrivate: false);
        var t1 = tm.CreateTab("https://example.com");
        var t2 = tm.CreateTab("https://github.com");

        Assert.Equal(2, tm.Tabs.Count);
        Assert.Equal(t2, tm.ActiveTab);

        tm.SelectPreviousTab();
        Assert.Equal(t1, tm.ActiveTab);

        tm.SelectNextTab();
        Assert.Equal(t2, tm.ActiveTab);

        var dup = tm.DuplicateTab(t1);
        Assert.Equal(3, tm.Tabs.Count);
        Assert.Equal("https://example.com", dup.Url);

        tm.CloseTab(dup);
        Assert.Equal(2, tm.Tabs.Count);
        Assert.True(tm.CanReopenClosedTab);

        var reopened = tm.ReopenLastClosedTab();
        Assert.NotNull(reopened);
        Assert.Equal("https://example.com", reopened!.Url);
    }

    [Fact]
    public void TabManager_PrivateMode_DoesNotTrackClosedTabs()
    {
        var tm = new TabManager(isPrivate: true);
        var t1 = tm.CreateTab("https://secret.example");
        tm.CloseTab(t1);
        Assert.False(tm.CanReopenClosedTab);
    }

    [Fact]
    public void PermissionManager_DeniesSensitivePermissionsByDefault()
    {
        var settings = new Mock<ISettingsService>();
        settings.Setup(s => s.GetBool(It.IsAny<string>(), false)).Returns(false);

        var pm = new BrowserPermissionManager(settings.Object);
        Assert.Equal(PermissionDecision.Deny, pm.Evaluate(BrowserPermissionKind.Microphone));
        Assert.Equal(PermissionDecision.Deny, pm.Evaluate(BrowserPermissionKind.Camera));
        Assert.Equal(PermissionDecision.Deny, pm.Evaluate(BrowserPermissionKind.Geolocation));
        Assert.Equal(PermissionDecision.Deny, pm.Evaluate(BrowserPermissionKind.Notifications));
        Assert.Equal(PermissionDecision.Deny, pm.Evaluate(BrowserPermissionKind.ClipboardRead));
    }

    [Fact]
    public async Task HistoryService_SkipsPrivateBrowsing()
    {
        var repo = new Mock<IHistoryRepository>();
        var service = new HistoryService(repo.Object);

        await service.RecordVisitIfAllowedAsync("https://example.com", "Example", isPrivate: true);
        repo.Verify(r => r.RecordVisitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);

        await service.RecordVisitIfAllowedAsync("https://example.com", "Example", isPrivate: false);
        repo.Verify(r => r.RecordVisitAsync("https://example.com", "Example", null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BookmarkService_ToggleAndExport_Works()
    {
        var repo = new Mock<IBookmarkRepository>();
        repo.Setup(r => r.GetByUrlAsync("https://github.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Bookmark?)null);
        repo.Setup(r => r.AddAsync(It.IsAny<Bookmark>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Bookmark b, CancellationToken _) => b);
        repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new Bookmark { Title = "GitHub", Url = "https://github.com" }]);

        var service = new BookmarkService(repo.Object);
        Assert.True(await service.ToggleBookmarkAsync("https://github.com", "GitHub"));

        string html = await service.ExportNetscapeHtmlAsync();
        Assert.Contains("NETSCAPE-Bookmark-file-1", html);
        Assert.Contains("https://github.com", html);
    }

    [Fact]
    public void DownloadManager_ResolvesUniqueFileName()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"aibrowser_dl_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "doc.pdf"), "x");
            var mgr = new DownloadManagerService(
                new Mock<IDownloadRepository>().Object,
                new Mock<ISettingsService>().Object,
                NullLogger<DownloadManagerService>.Instance);

            string unique = mgr.ResolveUniqueDestinationPath(dir, "doc.pdf");
            Assert.EndsWith("doc (1).pdf", unique);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
