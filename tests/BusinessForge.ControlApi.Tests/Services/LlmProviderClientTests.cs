using System.Net;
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

    [Fact]
    public async Task Fails_closed_with_MissingCredentials_without_leaking_secrets()
    {
        var cfg = new LlmProviderConfig(LlmProviderKind.OpenAI, "gpt-4o-mini", "BF_UNSET_KEY_TEST", TimeSpan.FromSeconds(5), 1, 0.001m, 0.002m, 128000, true);
        var client = new HttpLlmProviderClient(new HttpClient(new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK))), new ConfigurationBuilder().Build());

        var res = await client.CompleteAsync(cfg, new LlmCompletionRequest("sys", "hi"), CancellationToken.None);
        Assert.False(res.Succeeded);
        Assert.Equal("MissingCredentials", res.ErrorCode);
    }

    [Fact]
    public async Task Retries_on_429_and_parses_openai_anthropic_and_gemini_usage()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TEST_OPENAI_KEY"] = "sk-test-1",
            ["TEST_ANTHROPIC_KEY"] = "ak-test-2",
            ["TEST_GEMINI_KEY"] = "gk-test-3",
        }).Build();

        var openAiHandler = new StubHandler((_, attempt) =>
            attempt == 1
                ? new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"ok-openai\"}}],\"usage\":{\"prompt_tokens\":1000,\"completion_tokens\":500}}", Encoding.UTF8, "application/json")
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
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"ok-gemini\"}]}}],\"usageMetadata\":{\"promptTokenCount\":400,\"candidatesTokenCount\":150}}", Encoding.UTF8, "application/json")
            };
        })), config);
        var gemRes = await geminiClient.CompleteAsync(
            new LlmProviderConfig(LlmProviderKind.Gemini, "gemini-2.5-flash", "TEST_GEMINI_KEY", TimeSpan.FromSeconds(5), 1, 0.0005m, 0.001m, 1000000, true),
            new LlmCompletionRequest("sys", "user"), CancellationToken.None);
        Assert.True(gemRes.Succeeded);
        Assert.Equal("ok-gemini", gemRes.OutputText);
        Assert.Equal(550, gemRes.PromptTokens + gemRes.CompletionTokens);
    }
}
