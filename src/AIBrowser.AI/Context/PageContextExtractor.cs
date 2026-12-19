using System.Text.Json;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Core.Security;
using AIBrowser.Shared.Constants;
using AIBrowser.Shared.Extensions;

namespace AIBrowser.AI.Context;

public sealed class PageContextExtractor : IPageContextExtractor
{
    // Safe read-only extraction script: excludes password fields, hidden inputs, scripts, styles, nav/footer boilerplate.
    private const string ExtractionScript = """
        (() => {
          try {
            const selection = (window.getSelection ? window.getSelection().toString() : '').trim();
            const headings = Array.from(document.querySelectorAll('h1, h2, h3'))
              .map(h => (h.innerText || '').trim())
              .filter(t => t.length > 0 && t.length < 200)
              .slice(0, 30);

            const mainRoot = document.querySelector('main, article, [role="main"]') || document.body;
            const clone = mainRoot ? mainRoot.cloneNode(true) : null;
            let text = '';
            if (clone) {
              clone.querySelectorAll('script, style, noscript, svg, iframe, nav, footer, aside, input, textarea, select, button, [hidden], [aria-hidden="true"], input[type="password"]').forEach(el => el.remove());
              text = (clone.innerText || clone.textContent || '');
            }

            const links = Array.from((mainRoot || document).querySelectorAll('a[href]'))
              .map(a => ({ text: (a.innerText || '').trim().slice(0, 120), url: a.href }))
              .filter(l => l.text.length > 0 && /^https?:\/\//i.test(l.url))
              .slice(0, 20);

            return JSON.stringify({ title: document.title || '', url: location.href || '', selection, headings, text, links });
          } catch (e) {
            return JSON.stringify({ title: document.title || '', url: location.href || '', selection: '', headings: [], text: '', links: [] });
          }
        })()
        """;

    public string GetExtractionScript() => ExtractionScript;

    public Task<PageContext> ExtractFromScriptResultAsync(
        string url,
        string title,
        string? rawJsonPayload,
        int maxChars = AppConstants.DefaultMaxContextChars,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (maxChars <= 0)
            maxChars = AppConstants.DefaultMaxContextChars;

        string extractedTitle = title;
        string extractedUrl = url;
        string rawText = string.Empty;
        string selectedText = string.Empty;
        var headings = new List<string>();
        var links = new List<PageLink>();

        if (!string.IsNullOrWhiteSpace(rawJsonPayload))
        {
            string json = rawJsonPayload.Trim();
            // WebView2 ExecuteScriptAsync returns a JSON-encoded string literal for JS strings.
            if (json.StartsWith('"') && json.EndsWith('"'))
            {
                try { json = JsonSerializer.Deserialize<string>(json) ?? json; } catch { }
            }

            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.TryGetProperty("title", out var t) && !string.IsNullOrWhiteSpace(t.GetString()))
                    extractedTitle = t.GetString()!;
                if (root.TryGetProperty("url", out var u) && !string.IsNullOrWhiteSpace(u.GetString()))
                    extractedUrl = u.GetString()!;
                if (root.TryGetProperty("text", out var txt))
                    rawText = txt.GetString() ?? string.Empty;
                if (root.TryGetProperty("selection", out var sel))
                    selectedText = sel.GetString() ?? string.Empty;
                if (root.TryGetProperty("headings", out var hs) && hs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var h in hs.EnumerateArray())
                    {
                        var val = h.GetString();
                        if (!string.IsNullOrWhiteSpace(val))
                            headings.Add(val.Trim());
                    }
                }
                if (root.TryGetProperty("links", out var ls) && ls.ValueKind == JsonValueKind.Array)
                {
                    foreach (var l in ls.EnumerateArray())
                    {
                        string lt = l.TryGetProperty("text", out var tx) ? tx.GetString() ?? "" : "";
                        string lu = l.TryGetProperty("url", out var ur) ? ur.GetString() ?? "" : "";
                        if (!string.IsNullOrWhiteSpace(lt) && UrlValidator.IsSafeNavigationUri(lu, out _))
                            links.Add(new PageLink(lt, lu));
                    }
                }
            }
            catch
            {
                rawText = rawJsonPayload;
            }
        }

        // Normalize and deduplicate repeated lines
        string cleanedText = DeduplicateLines(rawText.NormalizeWhitespace());
        string cleanedSelection = selectedText.NormalizeWhitespace();
        int originalChars = cleanedText.Length;

        // Sensitive data filtering (API keys, JWTs, bearer tokens, password literals)
        var textFilter = SensitiveDataFilter.FilterPageText(cleanedText);
        var selFilter = SensitiveDataFilter.FilterPageText(cleanedSelection);
        bool hadSensitive = textFilter.WasFiltered || selFilter.WasFiltered;

        // Prompt injection scan (supplementary signal; deterministic enforcement still applies)
        var injScan = PromptInjectionDetector.Scan(textFilter.FilteredText + "\n" + selFilter.FilteredText);

        // Enforce character/token budget
        bool truncated = false;
        string finalText = textFilter.FilteredText;
        if (finalText.Length > maxChars)
        {
            finalText = finalText.Truncate(maxChars, "\n[...content truncated to fit AI context budget]");
            truncated = true;
        }

        string finalSelection = selFilter.FilteredText.Truncate(Math.Min(4000, maxChars / 2));

        var ctx = new PageContext
        {
            Url = extractedUrl,
            Title = extractedTitle,
            MainText = finalText,
            SelectedText = finalSelection,
            Headings = headings,
            Links = links,
            WasTruncated = truncated,
            HadSensitiveDataFiltered = hadSensitive,
            PotentialPromptInjectionDetected = injScan.Detected,
            InjectionIndicators = injScan.Indicators,
            OriginalCharCount = originalChars
        };

        return Task.FromResult(ctx);
    }

    private static string DeduplicateLines(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var output = new List<string>();
        foreach (var rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
                continue;

            // Keep short unique lines only once if identical long blocks repeat
            if (line.Length > 20 && !seen.Add(line))
                continue;

            output.Add(line);
        }
        return string.Join('\n', output);
    }
}
