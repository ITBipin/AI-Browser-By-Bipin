using System.Text.RegularExpressions;

namespace AIBrowser.Core.Security;

public sealed record SensitiveFilterResult(string FilteredText, bool WasFiltered);

public static partial class SensitiveDataFilter
{
    public static SensitiveFilterResult FilterPageText(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return new SensitiveFilterResult(string.Empty, false);

        bool filtered = false;
        string result = input;

        result = Apply(result, OpenAIKeyRegex(), "[REDACTED_API_KEY]", ref filtered);
        result = Apply(result, BearerTokenRegex(), "Bearer [REDACTED_TOKEN]", ref filtered);
        result = Apply(result, AwsKeyRegex(), "[REDACTED_AWS_KEY]", ref filtered);
        result = Apply(result, JwtRegex(), "[REDACTED_JWT]", ref filtered);
        result = Apply(result, PasswordAssignmentRegex(), "$1=[REDACTED_PASSWORD]", ref filtered);
        result = Apply(result, CookieHeaderRegex(), "$1: [REDACTED_COOKIE]", ref filtered);

        return new SensitiveFilterResult(result, filtered);
    }

    public static string RedactSecrets(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        return FilterPageText(text).FilteredText;
    }

    private static string Apply(string text, Regex regex, string replacement, ref bool filtered)
    {
        string updated = regex.Replace(text, replacement);
        if (!string.Equals(updated, text, StringComparison.Ordinal))
            filtered = true;
        return updated;
    }

    [GeneratedRegex(@"\bsk-[A-Za-z0-9_\-]{16,}\b")]
    private static partial Regex OpenAIKeyRegex();

    [GeneratedRegex(@"\bBearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase)]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"\bAKIA[0-9A-Z]{16}\b")]
    private static partial Regex AwsKeyRegex();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{10,}\b")]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"(?i)\b(password|passwd|pwd|api[_-]?key|client[_-]?secret|access[_-]?token)\s*[:=]\s*[""']?[^\s""'&,;]{6,}[""']?")]
    private static partial Regex PasswordAssignmentRegex();

    [GeneratedRegex(@"(?i)\b(cookie|set-cookie|authorization)\s*:\s*[^\r\n]{6,}")]
    private static partial Regex CookieHeaderRegex();
}
