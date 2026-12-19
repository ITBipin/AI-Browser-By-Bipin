using System.Text;
using AIBrowser.AI.Safety;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Shared.Extensions;

namespace AIBrowser.AI.Research;

public sealed class AIResearchService : IAIResearchService
{
    private readonly IAIOrchestrator _orchestrator;

    public AIResearchService(IAIOrchestrator orchestrator) => _orchestrator = orchestrator;

    public async Task<ResearchResult> CompareTabsAsync(
        string userGoal,
        IReadOnlyList<PageContext> tabContexts,
        CancellationToken ct = default)
    {
        if (tabContexts.Count == 0)
        {
            return new ResearchResult(userGoal, string.Empty, [], false, "Select at least one open webpage tab to research.");
        }

        bool hadInjection = tabContexts.Any(c => c.PotentialPromptInjectionDetected);
        var sources = tabContexts
            .Select((c, i) => new ResearchSource(c.Title, c.Url, $"Tab {i + 1}"))
            .ToList();

        // Split bounded context budget fairly across selected tabs
        int perTabLimit = Math.Max(1500, 18000 / tabContexts.Count);
        var sb = new StringBuilder();
        sb.AppendLine($"Research Goal: {userGoal}");
        sb.AppendLine("Compare the following open tabs. Output Markdown with:");
        sb.AppendLine("1. Summary");
        sb.AppendLine("2. Comparison Table");
        sb.AppendLine("3. Advantages & Disadvantages");
        sb.AppendLine("4. Key Differences & Important Facts");
        sb.AppendLine("5. Recommendations with reasoning (clearly mark AI conclusions vs extracted facts)");
        sb.AppendLine("6. Sources (use ONLY the exact URLs provided below; never invent URLs or citations)");
        sb.AppendLine();

        for (int i = 0; i < tabContexts.Count; i++)
        {
            var ctx = tabContexts[i];
            var bounded = new PageContext
            {
                Url = ctx.Url,
                Title = ctx.Title,
                Headings = ctx.Headings,
                MainText = ctx.MainText.Truncate(perTabLimit),
                SelectedText = ctx.SelectedText.Truncate(1000),
                PotentialPromptInjectionDetected = ctx.PotentialPromptInjectionDetected
            };
            sb.AppendLine($"=== SOURCE [Tab {i + 1}] ===");
            sb.AppendLine(PromptBuilder.FormatPageContextBlock(bounded));
            sb.AppendLine();
        }

        var request = new AIChatRequest(
            Model: _orchestrator.ActiveModel,
            Messages: [new AIChatMessage(AIMessageRole.User, sb.ToString())],
            Temperature: 0.25,
            Stream: false,
            SystemPrompt: PromptBuilder.AskSystemPrompt);

        var response = await _orchestrator.CompleteAsync(request, ct);
        if (!response.Success)
        {
            return new ResearchResult(userGoal, string.Empty, sources, hadInjection, response.ErrorMessage);
        }

        return new ResearchResult(userGoal, response.Content, sources, hadInjection);
    }
}
