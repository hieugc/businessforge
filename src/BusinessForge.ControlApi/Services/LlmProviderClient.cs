using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace BusinessForge.ControlApi.Services;

public enum LlmProviderKind { OpenAI, Anthropic, Gemini, Groq }

public sealed record LlmProviderConfig(
    LlmProviderKind Provider,
    string ModelId,
    string ApiKeyEnvVar,
    TimeSpan Timeout,
    int MaxRetries,
    decimal InputCostPer1K,
    decimal OutputCostPer1K,
    int MaxContextTokens,
    bool SupportsStructuredOutput);

public sealed record LlmCompletionRequest(string SystemPrompt, string UserPrompt, int MaxOutputTokens = 1024);

public sealed record LlmCompletionResult(
    bool Succeeded,
    string? ErrorCode,
    string? ErrorMessage,
    string OutputText,
    int PromptTokens,
    int CompletionTokens,
    string TokenSource,
    decimal EstimatedCostUsd,
    long DurationMs,
    int TotalTokens = 0);

public interface ILlmProviderClient
{
    IReadOnlyList<LlmProviderConfig> GetDefaultCatalog();
    Task<LlmCompletionResult> CompleteAsync(LlmProviderConfig config, LlmCompletionRequest request, CancellationToken ct);
}

public sealed class HttpLlmProviderClient(HttpClient http, IConfiguration configuration) : ILlmProviderClient
{
    private static readonly LlmProviderConfig[] DefaultCatalog =
    [
        new(LlmProviderKind.OpenAI, "gpt-4o-mini", "OPENAI_API_KEY", TimeSpan.FromSeconds(30), 2, 0.00015m, 0.0006m, 128000, true),
        new(LlmProviderKind.Anthropic, "claude-3-5-haiku-latest", "ANTHROPIC_API_KEY", TimeSpan.FromSeconds(30), 2, 0.0008m, 0.004m, 200000, true),
        new(LlmProviderKind.Gemini, "gemini-3.5-flash-lite", "GEMINI_API_KEY", TimeSpan.FromSeconds(30), 2, 0.0001m, 0.0004m, 1000000, true),
        new(LlmProviderKind.Groq, "llama-3.3-70b-versatile", "GROQ_API_KEY", TimeSpan.FromSeconds(30), 2, 0.00059m, 0.00079m, 131072, true),
    ];

    public IReadOnlyList<LlmProviderConfig> GetDefaultCatalog() => DefaultCatalog;

    public async Task<LlmCompletionResult> CompleteAsync(LlmProviderConfig config, LlmCompletionRequest request, CancellationToken ct)
    {
        var started = DateTimeOffset.UtcNow;
        var apiKey = configuration[config.ApiKeyEnvVar] ?? Environment.GetEnvironmentVariable(config.ApiKeyEnvVar);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new LlmCompletionResult(
                false, "MissingCredentials",
                $"Environment variable '{config.ApiKeyEnvVar}' is not configured for {config.Provider}.",
                string.Empty, 0, 0, "ProviderReported", 0m, 0);
        }

