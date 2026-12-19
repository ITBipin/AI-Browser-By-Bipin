using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;

namespace AIBrowser.AI.AskMode;

public sealed class PageSummarizer : IPageSummarizer
{
    private readonly IAIOrchestrator _orchestrator;

    public PageSummarizer(IAIOrchestrator orchestrator) => _orchestrator = orchestrator;

    public IAsyncEnumerable<AIStreamChunk> SummarizeAsync(PageContext context, string? targetLanguage = null, CancellationToken ct = default)
    {
        string prompt = "Provide a clear, structured summary of this webpage with: 1) One-sentence overview, 2) Key points (bullet list), 3) Notable facts vs conclusions.";
        return _orchestrator.AskAsync(prompt, [], context, targetLanguage, ct);
    }

    public IAsyncEnumerable<AIStreamChunk> ExplainSelectionAsync(string selectedText, string? pageTitle, CancellationToken ct = default)
    {
        var miniCtx = new PageContext
        {
            Title = pageTitle ?? "Selected text",
            Url = "selection://active",
            SelectedText = selectedText
        };
        return _orchestrator.AskAsync("Explain the selected text clearly in simple language. If it is code, explain what it does step by step.", [], miniCtx, null, ct);
    }

    public IAsyncEnumerable<AIStreamChunk> TranslateAsync(string text, string targetLanguage, CancellationToken ct = default)
    {
        var miniCtx = new PageContext
        {
            Title = "Translation source",
            Url = "translation://active",
            SelectedText = text
        };
        return _orchestrator.AskAsync($"Translate the provided text accurately into {targetLanguage}. Preserve meaning and tone.", [], miniCtx, targetLanguage, ct);
    }

    public IAsyncEnumerable<AIStreamChunk> GenerateNotesAsync(PageContext context, CancellationToken ct = default)
    {
        string prompt = "Create well-organized Markdown study/research notes from this webpage including Title, Key Takeaways, Definitions/Facts, and Actionable Next Steps.";
        return _orchestrator.AskAsync(prompt, [], context, null, ct);
    }

    public IAsyncEnumerable<AIStreamChunk> ExtractFaqsAsync(PageContext context, CancellationToken ct = default)
    {
        string prompt = "Extract 5-8 important Frequently Asked Questions (FAQ) and concise answers strictly grounded in this webpage content.";
        return _orchestrator.AskAsync(prompt, [], context, null, ct);
    }
}
