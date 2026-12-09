using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.ModelGen.Execution.Contracts;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace BusinessForge.Infrastructure.Execution;

public interface IExternalCredentialProvider
{
    Task<AuthenticationHeaderValue?> ResolveAsync(string reference, InvocationScope scope, CancellationToken cancellationToken);
}

/// <summary>Invoke the exact generated operation; translate generated deserialization failures to InvalidDataException.</summary>
public delegate Task<TResponse> ExternalClientCall<in TRequest, TResponse>(
    HttpClient client, TRequest input, string? idempotencyKey, CancellationToken cancellationToken);

public sealed class ExternalHttpOperation<TRequest, TResponse>(
    IHttpClientFactory clients, string clientName, ExternalClientBinding binding, IExternalCredentialProvider credentials,
    ExternalClientCall<TRequest, TResponse> call) : IExternalOperation<TRequest, TResponse>
{
    public async Task<ExternalOperationResult<TResponse>> InvokeAsync(TRequest input, InvocationScope scope,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = binding.RetrySafety == ExternalRetrySafety.RequiresIdempotencyKey ? scope.IdempotencyKey : null;
        if (binding.RetrySafety == ExternalRetrySafety.RequiresIdempotencyKey && !ExternalIdempotencyKey.IsValid(key))
            return Failed(ExternalFailure.RemoteRejected, "EXTERNAL_IDEMPOTENCY_KEY_REQUIRED");

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(binding.Timeout);
        try
        {
            var credential = await credentials.ResolveAsync(binding.CredentialRef, scope, deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            if (credential is null) return Failed(ExternalFailure.MissingCredential, "EXTERNAL_CREDENTIAL_MISSING");

            using var client = clients.CreateClient(clientName);
            client.DefaultRequestHeaders.Authorization = credential;
            var response = await call(client, input, key, deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            return new(response, null, null);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Failed(ExternalFailure.Timeout, "EXTERNAL_TIMEOUT");
        }
        catch (TimeoutRejectedException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Failed(ExternalFailure.Timeout, "EXTERNAL_TIMEOUT");
        }
        catch (BrokenCircuitException) { return Failed(ExternalFailure.CircuitOpen, "EXTERNAL_CIRCUIT_OPEN"); }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.RequestTimeout)
        { return Failed(ExternalFailure.Timeout, "EXTERNAL_REMOTE_TIMEOUT"); }
        catch (HttpRequestException error) when (error.StatusCode is { } status &&
            (int)status < 500 && status != HttpStatusCode.TooManyRequests)
        { return Failed(ExternalFailure.RemoteRejected, "EXTERNAL_REMOTE_REJECTED"); }
        catch (HttpRequestException) { return Failed(ExternalFailure.Unavailable, "EXTERNAL_UNAVAILABLE"); }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        { return Failed(ExternalFailure.InvalidResponse, "EXTERNAL_INVALID_RESPONSE"); }
    }

    private static ExternalOperationResult<TResponse> Failed(ExternalFailure failure, string code) => new(default, failure, code);
}
