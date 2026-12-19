using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Shared.Constants;
using Microsoft.Extensions.Logging;

namespace AIBrowser.AI.Ollama;

public sealed class OllamaProvider : IAIProvider
{
    private readonly HttpClient _http;
    private readonly ISettingsService _settings;
    private readonly ILogger<OllamaProvider> _logger;

    public AIProviderType ProviderType => AIProviderType.Ollama;
    public string DisplayName => "Ollama (Local AI)";
    public bool IsLocal => true;

    public OllamaProvider(HttpClient http, ISettingsService settings, ILogger<OllamaProvider> logger)
    {
        _http = http;
        _settings = settings;
        _logger = logger;
    }

    public string GetEndpoint()
    {
        string endpoint = _settings.Get(SettingKeys.OllamaEndpoint, AppConstants.DefaultOllamaEndpoint).Trim();
        return string.IsNullOrWhiteSpace(endpoint) ? AppConstants.DefaultOllamaEndpoint : endpoint.TrimEnd('/');
    }

    public async Task<AIProviderStatus> CheckAvailabilityAsync(CancellationToken ct = default)
    {
        string endpoint = GetEndpoint();
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out _))
        {
            return new AIProviderStatus(
                ProviderType,
                false,
                $"Invalid Ollama endpoint URL: {endpoint}",
                [],
                "https://ollama.com/download");
        }

        try
        {
            var models = await ListModelsAsync(ct);
            if (models.Count == 0)
            {
                return new AIProviderStatus(
                    ProviderType,
                    true,
                    "Ollama is running, but no models are installed yet. Run e.g. 'ollama pull llama3.2:3b' in a terminal.",
                    models,
                    "https://ollama.com/library");
            }

            return new AIProviderStatus(
                ProviderType,
                true,
                $"Ollama connected ({models.Count} model{(models.Count == 1 ? "" : "s")} available).",
                models,
                "https://ollama.com/library");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("Ollama not available at {Endpoint}: {Message}", endpoint, ex.Message);
            return new AIProviderStatus(
                ProviderType,
                false,
                $"Ollama is not reachable at {endpoint}. Install or start Ollama to use local AI. Browsing works normally without it.",
                [],
                "https://ollama.com/download");
        }
    }

    public async Task<IReadOnlyList<AIModelInfo>> ListModelsAsync(CancellationToken ct = default)
    {
        string url = $"{GetEndpoint()}/api/tags";
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

        using var response = await _http.GetAsync(url, timeoutCts.Token);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token);

        var list = new List<AIModelInfo>();
        if (doc.RootElement.TryGetProperty("models", out var modelsArr) && modelsArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in modelsArr.EnumerateArray())
            {
                string name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                string? sizeText = null;
                if (item.TryGetProperty("size", out var s) && s.TryGetInt64(out var bytes) && bytes > 0)
                {
                    sizeText = $"{bytes / (1024d * 1024d * 1024d):F1} GB";
                }

                list.Add(new AIModelInfo(name, name, ProviderType, sizeText, IsLocal: true));
            }
        }

        return list;
    }

    public async Task<AIChatResponse> ChatAsync(AIChatRequest request, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var sb = new StringBuilder();
        string? error = null;

        await foreach (var chunk in StreamChatAsync(request with { Stream = true }, ct))
        {
            if (!string.IsNullOrEmpty(chunk.Error))
            {
                error = chunk.Error;
                break;
            }
            sb.Append(chunk.Delta);
        }

        sw.Stop();
        if (error is not null)
            return new AIChatResponse(false, sb.ToString(), request.Model, error, Elapsed: sw.Elapsed);

        return new AIChatResponse(true, sb.ToString(), request.Model, Elapsed: sw.Elapsed);
    }

    public async IAsyncEnumerable<AIStreamChunk> StreamChatAsync(
        AIChatRequest request,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Model))
        {
            yield return new AIStreamChunk(string.Empty, true, "No Ollama model is selected. Please choose an installed model.");
            yield break;
        }

        string url = $"{GetEndpoint()}/api/chat";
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

        var payload = new
        {
            model = request.Model,
            stream = true,
            messages,
            options = new { temperature = request.Temperature }
        };

        using var httpReq = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };

        HttpResponseMessage? response = null;
        string? setupError = null;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(AppConstants.DefaultRequestTimeoutSeconds));

        try
        {
            response = await _http.SendAsync(httpReq, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync(timeoutCts.Token);
                setupError = response.StatusCode == System.Net.HttpStatusCode.NotFound
                    ? $"Model '{request.Model}' is not available in Ollama. Pull it first or pick another model."
                    : $"Ollama error ({(int)response.StatusCode}): {body}";
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            setupError = "Generation stopped by user.";
        }
        catch (OperationCanceledException)
        {
            setupError = "Ollama request timed out. Try a smaller quantized model or check system load.";
        }
        catch (Exception ex)
        {
            setupError = $"Could not connect to Ollama at {GetEndpoint()}: {ex.Message}";
        }

        if (setupError is not null || response is null)
        {
            response?.Dispose();
            yield return new AIStreamChunk(string.Empty, true, setupError ?? "Unknown Ollama error.");
            yield break;
        }

        using (response)
        await using (var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token))
        using (var reader = new StreamReader(stream))
        {
            while (true)
            {
                if (ct.IsCancellationRequested)
                {
                    yield return new AIStreamChunk(string.Empty, true, "Generation stopped.");
                    yield break;
                }

                string? line;
                string? readError = null;
                try
                {
                    line = await reader.ReadLineAsync(timeoutCts.Token);
                }
                catch (OperationCanceledException)
                {
                    line = null;
                    readError = ct.IsCancellationRequested ? "Generation stopped." : "Ollama stream timed out.";
                }

                if (readError is not null)
                {
                    yield return new AIStreamChunk(string.Empty, true, readError);
                    yield break;
                }

                if (line is null)
                    break;

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                string delta = string.Empty;
                bool done = false;
                string? err = null;

                try
                {
                    using var doc = JsonDocument.Parse(line);
                    if (doc.RootElement.TryGetProperty("error", out var errProp))
                        err = errProp.GetString();
                    if (doc.RootElement.TryGetProperty("message", out var msgProp) &&
                        msgProp.TryGetProperty("content", out var contentProp))
                    {
                        delta = contentProp.GetString() ?? string.Empty;
                    }
                    if (doc.RootElement.TryGetProperty("done", out var doneProp))
                        done = doneProp.GetBoolean();
                }
                catch
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(err))
                {
                    yield return new AIStreamChunk(string.Empty, true, err);
                    yield break;
                }

                if (!string.IsNullOrEmpty(delta) || done)
                    yield return new AIStreamChunk(delta, done);

                if (done)
                    yield break;
            }
        }
    }
}
