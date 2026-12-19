using AIBrowser.Core.Enums;
using AIBrowser.Core.Models;

namespace AIBrowser.Core.Security;

public static class AgentActionAllowlist
{
    public const string OpenNewTab = "open_new_tab";
    public const string Navigate = "navigate";
    public const string Search = "search";
    public const string SwitchTab = "switch_tab";
    public const string CloseTab = "close_tab";
    public const string ExtractPageContent = "extract_page_content";
    public const string CompareTabs = "compare_tabs";
    public const string CreateResearchNote = "create_research_note";
    public const string AddBookmark = "add_bookmark";
    public const string ScrollPage = "scroll_page";
    public const string HighlightText = "highlight_text";

    private static readonly Dictionary<string, AgentActionDefinition> Definitions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [OpenNewTab] = new(OpenNewTab, "Open New Tab", "Opens a new browser tab with an optional validated URL.",
                ActionPermissionLevel.StandardBrowser, [], ["url"]),
            [Navigate] = new(Navigate, "Navigate", "Navigates the active tab to a validated HTTP/HTTPS URL.",
                ActionPermissionLevel.StandardBrowser, ["url"], []),
            [Search] = new(Search, "Search Web", "Runs a search query using the configured search engine.",
                ActionPermissionLevel.StandardBrowser, ["query"], ["new_tab"]),
            [SwitchTab] = new(SwitchTab, "Switch Tab", "Switches focus to an open tab by tab ID or title match.",
                ActionPermissionLevel.StandardBrowser, ["tab"], []),
            [CloseTab] = new(CloseTab, "Close Tab", "Closes a specified browser tab after confirmation.",
                ActionPermissionLevel.RequiresConfirmation, ["tab"], []),
            [ExtractPageContent] = new(ExtractPageContent, "Extract Page Content", "Reads bounded visible text from the active tab.",
                ActionPermissionLevel.SafeReadOnly, [], ["tab"]),
            [CompareTabs] = new(CompareTabs, "Compare Open Tabs", "Compares bounded readable content from selected open tabs.",
                ActionPermissionLevel.SafeReadOnly, [], ["query", "tab_ids"]),
            [CreateResearchNote] = new(CreateResearchNote, "Save Research Note", "Saves structured research notes to the local SQLite database.",
                ActionPermissionLevel.StandardBrowser, ["title", "content"], ["tags"]),
            [AddBookmark] = new(AddBookmark, "Add Bookmark", "Saves a webpage as a bookmark after confirmation.",
                ActionPermissionLevel.RequiresConfirmation, ["url"], ["title"]),
            [ScrollPage] = new(ScrollPage, "Scroll Page", "Scrolls the active webpage up, down, top, or bottom.",
                ActionPermissionLevel.StandardBrowser, ["direction"], []),
            [HighlightText] = new(HighlightText, "Highlight Text", "Safely highlights matching visible text on the active page.",
                ActionPermissionLevel.StandardBrowser, ["text"], [])
        };

    public static IReadOnlyCollection<AgentActionDefinition> All => Definitions.Values;

    public static bool TryGetDefinition(string actionId, out AgentActionDefinition? definition) =>
        Definitions.TryGetValue(actionId, out definition);

    public static (bool IsValid, string? Error) Validate(AgentActionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ActionId))
            return (false, "Action ID is required.");

        if (!Definitions.TryGetValue(request.ActionId, out var def))
            return (false, $"Action '{request.ActionId}' is not in the allowlist and is blocked.");

        foreach (var required in def.RequiredParameters)
        {
            if (!request.Parameters.TryGetValue(required, out var val) || string.IsNullOrWhiteSpace(val))
                return (false, $"Action '{def.ActionId}' requires parameter '{required}'.");
        }

        // URL validation for URL-bearing actions
        if (request.Parameters.TryGetValue("url", out var url) && !string.IsNullOrWhiteSpace(url))
        {
            if (!UrlValidator.IsSafeNavigationUri(url, out var reason))
                return (false, $"Invalid or unsafe URL for '{def.ActionId}': {reason}");
        }

        if (def.ActionId.Equals(ScrollPage, StringComparison.OrdinalIgnoreCase))
        {
            string dir = request.Parameters.GetValueOrDefault("direction", "").Trim().ToLowerInvariant();
            if (dir is not ("up" or "down" or "top" or "bottom"))
                return (false, "Scroll direction must be one of: up, down, top, bottom.");
        }

        return (true, null);
    }
}
