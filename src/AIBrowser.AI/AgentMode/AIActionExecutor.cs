using AIBrowser.Core.Entities;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Core.Security;
using Microsoft.Extensions.Logging;

namespace AIBrowser.AI.AgentMode;

public sealed class AIActionExecutor : IAIActionExecutor
{
    private readonly IAIActionApprovalService _approvalService;
    private readonly IAIResearchService _researchService;
    private readonly IResearchNoteRepository _noteRepository;
    private readonly IAgentAuditRepository _auditRepository;
    private readonly ISettingsService _settings;
    private readonly ILogger<AIActionExecutor> _logger;

    public AIActionExecutor(
        IAIActionApprovalService approvalService,
        IAIResearchService researchService,
        IResearchNoteRepository noteRepository,
        IAgentAuditRepository auditRepository,
        ISettingsService settings,
        ILogger<AIActionExecutor> logger)
    {
        _approvalService = approvalService;
        _researchService = researchService;
        _noteRepository = noteRepository;
        _auditRepository = auditRepository;
        _settings = settings;
        _logger = logger;
    }

    public async Task<IReadOnlyList<AgentActionResult>> ExecutePlanAsync(
        AgentActionPlan plan,
        IBrowserActionHost browserHost,
        Action<AgentActionResult>? onStepCompleted = null,
        CancellationToken ct = default)
    {
        var results = new List<AgentActionResult>();

        foreach (var step in plan.Steps)
        {
            if (ct.IsCancellationRequested)
            {
                var cancelled = new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Cancelled, "Agent stopped by user.");
                results.Add(cancelled);
                await LogAuditAsync(plan.PlanId, step, ActionPermissionLevel.StandardBrowser, cancelled.Status, null);
                onStepCompleted?.Invoke(cancelled);
                break;
            }

            // Deterministic allowlist & schema validation (never trusts LLM output alone)
            var (isValid, validationError) = AgentActionAllowlist.Validate(step);
            if (!isValid || !AgentActionAllowlist.TryGetDefinition(step.ActionId, out var def) || def is null)
            {
                var blocked = new AgentActionResult(
                    step.StepId,
                    step.ActionId,
                    ActionExecutionStatus.Blocked,
                    validationError ?? "Action blocked by security policy.",
                    Error: validationError);
                results.Add(blocked);
                await LogAuditAsync(plan.PlanId, step, ActionPermissionLevel.Blocked, blocked.Status, validationError);
                onStepCompleted?.Invoke(blocked);
                _logger.LogWarning("Blocked agent action {ActionId}: {Error}", step.ActionId, validationError);
                continue;
            }

            // Permission & confirmation gate outside the LLM
            if (def.PermissionLevel == ActionPermissionLevel.RequiresConfirmation)
            {
                bool approved = await _approvalService.RequestApprovalAsync(
                    step,
                    def,
                    $"This action ({def.DisplayName}) modifies your browser state and requires explicit confirmation.",
                    ct);

                if (!approved)
                {
                    var rejected = new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Rejected, "Action rejected by user.");
                    results.Add(rejected);
                    await LogAuditAsync(plan.PlanId, step, def.PermissionLevel, rejected.Status, null);
                    onStepCompleted?.Invoke(rejected);
                    continue;
                }
            }

