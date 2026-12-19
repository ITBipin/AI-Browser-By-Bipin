using System.Runtime.CompilerServices;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;

namespace AIBrowser.AI.Orchestration;

public sealed class AIResponseStreamService : IAIResponseStreamService
{
    public async IAsyncEnumerable<AIStreamChunk> StreamAsync(
        IAIProvider provider,
        AIChatRequest request,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        await foreach (var chunk in provider.StreamChatAsync(request, ct))
        {
            if (ct.IsCancellationRequested)
            {
                yield return new AIStreamChunk(string.Empty, true, "Generation stopped.");
                yield break;
            }
            yield return chunk;
        }
    }
}
