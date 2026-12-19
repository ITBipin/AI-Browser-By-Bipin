using System.Diagnostics;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Shared.Constants;

namespace AIBrowser.AI.OpenAI;

public sealed class OpenAIProvider : IAIProvider
{
    public const string SecretKeyName = "openai.api_key";

    private readonly HttpClient _http;
    private readonly ISettingsService _settings;
    private readonly ICredentialVault _vault;

    public AIProviderType ProviderType => AIProviderType.OpenAI;
    public string DisplayName => "OpenAI (Cloud)";
    public bool IsLocal => false;

    public static IReadOnlyList<AIModelInfo> DefaultModels { get; } =
    [
        new("gpt-4o-mini", "gpt-4o-mini (Fast & Affordable)", AIProviderType.OpenAI),
        new("gpt-4o", "gpt-4o (High Quality)", AIProviderType.OpenAI),
        new("gpt-4.1-mini", "gpt-4.1-mini", AIProviderType.OpenAI),
        new("gpt-4.1", "gpt-4.1", AIProviderType.OpenAI)
    ];

    public OpenAIProvider(HttpClient http, ISettingsService settings, ICredentialVault vault)
    {
        _http = http;
        _settings = settings;
        _vault = vault;
    }

    public string GetEndpoint()
    {
        string ep = _settings.Get(SettingKeys.OpenAIEndpoint, AppConstants.DefaultOpenAIEndpoint).Trim();
        return string.IsNullOrWhiteSpace(ep) ? AppConstants.DefaultOpenAIEndpoint : ep.TrimEnd('/');
    }

    public async Task<AIProviderStatus> CheckAvailabilityAsync(CancellationToken ct = default)
    {
        string? apiKey = await _vault.GetSecretAsync(SecretKeyName, ct);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new AIProviderStatus(
                ProviderType,
                false,
                "OpenAI API key is not configured. Add it in Settings > AI (stored encrypted with Windows DPAPI).",
                DefaultModels,
                "https://platform.openai.com/api-keys");
        }

        string endpoint = GetEndpoint();
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https")
        {
            return new AIProviderStatus(
                ProviderType,
                false,
                "OpenAI endpoint must be a valid HTTPS URL.",
                DefaultModels);
        }

        return new AIProviderStatus(
            ProviderType,
            true,
            "OpenAI is configured and ready (API key stored securely).",
            DefaultModels);
    }

    public Task<IReadOnlyList<AIModelInfo>> ListModelsAsync(CancellationToken ct = default) =>
        Task.FromResult(DefaultModels);

    public async Task<AIChatResponse> ChatAsync(AIChatRequest request, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var sb = new StringBuilder();
        string? err = null;

        await foreach (var chunk in StreamChatAsync(request, ct))
        {
            if (!string.IsNullOrEmpty(chunk.Error))
            {
                err = chunk.Error;
                break;
            }
            sb.Append(chunk.Delta);
        }

        sw.Stop();
        return err is null
            ? new AIChatResponse(true, sb.ToString(), request.Model, Elapsed: sw.Elapsed)
            : new AIChatResponse(false, sb.ToString(), request.Model, err, Elapsed: sw.Elapsed);
    }

    public async IAsyncEnumerable<AIStreamChunk> StreamChatAsync(
        AIChatRequest request,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        string? apiKey = await _vault.GetSecretAsync(SecretKeyName, ct);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            yield return new AIStreamChunk(string.Empty, true, "OpenAI API key is missing. Configure it in Settings > AI.");
            yield break;
        }

        string model = string.IsNullOrWhiteSpace(request.Model)
            ? _settings.Get(SettingKeys.OpenAIModel, "gpt-4o-mini")
            : request.Model;

        string endpoint = GetEndpoint();
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https")
        {
            yield return new AIStreamChunk(string.Empty, true, "Invalid OpenAI HTTPS endpoint.");
            yield break;
        }

        var messages = new List<object>();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            messages.Add(new { role = "system", content = request.SystemPrompt });
        foreach (var m in request.Messages)
        {
            messages.Add(new
            {
                role = m.Role switch
                {
                    AIMessageRole.System => "system",
                    AIMessageRole.Assistant => "assistant",
                    _ => "user"
                },
                content = m.Content
            });
        }

        var bodyObj = new
        {
            model,
            stream = true,
            temperature = request.Temperature,
            messages
        };

        using var httpReq = new HttpRequestMessage(HttpMethod.Post, $"{endpoint}/chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(bodyObj), Encoding.UTF8, "application/json")
        };
        httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        HttpResponseMessage? response = null;
        string? setupError = null;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(AppConstants.DefaultRequestTimeoutSeconds));

        try
        {
            response = await _http.SendAsync(httpReq, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                setupError = $"OpenAI API returned HTTP {(int)response.StatusCode}. Verify your API key, endpoint, and model.";
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            setupError = "Generation stopped by user.";
        }
        catch (Exception ex)
        {
            setupError = $"OpenAI request failed: {ex.Message}";
        }

        if (setupError is not null || response is null)
        {
            response?.Dispose();
            yield return new AIStreamChunk(string.Empty, true, setupError ?? "OpenAI error.");
            yield break;
        }

        using (response)
        await using (var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token))
        using (var reader = new StreamReader(stream))
        {
            while (await reader.ReadLineAsync(timeoutCts.Token) is { } line)
            {
                if (ct.IsCancellationRequested)
                {
                    yield return new AIStreamChunk(string.Empty, true, "Generation stopped.");
                    yield break;
                }

                if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data:", StringComparison.Ordinal))
                    continue;

                string data = line[5..].Trim();
                if (data == "[DONE]")
                {
                    yield return new AIStreamChunk(string.Empty, true);
                    yield break;
                }

                string delta = ParseSseDelta(data);
                if (!string.IsNullOrEmpty(delta))
                    yield return new AIStreamChunk(delta, false);
            }
        }

        yield return new AIStreamChunk(string.Empty, true);
    }

    internal static string ParseSseDelta(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0)
            {
                var first = choices[0];
                if (first.TryGetProperty("delta", out var d) &&
                    d.TryGetProperty("content", out var c) &&
                    c.ValueKind == JsonValueKind.String)
                {
                    return c.GetString() ?? string.Empty;
                }
            }
        }
        catch { /* ignore malformed keep-alive chunk */ }
        return string.Empty;
    }
}
