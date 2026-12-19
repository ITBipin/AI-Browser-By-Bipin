using AIBrowser.Core.Enums;
using AIBrowser.Core.Security;
using AIBrowser.Shared.Constants;
using AIBrowser.Shared.DTOs;
using AIBrowser.Shared.Extensions;

namespace AIBrowser.Core.Tests;

public class UrlAndExtensionsTests
{
    private readonly SearchEngineInfo _ddg = SearchEngineInfo.GetById("duckduckgo");

    [Theory]
    [InlineData("https://example.com", "https://example.com/", SecurityState.Secure)]
    [InlineData("example.com", "https://example.com/", SecurityState.Secure)]
    [InlineData("localhost:11434", "http://localhost:11434/", SecurityState.Insecure)]
    [InlineData("aibrowser://newtab", "aibrowser://newtab", SecurityState.Internal)]
    [InlineData("", AppConstants.NewTabUrl, SecurityState.Internal)]
    public void ValidateOrBuildSearch_HandlesValidUrls(string input, string expected, SecurityState expectedSec)
    {
        var res = UrlValidator.ValidateOrBuildSearch(input, _ddg);
        Assert.True(res.IsValid);
        Assert.False(res.IsSearchQuery);
        Assert.Equal(expected, res.TargetUrl);
        Assert.Equal(expectedSec, res.SecurityState);
    }

    [Theory]
    [InlineData("dotnet 10 interview questions")]
    [InlineData("what is WebView2")]
    public void ValidateOrBuildSearch_DetectsSearchQueries(string query)
    {
        var res = UrlValidator.ValidateOrBuildSearch(query, _ddg);
        Assert.True(res.IsValid);
        Assert.True(res.IsSearchQuery);
        Assert.StartsWith("https://duckduckgo.com/?q=", res.TargetUrl);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/Windows/System32/cmd.exe")]
    [InlineData("vbscript:msgbox(1)")]
    [InlineData("powershell://run")]
    [InlineData("ms-msdt:/id")]
    public void ValidateOrBuildSearch_BlocksDangerousSchemes(string badUrl)
    {
        var res = UrlValidator.ValidateOrBuildSearch(badUrl, _ddg);
        Assert.False(res.IsValid);
        Assert.NotNull(res.RejectionReason);
    }

    [Theory]
    [InlineData("installer.exe", true)]
    [InlineData("script.ps1", true)]
    [InlineData("batch.cmd", true)]
    [InlineData("report.pdf", false)]
    [InlineData("photo.png", false)]
    public void IsDangerousDownloadExtension_DetectsExecutables(string fileName, bool expected)
    {
        Assert.Equal(expected, UrlValidator.IsDangerousDownloadExtension(fileName));
    }

    [Fact]
    public void StringExtensions_WorkCorrectly()
    {
        Assert.Equal("hello...", "hello world".Truncate(8));
        Assert.Equal("a b c", "  a   b\t\tc  ".NormalizeWhitespace());
        Assert.DoesNotContain(":", "bad:file*name?.txt".SafeFileName());
    }
}