        Exception? lastException = null;
        for (var attempt = 0; attempt <= Math.Max(0, config.MaxRetries); attempt++)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(config.Timeout);
            try
            {
                using var httpReq = BuildRequest(config, apiKey, request);
                using var resp = await http.SendAsync(httpReq, timeoutCts.Token);
                if (resp.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable && attempt < config.MaxRetries)
                {
                    await Task.Delay(ComputeRetryDelay(resp, attempt), ct);
                    continue;
                }
                var body = await resp.Content.ReadAsStringAsync(timeoutCts.Token);
                var elapsed = (long)(DateTimeOffset.UtcNow - started).TotalMilliseconds;
                if (!resp.IsSuccessStatusCode)
                {
                    return new LlmCompletionResult(
                        false, $"Http{(int)resp.StatusCode}",
                        $"Provider {config.Provider} returned HTTP {(int)resp.StatusCode}.",
                        string.Empty, 0, 0, "ProviderReported", 0m, elapsed);
                }
                return ParseSuccess(config, body, elapsed);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                lastException = new TimeoutException($"Request to {config.Provider} timed out after {config.Timeout.TotalSeconds}s.");
            }
            catch (HttpRequestException ex)
            {
                lastException = ex;
            }
            catch (JsonException)
            {
                var elapsed = (long)(DateTimeOffset.UtcNow - started).TotalMilliseconds;
                return new LlmCompletionResult(
                    false, "InvalidResponse",
                    $"Provider {config.Provider} returned malformed JSON.",
                    string.Empty, 0, 0, "ProviderReported", 0m, elapsed);
            }
        }

        var totalMs = (long)(DateTimeOffset.UtcNow - started).TotalMilliseconds;
        return new LlmCompletionResult(false, "ProviderUnavailable", lastException?.Message ?? "Request failed.", string.Empty, 0, 0, "ProviderReported", 0m, totalMs);
    }

    private static TimeSpan ComputeRetryDelay(HttpResponseMessage resp, int attempt)
    {
        var retryAfter = resp.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta && delta > TimeSpan.Zero)
            return delta <= TimeSpan.FromSeconds(15) ? delta : TimeSpan.FromSeconds(15);
        if (retryAfter?.Date is { } date)
        {
            var until = date - DateTimeOffset.UtcNow;
            if (until > TimeSpan.Zero)
                return until <= TimeSpan.FromSeconds(15) ? until : TimeSpan.FromSeconds(15);
        }
        return TimeSpan.FromMilliseconds(50 * (attempt + 1));
    }

    private static HttpRequestMessage BuildRequest(LlmProviderConfig cfg, string apiKey, LlmCompletionRequest req)
    {
        if (cfg.Provider is LlmProviderKind.OpenAI or LlmProviderKind.Groq)
        {
            var endpoint = cfg.Provider == LlmProviderKind.Groq
                ? "https://api.groq.com/openai/v1/chat/completions"
                : "https://api.openai.com/v1/chat/completions";
            var msg = new HttpRequestMessage(HttpMethod.Post, endpoint);
            msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            msg.Content = JsonContent(new
            {
                model = cfg.ModelId,
                max_tokens = req.MaxOutputTokens,
                messages = new object[]
                {
                    new { role = "system", content = req.SystemPrompt },
                    new { role = "user", content = req.UserPrompt }
                }
            });
            return msg;
        }
        if (cfg.Provider == LlmProviderKind.Anthropic)
        {
            var msg = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
            msg.Headers.Add("x-api-key", apiKey);
            msg.Headers.Add("anthropic-version", "2023-06-01");
            msg.Content = JsonContent(new
            {
                model = cfg.ModelId,
                max_tokens = req.MaxOutputTokens,
                system = req.SystemPrompt,
                messages = new object[] { new { role = "user", content = req.UserPrompt } }
            });
            return msg;
        }
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(cfg.ModelId)}:generateContent";
        var gemMsg = new HttpRequestMessage(HttpMethod.Post, url);
        gemMsg.Headers.Add("x-goog-api-key", apiKey);
        gemMsg.Content = JsonContent(new
        {
            contents = new object[]
            {
                new { role = "user", parts = new object[] { new { text = $"{req.SystemPrompt}\n\n{req.UserPrompt}" } } }
            },
            generationConfig = new { maxOutputTokens = req.MaxOutputTokens }
        });
        return gemMsg;
    }

    private static LlmCompletionResult ParseSuccess(LlmProviderConfig cfg, string body, long elapsedMs)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        string text;
        int prompt = 0, completion = 0, total = 0;

        if (cfg.Provider is LlmProviderKind.OpenAI or LlmProviderKind.Groq)
        {
            if (!root.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
                throw new JsonException("Missing choices.");
            text = choices[0].GetProperty("message").GetProperty("content").GetString() ?? "";
            if (root.TryGetProperty("usage", out var u))
            {
                prompt = u.TryGetProperty("prompt_tokens", out var p) ? p.GetInt32() : 0;
                completion = u.TryGetProperty("completion_tokens", out var c) ? c.GetInt32() : 0;
                total = u.TryGetProperty("total_tokens", out var t) ? t.GetInt32() : prompt + completion;
            }
        }
        else if (cfg.Provider == LlmProviderKind.Anthropic)
        {
            if (!root.TryGetProperty("content", out var content) || content.GetArrayLength() == 0)
                throw new JsonException("Missing content.");
            text = content[0].GetProperty("text").GetString() ?? "";
            if (root.TryGetProperty("usage", out var u))
            {
                prompt = u.TryGetProperty("input_tokens", out var p) ? p.GetInt32() : 0;
                completion = u.TryGetProperty("output_tokens", out var c) ? c.GetInt32() : 0;
                total = prompt + completion;
            }
        }
        else
        {
            if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                throw new JsonException("Missing candidates.");
            text = candidates[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString() ?? "";
            if (root.TryGetProperty("usageMetadata", out var u))
            {
                prompt = u.TryGetProperty("promptTokenCount", out var p) ? p.GetInt32() : 0;
                completion = u.TryGetProperty("candidatesTokenCount", out var c) ? c.GetInt32() : 0;
                total = u.TryGetProperty("totalTokenCount", out var t) ? t.GetInt32() : prompt + completion;
            }
        }

        if (total == 0) total = prompt + completion;
        var cost = Math.Round((prompt / 1000m) * cfg.InputCostPer1K + (completion / 1000m) * cfg.OutputCostPer1K, 6);
        return new LlmCompletionResult(true, null, null, text, prompt, completion, "ProviderReported", cost, elapsedMs, total);
    }

    private static StringContent JsonContent(object payload) =>
        new(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
}
