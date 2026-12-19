using System.Runtime.CompilerServices;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;

namespace AIBrowser.AI.Providers;

public sealed class DisabledAIProvider : IAIProvider
{
    public AIProviderType ProviderType => AIProviderType.None;
    public string DisplayName => "AI Disabled";
    public bool IsLocal => true;

    public Task<AIProviderStatus> CheckAvailabilityAsync(CancellationToken ct = default) =>
        Task.FromResult(new AIProviderStatus(
            AIProviderType.None,
            false,
            "Bipin AI is disabled. Normal browsing works without AI. Enable a provider in Settings > AI.",
            []));

    public Task<IReadOnlyList<AIModelInfo>> ListModelsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<AIModelInfo>>([]);

    public Task<AIChatResponse> ChatAsync(AIChatRequest request, CancellationToken ct = default) =>
        Task.FromResult(new AIChatResponse(false, string.Empty, ErrorMessage: "AI is disabled. Configure a provider in Settings > AI."));

    public async IAsyncEnumerable<AIStreamChunk> StreamChatAsync(
        AIChatRequest request,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        await Task.CompletedTask;
        yield return new AIStreamChunk(string.Empty, true, "AI is disabled. Configure a provider in Settings > AI.");
    }
}
