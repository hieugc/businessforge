using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using BusinessForge.ModelGen.Execution.Contracts;
using BusinessForge.ModelGen.Execution.ExternalApi;

namespace BusinessForge.Infrastructure.Execution;

public static class ExternalHttpClientRegistration
{
    public static IHttpClientBuilder AddExternalHttpClient(this IServiceCollection services, string name,
        Uri baseAddress, ExternalClientSource client)
    {
        if (!baseAddress.IsAbsoluteUri || baseAddress.Scheme != Uri.UriSchemeHttps ||
            baseAddress.UserInfo.Length != 0 || baseAddress.Query.Length != 0 || baseAddress.Fragment.Length != 0 ||
            !baseAddress.AbsolutePath.EndsWith('/'))
            throw new ArgumentException("An HTTPS base address with a trailing slash is required.", nameof(baseAddress));

        var binding = client.Binding;
        var method = new HttpMethod(client.Method);
        var header = client.IdempotencyHeader;
        var retry = binding.RetrySafety switch
        {
            ExternalRetrySafety.IdempotentOperation => method == HttpMethod.Get || method == HttpMethod.Head || method == HttpMethod.Options,
            ExternalRetrySafety.RequiresIdempotencyKey => string.Equals(header, "Idempotency-Key", StringComparison.Ordinal),
            _ => false
        };
        var registration = services.AddHttpClient(name, http =>
        {
            http.BaseAddress = baseAddress;
            http.Timeout = Timeout.InfiniteTimeSpan;
        })
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        .AddHttpMessageHandler(() => new ExternalResponseStatusHandler(baseAddress, method));
        registration.AddResilienceHandler("external-operation", pipeline =>
        {
            pipeline.AddTimeout(binding.Timeout);
            if (retry && binding.MaxAttempts > 1)
            {
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = binding.MaxAttempts - 1,
                    Delay = TimeSpan.FromMilliseconds(100),
                    BackoffType = DelayBackoffType.Exponential,
                    ShouldHandle = arguments => ValueTask.FromResult(
                        arguments.Context.GetRequestMessage() is { } request && request.Method == method &&
                        (header is null || HasSingleIdempotencyKey(request, header)) &&
                        HttpClientResiliencePredicates.IsTransient(arguments.Outcome))
                });
            }
            pipeline.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
            {
                FailureRatio = 0.5,
                MinimumThroughput = 8,
                SamplingDuration = TimeSpan.FromSeconds(30),
                BreakDuration = TimeSpan.FromSeconds(15)
            });
        });
        return registration;
    }

    private static bool HasSingleIdempotencyKey(HttpRequestMessage request, string header) =>
        request.Headers.TryGetValues(header, out var values) && values.Take(2).ToArray() is [var value] &&
        ExternalIdempotencyKey.IsValid(value);

    private sealed class ExternalResponseStatusHandler(Uri baseAddress, HttpMethod method) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri is not { IsAbsoluteUri: true } address || request.Method != method ||
                Uri.Compare(baseAddress, address, UriComponents.SchemeAndServer, UriFormat.SafeUnescaped,
                    StringComparison.OrdinalIgnoreCase) != 0 || !baseAddress.IsBaseOf(address))
                throw new HttpRequestException("Request is outside the bound external endpoint.", null,
                    System.Net.HttpStatusCode.BadRequest);
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode) return response;
            using (response)
                throw new HttpRequestException("External endpoint returned a non-success status.", null, response.StatusCode);
        }
    }
}

internal static class ExternalIdempotencyKey
{
    internal static bool IsValid(string? value) => value is { Length: > 0 and <= 200 } &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' or ':');
}
