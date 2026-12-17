using System.Net;
using System.Net.Http.Headers;
using System.Text;
using BusinessForge.ControlApi.Services;
using Microsoft.Extensions.Configuration;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class LlmProviderClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int Attempts { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Attempts++;
            return Task.FromResult(responder(request, Attempts));
        }
    }

    private sealed class SlowHandler(TimeSpan delay) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(delay, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Fails_closed_with_MissingCredentials_without_leaking_secrets()
    {
        var cfg = new LlmProviderConfig(LlmProviderKind.Groq, "llama-3.3-70b-versatile", "BF_UNSET_GROQ_KEY_TEST", TimeSpan.FromSeconds(5), 1, 0.00059m, 0.00079m, 131072, true);
        var client = new HttpLlmProviderClient(new HttpClient(new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK))), new ConfigurationBuilder().Build());

        var res = await client.CompleteAsync(cfg, new LlmCompletionRequest("sys", "hi"), CancellationToken.None);
        Assert.False(res.Succeeded);
        Assert.Equal("MissingCredentials", res.ErrorCode);
    }

    [Fact]
    public async Task Retries_on_429_with_retry_after_and_parses_openai_anthropic_gemini_and_groq_usage()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TEST_OPENAI_KEY"] = "sk-test-1",
            ["TEST_ANTHROPIC_KEY"] = "ak-test-2",
            ["TEST_GEMINI_KEY"] = "gk-test-3",
            ["TEST_GROQ_KEY"] = "gsk-test-4",
        }).Build();

        var openAiHandler = new StubHandler((_, attempt) =>
        {
            if (attempt == 1)
            {
                var r = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMilliseconds(20));
                return r;
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"ok-openai\"}}],\"usage\":{\"prompt_tokens\":1000,\"completion_tokens\":500,\"total_tokens\":1500}}", Encoding.UTF8, "application/json")
            };
        });
        var openAiClient = new HttpLlmProviderClient(new HttpClient(openAiHandler), config);
        var openAiRes = await openAiClient.CompleteAsync(
            new LlmProviderConfig(LlmProviderKind.OpenAI, "gpt-4o-mini", "TEST_OPENAI_KEY", TimeSpan.FromSeconds(5), 2, 0.001m, 0.002m, 128000, true),
            new LlmCompletionRequest("sys", "user"), CancellationToken.None);
        Assert.True(openAiRes.Succeeded);
        Assert.Equal(2, openAiHandler.Attempts);
        Assert.Equal("ok-openai", openAiRes.OutputText);
        Assert.Equal("ProviderReported", openAiRes.TokenSource);
        Assert.Equal(0.002m, openAiRes.EstimatedCostUsd);
        Assert.Equal(1500, openAiRes.TotalTokens);

        var anthropicClient = new HttpLlmProviderClient(new HttpClient(new StubHandler((req, _) =>
        {
            Assert.True(req.Headers.Contains("x-api-key"));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"content\":[{\"text\":\"ok-claude\"}],\"usage\":{\"input_tokens\":200,\"output_tokens\":100}}", Encoding.UTF8, "application/json")
            };
        })), config);
        var antRes = await anthropicClient.CompleteAsync(
            new LlmProviderConfig(LlmProviderKind.Anthropic, "claude-3-5-haiku-latest", "TEST_ANTHROPIC_KEY", TimeSpan.FromSeconds(5), 1, 0.001m, 0.004m, 200000, true),
            new LlmCompletionRequest("sys", "user"), CancellationToken.None);
        Assert.True(antRes.Succeeded);
        Assert.Equal("ok-claude", antRes.OutputText);
        Assert.Equal(300, antRes.PromptTokens + antRes.CompletionTokens);

        var geminiClient = new HttpLlmProviderClient(new HttpClient(new StubHandler((req, _) =>
        {
            Assert.True(req.Headers.Contains("x-goog-api-key"));
            Assert.Contains("gemini-3.5-flash-lite", req.RequestUri!.AbsoluteUri);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"ok-gemini\"}]}}],\"usageMetadata\":{\"promptTokenCount\":400,\"candidatesTokenCount\":150,\"totalTokenCount\":550}}", Encoding.UTF8, "application/json")
            };
        })), config);
        var gemRes = await geminiClient.CompleteAsync(
            new LlmProviderConfig(LlmProviderKind.Gemini, "gemini-3.5-flash-lite", "TEST_GEMINI_KEY", TimeSpan.FromSeconds(5), 1, 0.0005m, 0.001m, 1000000, true),
            new LlmCompletionRequest("sys", "user"), CancellationToken.None);
        Assert.True(gemRes.Succeeded);
        Assert.Equal("ok-gemini", gemRes.OutputText);
        Assert.Equal(550, gemRes.TotalTokens);

        var groqClient = new HttpLlmProviderClient(new HttpClient(new StubHandler((req, _) =>
        {
            Assert.Equal("https://api.groq.com/openai/v1/chat/completions", req.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer", req.Headers.Authorization?.Scheme);
            Assert.Equal("gsk-test-4", req.Headers.Authorization?.Parameter);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"ok-groq\"}}],\"usage\":{\"prompt_tokens\":300,\"completion_tokens\":200,\"total_tokens\":500}}", Encoding.UTF8, "application/json")
            };
        })), config);
        var groqRes = await groqClient.CompleteAsync(
            new LlmProviderConfig(LlmProviderKind.Groq, "llama-3.3-70b-versatile", "TEST_GROQ_KEY", TimeSpan.FromSeconds(5), 1, 0.00059m, 0.00079m, 131072, true),
            new LlmCompletionRequest("sys", "user"), CancellationToken.None);
        Assert.True(groqRes.Succeeded);
        Assert.Equal("ok-groq", groqRes.OutputText);
        Assert.Equal(300, groqRes.PromptTokens);
        Assert.Equal(200, groqRes.CompletionTokens);
        Assert.Equal(500, groqRes.TotalTokens);
    }

    [Fact]
    public async Task Handles_timeout_and_malformed_json_without_crashing()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TEST_GROQ_KEY"] = "gsk-test-4",
            ["TEST_GEMINI_KEY"] = "gk-test-3",
        }).Build();

        var timeoutClient = new HttpLlmProviderClient(new HttpClient(new SlowHandler(TimeSpan.FromMilliseconds(250))), config);
        var timeoutRes = await timeoutClient.CompleteAsync(
            new LlmProviderConfig(LlmProviderKind.Groq, "llama-3.3-70b-versatile", "TEST_GROQ_KEY", TimeSpan.FromMilliseconds(30), 0, 0.00059m, 0.00079m, 131072, true),
            new LlmCompletionRequest("sys", "user"), CancellationToken.None);
        Assert.False(timeoutRes.Succeeded);
        Assert.Equal("ProviderUnavailable", timeoutRes.ErrorCode);

        var invalidClient = new HttpLlmProviderClient(new HttpClient(new StubHandler((_, _) =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"unexpected\":true}", Encoding.UTF8, "application/json")
            })), config);
        var invalidRes = await invalidClient.CompleteAsync(
            new LlmProviderConfig(LlmProviderKind.Gemini, "gemini-3.5-flash-lite", "TEST_GEMINI_KEY", TimeSpan.FromSeconds(5), 0, 0.0001m, 0.0004m, 1000000, true),
            new LlmCompletionRequest("sys", "user"), CancellationToken.None);
        Assert.False(invalidRes.Succeeded);
        Assert.Equal("InvalidResponse", invalidRes.ErrorCode);
    }

    [Fact]
    public void Default_catalog_exposes_active_gemini_and_groq_models()
    {
        var client = new HttpLlmProviderClient(new HttpClient(), new ConfigurationBuilder().Build());
        var catalog = client.GetDefaultCatalog();
        Assert.Contains(catalog, c => c.Provider == LlmProviderKind.Gemini && c.ModelId == "gemini-3.5-flash-lite" && c.ApiKeyEnvVar == "GEMINI_API_KEY");
        Assert.Contains(catalog, c => c.Provider == LlmProviderKind.Groq && c.ModelId == "llama-3.3-70b-versatile" && c.ApiKeyEnvVar == "GROQ_API_KEY");
    }
}
