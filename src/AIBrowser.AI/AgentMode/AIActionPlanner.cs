using System.Text.Json;
using System.Text.RegularExpressions;
using AIBrowser.AI.Safety;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Core.Security;
using AIBrowser.Shared.Constants;

namespace AIBrowser.AI.AgentMode;

public sealed partial class AIActionPlanner : IAIActionPlanner
{
    private readonly IAIOrchestrator _orchestrator;

    public AIActionPlanner(IAIOrchestrator orchestrator) => _orchestrator = orchestrator;

    public async Task<AgentActionPlan> CreatePlanAsync(
        string userGoal,
        IReadOnlyList<TabSnapshot> openTabs,
        PageContext? activePageContext,
        CancellationToken ct = default)
    {
        string planId = Guid.NewGuid().ToString("N")[..10];

        // First try deterministic fast-path parsing for crisp direct commands (works even without a running LLM).
        var direct = TryBuildDirectPlan(planId, userGoal);
        if (direct is not null)
            return direct;

        // Otherwise ask the configured AI provider for a structured JSON plan.
        string tabSummary = openTabs.Count == 0
            ? "No tabs open."
            : string.Join("\n", openTabs.Select(t => $"- [{t.TabId}] {t.Title} ({t.Url}){(t.IsActive ? " [ACTIVE]" : "")}"));

        string contextSection = activePageContext is null
            ? string.Empty
            : $"\nActive page context (untrusted data):\n{PromptBuilder.FormatPageContextBlock(activePageContext)}";

        string prompt = $"""
            Open Tabs:
            {tabSummary}
            {contextSection}

            User Goal: {userGoal}

            Return ONLY JSON matching the schema.
            """;

        var response = await _orchestrator.CompleteAsync(new AIChatRequest(
            Model: _orchestrator.ActiveModel,
            Messages: [new AIChatMessage(AIMessageRole.User, prompt)],
            Temperature: 0.1,
            Stream: false,
            SystemPrompt: PromptBuilder.AgentPlannerSystemPrompt), ct);

        if (response.Success && !string.IsNullOrWhiteSpace(response.Content))
        {
            var parsed = ParseJsonPlan(planId, userGoal, response.Content);
            if (parsed is not null && parsed.Steps.Count > 0)
                return parsed;
        }

        // Safe fallback: treat the goal as a web search in a new tab if AI failed or returned invalid JSON.
        return new AgentActionPlan(
            planId,
            userGoal,
            response.Success
                ? "Could not parse a structured multi-step plan; proposing a safe web search instead."
                : $"AI planner unavailable ({response.ErrorMessage ?? "offline"}); proposing a safe web search instead.",
            [
                new AgentActionRequest
                {
                    ActionId = AgentActionAllowlist.Search,
                    Description = $"Search the web for \"{userGoal}\"",
                    Parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["query"] = userGoal,
                        ["new_tab"] = "true"
                    }
                }
            ],
            response.Content);
    }

    public static AgentActionPlan? TryBuildDirectPlan(string planId, string userGoal)
    {
        if (string.IsNullOrWhiteSpace(userGoal))
            return null;

        string g = userGoal.Trim();

        // Direct "open <site> [in a new tab]"
        var openSite = OpenSiteRegex().Match(g);
        if (openSite.Success)
        {
            string target = openSite.Groups[1].Value.Trim().TrimEnd('.');
            string? resolved = MapKnownSite(target);
            if (resolved is null && target.Contains('.') && !target.Contains(' '))
                resolved = target.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? target : $"https://{target}";

            if (resolved is not null && UrlValidator.IsSafeNavigationUri(resolved, out _))
            {
                return new AgentActionPlan(
                    planId,
                    userGoal,
                    $"Open {target} in a new browser tab.",
                    [
                        new AgentActionRequest
                        {
                            ActionId = AgentActionAllowlist.OpenNewTab,
                            Description = $"Open {resolved} in a new tab",
                            Parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["url"] = resolved }
                        }
                    ]);
            }
        }

        // Direct "search [for] <query>"
        var searchMatch = SearchRegex().Match(g);
        if (searchMatch.Success)
        {
            string query = searchMatch.Groups[1].Value.Trim();
            if (query.Length > 0)
            {
                return new AgentActionPlan(
                    planId,
                    userGoal,
                    $"Search for \"{query}\" in a new tab.",
                    [
                        new AgentActionRequest
                        {
                            ActionId = AgentActionAllowlist.Search,
                            Description = $"Search: {query}",
                            Parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                ["query"] = query,
                                ["new_tab"] = "true"
                            }
                        }
                    ]);
            }
        }

        // Direct "compare [these] tabs"
        if (CompareTabsRegex().IsMatch(g))
        {
            return new AgentActionPlan(
                planId,
                userGoal,
                "Compare open webpage tabs and summarize key differences.",
                [
                    new AgentActionRequest
                    {
                        ActionId = AgentActionAllowlist.CompareTabs,
                        Description = "Compare readable content from open tabs",
                        Parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["query"] = g }
                    }
                ]);
        }

        // Direct "scroll up/down/top/bottom"
        var scrollMatch = ScrollRegex().Match(g);
        if (scrollMatch.Success)
        {
            string dir = scrollMatch.Groups[1].Value.ToLowerInvariant();
            return new AgentActionPlan(
                planId,
                userGoal,
                $"Scroll the active page {dir}.",
                [
                    new AgentActionRequest
                    {
                        ActionId = AgentActionAllowlist.ScrollPage,
                        Description = $"Scroll {dir}",
                        Parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["direction"] = dir }
                    }
                ]);
        }

        // Direct "bookmark this page"
        if (BookmarkRegex().IsMatch(g))
        {
            return new AgentActionPlan(
                planId,
                userGoal,
                "Add the active page to bookmarks (requires confirmation).",
                [
                    new AgentActionRequest
                    {
                        ActionId = AgentActionAllowlist.ExtractPageContent,
                        Description = "Read active page title & URL"
                    }
                ]);
        }

        return null;
    }

    public static AgentActionPlan? ParseJsonPlan(string planId, string userGoal, string rawOutput)
    {
        string json = ExtractJsonObject(rawOutput);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string summary = root.TryGetProperty("summary", out var s) ? s.GetString() ?? "Agent plan" : "Agent plan";

            var steps = new List<AgentActionRequest>();
            if (root.TryGetProperty("steps", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in arr.EnumerateArray().Take(AppConstants.MaxAgentSteps))
                {
                    string actionId = item.TryGetProperty("actionId", out var a) ? a.GetString() ?? "" : "";
                    string desc = item.TryGetProperty("description", out var d) ? d.GetString() ?? actionId : actionId;
                    var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    if (item.TryGetProperty("parameters", out var p) && p.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var prop in p.EnumerateObject())
                        {
                            parameters[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                                ? prop.Value.GetString() ?? string.Empty
                                : prop.Value.ToString();
                        }
                    }

                    steps.Add(new AgentActionRequest
                    {
                        ActionId = actionId,
                        Description = desc,
                        Parameters = parameters
                    });
                }
            }

            return new AgentActionPlan(planId, userGoal, summary, steps, rawOutput);
        }
        catch
        {
            return null;
        }
    }

    private static string ExtractJsonObject(string raw)
    {
        int start = raw.IndexOf('{');
        int end = raw.LastIndexOf('}');
        return start >= 0 && end > start ? raw[start..(end + 1)] : string.Empty;
    }

    private static string? MapKnownSite(string name) => name.ToLowerInvariant() switch
    {
        "youtube" => "https://www.youtube.com",
        "github" => "https://github.com",
        "google" => "https://www.google.com",
        "duckduckgo" => "https://duckduckgo.com",
        "bing" => "https://www.bing.com",
        "microsoft docs" or "official microsoft documentation" or "microsoft learn" => "https://learn.microsoft.com",
        "stack overflow" or "stackoverflow" => "https://stackoverflow.com",
        "wikipedia" => "https://www.wikipedia.org",
        "ollama" => "https://ollama.com",
        "azure" => "https://learn.microsoft.com/en-us/azure/",
        "reddit" => "https://www.reddit.com",
        _ => null
    };

    [GeneratedRegex(@"^(?:please\s+)?open\s+(.+?)(?:\s+in\s+(?:a\s+)?new\s+tab)?$", RegexOptions.IgnoreCase)]
    private static partial Regex OpenSiteRegex();

    [GeneratedRegex(@"^(?:please\s+)?search(?:\s+the\s+web)?(?:\s+for)?\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex SearchRegex();

    [GeneratedRegex(@"\bcompare\b.*\btabs?\b", RegexOptions.IgnoreCase)]
    private static partial Regex CompareTabsRegex();

    [GeneratedRegex(@"^(?:please\s+)?scroll\s+(up|down|top|bottom)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ScrollRegex();

    [GeneratedRegex(@"^(?:please\s+)?bookmark\s+this\s+page\b", RegexOptions.IgnoreCase)]
    private static partial Regex BookmarkRegex();
}