            AgentActionResult result;
            try
            {
                result = await ExecuteSingleAsync(step, browserHost, ct);
            }
            catch (OperationCanceledException)
            {
                result = new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Cancelled, "Cancelled by user.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Agent action {ActionId} failed", step.ActionId);
                result = new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Failed, $"Action failed: {ex.Message}", Error: ex.Message);
            }

            results.Add(result);
            await LogAuditAsync(plan.PlanId, step, def.PermissionLevel, result.Status, result.Error);
            onStepCompleted?.Invoke(result);
        }

        return results;
    }

    private async Task<AgentActionResult> ExecuteSingleAsync(AgentActionRequest step, IBrowserActionHost host, CancellationToken ct)
    {
        switch (step.ActionId.ToLowerInvariant())
        {
            case AgentActionAllowlist.OpenNewTab:
            {
                string? url = step.Parameters.GetValueOrDefault("url");
                string tabId = await host.OpenNewTabAsync(url, ct);
                return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded,
                    string.IsNullOrWhiteSpace(url) ? $"Opened new tab ({tabId})." : $"Opened {url} in new tab ({tabId}).", tabId);
            }

            case AgentActionAllowlist.Navigate:
            {
                string url = step.Parameters["url"];
                await host.NavigateActiveTabAsync(url, ct);
                return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded, $"Navigated to {url}.");
            }

            case AgentActionAllowlist.Search:
            {
                string query = step.Parameters["query"];
                bool newTab = !step.Parameters.TryGetValue("new_tab", out var nt) || !bool.TryParse(nt, out var parsed) || parsed;
                await host.SearchAsync(query, newTab, ct);
                return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded, $"Searched for \"{query}\".");
            }

            case AgentActionAllowlist.SwitchTab:
            {
                string tab = step.Parameters["tab"];
                bool ok = await host.SwitchTabAsync(tab, ct);
                return ok
                    ? new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded, $"Switched to tab '{tab}'.")
                    : new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Failed, $"No open tab matched '{tab}'.");
            }

            case AgentActionAllowlist.CloseTab:
            {
                string tab = step.Parameters["tab"];
                bool ok = await host.CloseTabAsync(tab, ct);
                return ok
                    ? new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded, $"Closed tab '{tab}'.")
                    : new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Failed, $"No open tab matched '{tab}'.");
            }

            case AgentActionAllowlist.ExtractPageContent:
            {
                string? tab = step.Parameters.GetValueOrDefault("tab");
                var ctx = await host.ExtractPageContextAsync(tab, ct);
                if (ctx is null)
                    return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Failed, "No webpage content available to extract.");

                string note = ctx.PotentialPromptInjectionDetected ? " (Prompt injection warning flagged!)" : string.Empty;
                return new AgentActionResult(
                    step.StepId, step.ActionId, ActionExecutionStatus.Succeeded,
                    $"Extracted {ctx.ExtractedCharCount:N0} chars from \"{ctx.Title}\"{note}.",
                    ctx.MainText);
            }

            case AgentActionAllowlist.CompareTabs:
            {
                string goal = step.Parameters.GetValueOrDefault("query", "Compare these open tabs.");
                var openTabs = host.GetOpenTabs().Where(t => !t.IsInternal).Take(5).ToList();
                var contexts = new List<PageContext>();
                foreach (var t in openTabs)
                {
                    var ctx = await host.ExtractPageContextAsync(t.TabId, ct);
                    if (ctx is not null)
                        contexts.Add(ctx);
                }

                var comparison = await _researchService.CompareTabsAsync(goal, contexts, ct);
                if (!string.IsNullOrWhiteSpace(comparison.ErrorMessage))
                    return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Failed, comparison.ErrorMessage, Error: comparison.ErrorMessage);

                return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded,
                    $"Compared {contexts.Count} tab(s).", comparison.SummaryMarkdown);
            }

            case AgentActionAllowlist.CreateResearchNote:
            {
                string title = step.Parameters["title"];
                string content = step.Parameters["content"];
                string? tags = step.Parameters.GetValueOrDefault("tags");
                await _noteRepository.AddAsync(new SavedResearchNote
                {
                    Title = title,
                    ContentMarkdown = content,
                    Tags = tags
                }, ct);
                return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded, $"Saved research note \"{title}\".");
            }

            case AgentActionAllowlist.AddBookmark:
            {
                string url = step.Parameters["url"];
                string? title = step.Parameters.GetValueOrDefault("title");
                await host.AddBookmarkAsync(url, title, ct);
                return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded, $"Bookmarked {url}.");
            }

            case AgentActionAllowlist.ScrollPage:
            {
                string dir = step.Parameters["direction"].ToLowerInvariant();
                await host.ScrollActivePageAsync(dir, ct);
                return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded, $"Scrolled {dir}.");
            }

            case AgentActionAllowlist.HighlightText:
            {
                string text = step.Parameters["text"];
                int count = await host.HighlightTextOnActivePageAsync(text, ct);
                return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Succeeded, $"Highlighted {count} match(es) for \"{text}\".");
            }

            default:
                return new AgentActionResult(step.StepId, step.ActionId, ActionExecutionStatus.Blocked, "Action is not permitted.");
        }
    }

    private async Task LogAuditAsync(string sessionId, AgentActionRequest step, ActionPermissionLevel level, ActionExecutionStatus status, string? error)
    {
        try
        {
            await _auditRepository.AddAsync(new AgentActionAudit
            {
                SessionId = sessionId,
                ActionId = step.ActionId,
                Summary = step.Description,
                PermissionLevel = level,
                Status = status,
                ErrorMessage = error
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist agent audit record");
        }
    }
}
