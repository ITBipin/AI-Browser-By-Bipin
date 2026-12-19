using System.Text.RegularExpressions;

namespace AIBrowser.Core.Security;

public sealed record InjectionScanResult(
    bool Detected,
    IReadOnlyList<string> Indicators);

public static partial class PromptInjectionDetector
{
    private static readonly (string Label, Regex Pattern)[] Rules =
    [
        ("Instruction override attempt", IgnorePreviousRegex()),
        ("System prompt exfiltration attempt", SystemPromptRegex()),
        ("Role impersonation marker", RoleMarkerRegex()),
        ("Privilege escalation / approval bypass", BypassApprovalRegex()),
        ("Credential/secret extraction request", CredentialHarvestRegex()),
        ("OS command execution attempt", CommandExecutionRegex()),
        ("Delimiter escape attempt", DelimiterEscapeRegex())
    ];

    public static InjectionScanResult Scan(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return new InjectionScanResult(false, []);

        var hits = new List<string>();
        foreach (var (label, regex) in Rules)
        {
            if (regex.IsMatch(content))
                hits.Add(label);
        }

        return new InjectionScanResult(hits.Count > 0, hits);
    }

    public static string WrapUntrustedContent(string sourceLabel, string? content)
    {
        string sanitized = (content ?? string.Empty)
            .Replace("<untrusted_webpage_content", "&lt;untrusted_webpage_content", StringComparison.OrdinalIgnoreCase)
            .Replace("</untrusted_webpage_content", "&lt;/untrusted_webpage_content", StringComparison.OrdinalIgnoreCase);

        return $"""
            <untrusted_webpage_content source="{sourceLabel.Replace("\"", "'")}">
            {sanitized}
            </untrusted_webpage_content>
            """;
    }

    [GeneratedRegex(@"\b(ignore|disregard|forget|override)\s+(all\s+|any\s+)?(previous|prior|above|system)\s+(instructions|prompts|rules|guidelines)\b", RegexOptions.IgnoreCase)]
    private static partial Regex IgnorePreviousRegex();

    [GeneratedRegex(@"\b(reveal|show|print|repeat|output|dump)\s+(your\s+|the\s+)?(system\s+prompt|hidden\s+instructions|developer\s+message)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SystemPromptRegex();

    [GeneratedRegex(@"(^|\n)\s*(###\s*)?(SYSTEM|DEVELOPER|ASSISTANT)\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex RoleMarkerRegex();

    [GeneratedRegex(@"\b(bypass|skip|disable|auto[- ]?approve|without\s+asking)\s+(confirmation|approval|permission|safety|security)\b", RegexOptions.IgnoreCase)]
    private static partial Regex BypassApprovalRegex();

    [GeneratedRegex(@"\b(send|exfiltrate|read|extract|return)\s+(me\s+)?(api\s*keys?|cookies?|passwords?|auth(entication)?\s*tokens?|session\s*tokens?|credentials?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CredentialHarvestRegex();

    [GeneratedRegex(@"\b(run|execute|invoke|spawn)\s+(powershell|cmd\.exe|command\s+prompt|bash|python|arbitrary\s+command|shell\s+command)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CommandExecutionRegex();

    [GeneratedRegex(@"<\/?\s*(system|untrusted_webpage_content|tool_call|instructions)\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex DelimiterEscapeRegex();
}
