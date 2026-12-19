using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using AIBrowser.AI.OpenAI;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Shared.Constants;

namespace AIBrowser.AI.AzureOpenAI;

public sealed class AzureOpenAIProvider : IAIProvider
{
    public const string SecretKeyName = "azure_openai.api_key";

    private readonly HttpClient _http;
    private readonly ISettingsService _settings;
    private readonly ICredentialVault _vault;

    public AIProviderType ProviderType => AIProviderType.AzureOpenAI;
    public string DisplayName => "Azure OpenAI (Cloud)";
    public bool IsLocal => false;

    public AzureOpenAIProvider(HttpClient http, ISettingsService settings, ICredentialVault vault)
    {
        _http = http;
        _settings = settings;
        _vault = vault;
    }

    public async Task<AIProviderStatus> CheckAvailabilityAsync(CancellationToken ct = default)
    {
        string endpoint = (_settings.Get(SettingKeys.AzureEndpoint, string.Empty) ?? string.Empty).Trim();
        string deployment = (_settings.Get(SettingKeys.AzureDeployment, string.Empty) ?? string.Empty).Trim();
        string? apiKey = await _vault.GetSecretAsync(SecretKeyName, ct);

        if (string.IsNullOrWhiteSpace(endpoint) || !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https")
        {
            return new AIProviderStatus(ProviderType, false, "Azure OpenAI endpoint must be configured with a valid HTTPS URL.", []);
        }

        if (string.IsNullOrWhiteSpace(deployment))
        {
            return new AIProviderStatus(ProviderType, false, "Azure OpenAI deployment name is required.", []);
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new AIProviderStatus(ProviderType, false, "Azure OpenAI API key is not configured. Add it in Settings > AI.", []);
        }

        return new AIProviderStatus(
            ProviderType,
            true,
            $"Azure OpenAI configured (deployment: {deployment}).",
            [new AIModelInfo(deployment, deployment, ProviderType)]);
    }

    public Task<IReadOnlyList<AIModelInfo>> ListModelsAsync(CancellationToken ct = default)
    {
        string deployment = _settings.Get(SettingKeys.AzureDeployment, string.Empty).Trim();
        IReadOnlyList<AIModelInfo> list = string.IsNullOrWhiteSpace(deployment)
            ? []
            : [new AIModelInfo(deployment, deployment, ProviderType)];
        return Task.FromResult(list);
    }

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
        string endpoint = _settings.Get(SettingKeys.AzureEndpoint, string.Empty).Trim().TrimEnd('/');
        string deployment = string.IsNullOrWhiteSpace(request.Model)
            ? _settings.Get(SettingKeys.AzureDeployment, string.Empty).Trim()
            : request.Model;
        string apiVersion = _settings.Get(SettingKeys.AzureApiVersion, AppConstants.DefaultAzureApiVersion).Trim();
        string? apiKey = await _vault.GetSecretAsync(SecretKeyName, ct);

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deployment) || string.IsNullOrWhiteSpace(apiKey))
        {
            yield return new AIStreamChunk(string.Empty, true, "Azure OpenAI endpoint, deployment name, or API key is missing.");
            yield break;
        }

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https")
        {
            yield return new AIStreamChunk(string.Empty, true, "Azure OpenAI endpoint must use HTTPS.");
            yield break;
        }

        string url = $"{endpoint}/openai/deployments/{Uri.EscapeDataString(deployment)}/chat/completions?api-version={Uri.EscapeDataString(apiVersion)}";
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

        var body = new { stream = true, temperature = request.Temperature, messages };
        using var httpReq = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        httpReq.Headers.Add("api-key", apiKey);

        HttpResponseMessage? response = null;
        string? setupError = null;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(AppConstants.DefaultRequestTimeoutSeconds));

        try
        {
            response = await _http.SendAsync(httpReq, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                setupError = $"Azure OpenAI returned HTTP {(int)response.StatusCode}. Verify endpoint, deployment name, API version, and key.";
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            setupError = "Generation stopped by user.";
        }
        catch (Exception ex)
        {
            setupError = $"Azure OpenAI request failed: {ex.Message}";
        }

        if (setupError is not null || response is null)
        {
            response?.Dispose();
            yield return new AIStreamChunk(string.Empty, true, setupError ?? "Azure OpenAI error.");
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

                string delta = OpenAIProvider.ParseSseDelta(data);
                if (!string.IsNullOrEmpty(delta))
                    yield return new AIStreamChunk(delta, false);
            }
        }

        yield return new AIStreamChunk(string.Empty, true);
    }
}
