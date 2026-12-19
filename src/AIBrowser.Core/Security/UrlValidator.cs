using System.Text.RegularExpressions;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Models;
using AIBrowser.Shared.Constants;
using AIBrowser.Shared.DTOs;

namespace AIBrowser.Core.Security;

public static partial class UrlValidator
{
    private static readonly HashSet<string> AllowedSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "http", "https", "aibrowser", "about"
    };

    private static readonly HashSet<string> BlockedSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "javascript", "vbscript", "file", "data", "blob", "ms-msdt", "ms-settings",
        "shell", "cmd", "powershell", "regedit", "search-ms", "ms-appinstaller"
    };

    private static readonly HashSet<string> DangerousExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".msi", ".msix", ".bat", ".cmd", ".ps1", ".vbs", ".vbe", ".js", ".jse",
        ".wsf", ".wsh", ".scr", ".com", ".pif", ".cpl", ".hta", ".jar", ".lnk", ".reg",
        ".dll", ".sys", ".drv", ".iso", ".img", ".vhd", ".vhdx"
    };

    public static NavigationValidationResult ValidateOrBuildSearch(string? rawInput, SearchEngineInfo searchEngine)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return new NavigationValidationResult(true, false, AppConstants.NewTabUrl, null, SecurityState.Internal);
        }

        string input = rawInput.Trim();

        // Check for internal browser pages
        if (input.StartsWith("aibrowser://", StringComparison.OrdinalIgnoreCase) ||
            input.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
        {
            return new NavigationValidationResult(true, false, input.ToLowerInvariant(), null, SecurityState.Internal);
        }

        // Explicitly check dangerous schemes BEFORE treating as search
        var schemeMatch = SchemeRegex().Match(input);
        if (schemeMatch.Success)
        {
            string scheme = schemeMatch.Groups[1].Value;
            if (BlockedSchemes.Contains(scheme))
            {
                return new NavigationValidationResult(
                    false,
                    false,
                    string.Empty,
                    $"Scheme '{scheme}:' is blocked for security reasons.",
                    SecurityState.Insecure);
            }

            if (AllowedSchemes.Contains(scheme))
            {
                if (Uri.TryCreate(input, UriKind.Absolute, out var absoluteUri))
                {
                    var sec = absoluteUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)
                        ? SecurityState.Secure
                        : absoluteUri.Scheme.Equals("aibrowser", StringComparison.OrdinalIgnoreCase)
                            ? SecurityState.Internal
                            : SecurityState.Insecure;

                    return new NavigationValidationResult(true, false, absoluteUri.AbsoluteUri, null, sec);
                }

                return new NavigationValidationResult(false, false, string.Empty, "The URL format is invalid.");
            }

            // Unknown external protocol — block by default
            if (!input.Contains(' ') && input.Contains("://"))
            {
                return new NavigationValidationResult(
                    false,
                    false,
                    string.Empty,
                    $"External protocol '{scheme}:' is restricted.",
                    SecurityState.Insecure);
            }
        }

        // Localhost or IP address check
        if (LocalhostRegex().IsMatch(input))
        {
            string candidate = $"http://{input}";
            if (Uri.TryCreate(candidate, UriKind.Absolute, out var localUri))
            {
                return new NavigationValidationResult(true, false, localUri.AbsoluteUri, null, SecurityState.Insecure);
            }
        }

        // Looks like a domain name (no spaces, has dot, valid TLD or host)
        if (!input.Contains(' ') && DomainLikeRegex().IsMatch(input))
        {
            string candidate = $"https://{input}";
            if (Uri.TryCreate(candidate, UriKind.Absolute, out var domainUri) &&
                !string.IsNullOrWhiteSpace(domainUri.Host) &&
                domainUri.Host.Contains('.'))
            {
                return new NavigationValidationResult(true, false, domainUri.AbsoluteUri, null, SecurityState.Secure);
            }
        }

        // Otherwise treat as a search query
        return new NavigationValidationResult(
            true,
            true,
            searchEngine.BuildSearchUrl(input),
            null,
            SecurityState.Secure);
    }

    public static bool IsSafeNavigationUri(string? url, out string? reason)
    {
        reason = null;
        if (string.IsNullOrWhiteSpace(url))
        {
            reason = "URL is empty.";
            return false;
        }

        if (url.StartsWith("aibrowser://", StringComparison.OrdinalIgnoreCase) ||
            url.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            reason = "URL is malformed.";
            return false;
        }

        if (BlockedSchemes.Contains(uri.Scheme))
        {
            reason = $"Protocol '{uri.Scheme}:' is blocked for security.";
            return false;
        }

        if (!AllowedSchemes.Contains(uri.Scheme))
        {
            reason = $"External protocol '{uri.Scheme}:' is not allowed.";
            return false;
        }

        return true;
    }

    public static bool IsDangerousDownloadExtension(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        string ext = Path.GetExtension(fileName);
        return DangerousExtensions.Contains(ext);
    }

    public static SecurityState EvaluateSecurityState(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            url.StartsWith("aibrowser://", StringComparison.OrdinalIgnoreCase) ||
            url.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
            return SecurityState.Internal;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return SecurityState.Unknown;

        return uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)
            ? SecurityState.Secure
            : SecurityState.Insecure;
    }

    [GeneratedRegex(@"^([a-zA-Z][a-zA-Z0-9+\-.]*):(.*)$")]
    private static partial Regex SchemeRegex();

    [GeneratedRegex(@"^(localhost|127\.0\.0\.1|\d{1,3}(\.\d{1,3}){3})(:\d{1,5})?(/.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex LocalhostRegex();

    [GeneratedRegex(@"^([a-zA-Z0-9\-]+\.)+[a-zA-Z]{2,}(:\d{1,5})?(/.*)?$")]
    private static partial Regex DomainLikeRegex();
}
