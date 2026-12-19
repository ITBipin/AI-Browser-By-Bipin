namespace AIBrowser.Shared.DTOs;

public sealed record SearchEngineInfo(
    string Id,
    string Name,
    string SearchUrlTemplate,
    string HomeUrl)
{
    public static IReadOnlyList<SearchEngineInfo> BuiltIn { get; } =
    [
        new("duckduckgo", "DuckDuckGo", "https://duckduckgo.com/?q={0}", "https://duckduckgo.com"),
        new("bing", "Bing", "https://www.bing.com/search?q={0}", "https://www.bing.com"),
        new("google", "Google", "https://www.google.com/search?q={0}", "https://www.google.com"),
        new("brave", "Brave Search", "https://search.brave.com/search?q={0}", "https://search.brave.com")
    ];

    public string BuildSearchUrl(string query) =>
        string.Format(SearchUrlTemplate, Uri.EscapeDataString(query.Trim()));

    public static SearchEngineInfo GetById(string? id, string? customTemplate = null)
    {
        if (string.Equals(id, "custom", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(customTemplate) &&
            customTemplate.Contains("{0}"))
        {
            return new SearchEngineInfo("custom", "Custom", customTemplate, "https://duckduckgo.com");
        }

        return BuiltIn.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? BuiltIn[0];
    }
}

public sealed record QuickShortcutDto(
    string Title,
    string Url,
    string Symbol,
    string AccentHex);
