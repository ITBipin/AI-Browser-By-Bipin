using AIBrowser.Core.Enums;
using AIBrowser.Core.Models;

namespace AIBrowser.Core.Interfaces;

public interface IAIProvider
{
    AIProviderType ProviderType { get; }
    string DisplayName { get; }
    bool IsLocal { get; }

    Task<AIProviderStatus> CheckAvailabilityAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AIModelInfo>> ListModelsAsync(CancellationToken ct = default);
    Task<AIChatResponse> ChatAsync(AIChatRequest request, CancellationToken ct = default);
    IAsyncEnumerable<AIStreamChunk> StreamChatAsync(AIChatRequest request, CancellationToken ct = default);
}

public interface IAIResponseStreamService
{
    IAsyncEnumerable<AIStreamChunk> StreamAsync(
        IAIProvider provider,
        AIChatRequest request,
        CancellationToken ct = default);
}

public interface IAIOrchestrator
{
    AIProviderType ActiveProviderType { get; }
    string ActiveModel { get; set; }
    IAIProvider GetProvider(AIProviderType type);
    IAIProvider GetActiveProvider();
    void SetActiveProvider(AIProviderType type);
    Task<AIProviderStatus> CheckActiveProviderAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AIModelInfo>> ListModelsAsync(AIProviderType type, CancellationToken ct = default);
    IAsyncEnumerable<AIStreamChunk> AskAsync(
        string userPrompt,
        IReadOnlyList<AIChatMessage> history,
        PageContext? pageContext,
        string? languageHint = null,
        CancellationToken ct = default);
    Task<AIChatResponse> CompleteAsync(AIChatRequest request, CancellationToken ct = default);
}

public interface IPageContextExtractor
{
    Task<PageContext> ExtractFromScriptResultAsync(
        string url,
        string title,
        string? rawJsonPayload,
        int maxChars,
        CancellationToken ct = default);

    string GetExtractionScript();
}

public interface IPageSummarizer
{
    IAsyncEnumerable<AIStreamChunk> SummarizeAsync(PageContext context, string? targetLanguage = null, CancellationToken ct = default);
    IAsyncEnumerable<AIStreamChunk> ExplainSelectionAsync(string selectedText, string? pageTitle, CancellationToken ct = default);
    IAsyncEnumerable<AIStreamChunk> TranslateAsync(string text, string targetLanguage, CancellationToken ct = default);
    IAsyncEnumerable<AIStreamChunk> GenerateNotesAsync(PageContext context, CancellationToken ct = default);
    IAsyncEnumerable<AIStreamChunk> ExtractFaqsAsync(PageContext context, CancellationToken ct = default);
}

public interface IAIResearchService
{
    Task<ResearchResult> CompareTabsAsync(
        string userGoal,
        IReadOnlyList<PageContext> tabContexts,
        CancellationToken ct = default);
}

public interface IAIActionPlanner
{
    Task<AgentActionPlan> CreatePlanAsync(
        string userGoal,
        IReadOnlyList<TabSnapshot> openTabs,
        PageContext? activePageContext,
        CancellationToken ct = default);
}

public interface IAIActionApprovalService
{
    Task<bool> RequestApprovalAsync(
        AgentActionRequest request,
        AgentActionDefinition definition,
        string reason,
        CancellationToken ct = default);
}

public interface IBrowserActionHost
{
    IReadOnlyList<TabSnapshot> GetOpenTabs();
    Task<string> OpenNewTabAsync(string? url, CancellationToken ct = default);
    Task NavigateActiveTabAsync(string url, CancellationToken ct = default);
    Task SearchAsync(string query, bool newTab, CancellationToken ct = default);
    Task<bool> SwitchTabAsync(string tabIdOrTitle, CancellationToken ct = default);
    Task<bool> CloseTabAsync(string tabIdOrTitle, CancellationToken ct = default);
    Task<PageContext?> ExtractPageContextAsync(string? tabId = null, CancellationToken ct = default);
    Task AddBookmarkAsync(string url, string? title, CancellationToken ct = default);
    Task ScrollActivePageAsync(string direction, CancellationToken ct = default);
    Task<int> HighlightTextOnActivePageAsync(string text, CancellationToken ct = default);
}

public interface IAIActionExecutor
{
    Task<IReadOnlyList<AgentActionResult>> ExecutePlanAsync(
        AgentActionPlan plan,
        IBrowserActionHost browserHost,
        Action<AgentActionResult>? onStepCompleted = null,
        CancellationToken ct = default);
}
