using System.Runtime.CompilerServices;
using AIBrowser.AI.Safety;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Shared.Constants;

namespace AIBrowser.AI.Orchestration;

public sealed class AIOrchestrator : IAIOrchestrator
{
    private readonly Dictionary<AIProviderType, IAIProvider> _providers;
    private readonly IAIResponseStreamService _streamService;
    private readonly ISettingsService _settings;

    public AIProviderType ActiveProviderType { get; private set; }
    public string ActiveModel { get; set; }

    public AIOrchestrator(
        IEnumerable<IAIProvider> providers,
        IAIResponseStreamService streamService,
        ISettingsService settings)
    {
        _providers = providers.ToDictionary(p => p.ProviderType);
        _streamService = streamService;
        _settings = settings;

        bool enabled = _settings.GetBool(SettingKeys.AIEnabled, true);
        ActiveProviderType = enabled
            ? _settings.GetEnum(SettingKeys.AIProvider, AIProviderType.Ollama)
            : AIProviderType.None;
        ActiveModel = _settings.Get(SettingKeys.AIModel, string.Empty);
    }

    public IAIProvider GetProvider(AIProviderType type) =>
        _providers.TryGetValue(type, out var p) ? p : _providers[AIProviderType.None];

    public IAIProvider GetActiveProvider() => GetProvider(ActiveProviderType);

    public void SetActiveProvider(AIProviderType type)
    {
        ActiveProviderType = type;
    }

    public Task<AIProviderStatus> CheckActiveProviderAsync(CancellationToken ct = default) =>
        GetActiveProvider().CheckAvailabilityAsync(ct);

    public Task<IReadOnlyList<AIModelInfo>> ListModelsAsync(AIProviderType type, CancellationToken ct = default) =>
        GetProvider(type).ListModelsAsync(ct);

    public async IAsyncEnumerable<AIStreamChunk> AskAsync(
        string userPrompt,
        IReadOnlyList<AIChatMessage> history,
        PageContext? pageContext,
        string? languageHint = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var messages = new List<AIChatMessage>();
        foreach (var h in history.TakeLast(12))
            messages.Add(h);

        string composedUser = userPrompt;
        if (pageContext is not null)
        {
            string ctxBlock = PromptBuilder.FormatPageContextBlock(pageContext);
            composedUser = $"{ctxBlock}\n\nUser Question: {userPrompt}";
        }

        if (!string.IsNullOrWhiteSpace(languageHint))
            composedUser += $"\nRespond in {languageHint}.";

        messages.Add(new AIChatMessage(AIMessageRole.User, composedUser));

        var request = new AIChatRequest(
            Model: ActiveModel,
            Messages: messages,
            Temperature: 0.3,
            Stream: _settings.GetBool(SettingKeys.AIStreaming, true),
            SystemPrompt: PromptBuilder.AskSystemPrompt);

        var provider = GetActiveProvider();
        await foreach (var chunk in _streamService.StreamAsync(provider, request, ct))
        {
            yield return chunk;
        }
    }

    public Task<AIChatResponse> CompleteAsync(AIChatRequest request, CancellationToken ct = default) =>
        GetActiveProvider().ChatAsync(request, ct);
}
