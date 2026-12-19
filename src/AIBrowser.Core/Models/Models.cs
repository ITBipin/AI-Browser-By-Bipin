using AIBrowser.Core.Enums;

namespace AIBrowser.Core.Models;

public sealed record AIModelInfo(
    string Id,
    string DisplayName,
    AIProviderType Provider,
    string? SizeDescription = null,
    bool IsLocal = false);

public sealed record AIProviderStatus(
    AIProviderType Provider,
    bool IsAvailable,
    string Message,
    IReadOnlyList<AIModelInfo> Models,
    string? GuidanceUrl = null);

public sealed record AIChatMessage(
    AIMessageRole Role,
    string Content);

public sealed record AIChatRequest(
    string Model,
    IReadOnlyList<AIChatMessage> Messages,
    double Temperature = 0.3,
    int? MaxTokens = null,
    bool Stream = true,
    string? SystemPrompt = null);

public sealed record AIChatResponse(
    bool Success,
    string Content,
    string? ModelUsed = null,
    string? ErrorMessage = null,
    int? PromptTokens = null,
    int? CompletionTokens = null,
    TimeSpan Elapsed = default);

public sealed record AIStreamChunk(
    string Delta,
    bool IsDone = false,
    string? Error = null);

public sealed class PageContext
{
    public string Url { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string MainText { get; init; } = string.Empty;
    public string SelectedText { get; init; } = string.Empty;
    public IReadOnlyList<string> Headings { get; init; } = [];
    public IReadOnlyList<PageLink> Links { get; init; } = [];
    public bool WasTruncated { get; init; }
    public bool HadSensitiveDataFiltered { get; init; }
    public bool PotentialPromptInjectionDetected { get; init; }
    public IReadOnlyList<string> InjectionIndicators { get; init; } = [];
    public int OriginalCharCount { get; init; }
    public int ExtractedCharCount => MainText.Length + SelectedText.Length;
    public DateTime ExtractedAtUtc { get; init; } = DateTime.UtcNow;
}

public sealed record PageLink(string Text, string Url);

public sealed record TabSnapshot(
    string TabId,
    string Title,
    string Url,
    bool IsActive,
    bool IsInternal);

public sealed record AgentActionDefinition(
    string ActionId,
    string DisplayName,
    string Description,
    ActionPermissionLevel PermissionLevel,
    IReadOnlyList<string> RequiredParameters,
    IReadOnlyList<string> OptionalParameters);

public sealed class AgentActionRequest
{
    public string StepId { get; init; } = Guid.NewGuid().ToString("N")[..8];
    public string ActionId { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public Dictionary<string, string> Parameters { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed record AgentActionPlan(
    string PlanId,
    string UserGoal,
    string Summary,
    IReadOnlyList<AgentActionRequest> Steps,
    string? RawReasoning = null);

public sealed record AgentActionResult(
    string StepId,
    string ActionId,
    ActionExecutionStatus Status,
    string Message,
    string? OutputData = null,
    string? Error = null);

public sealed record ResearchSource(
    string Title,
    string Url,
    string TabId);

public sealed record ResearchResult(
    string Query,
    string SummaryMarkdown,
    IReadOnlyList<ResearchSource> Sources,
    bool HadPromptInjectionWarnings,
    string? ErrorMessage = null);

public sealed record NavigationValidationResult(
    bool IsValid,
    bool IsSearchQuery,
    string TargetUrl,
    string? RejectionReason = null,
    SecurityState SecurityState = SecurityState.Unknown);
