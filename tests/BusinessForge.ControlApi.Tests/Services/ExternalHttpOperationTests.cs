using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.Infrastructure.Execution;
using BusinessForge.ModelGen.Execution.Contracts;
using BusinessForge.ModelGen.Execution.ExternalApi;
using Microsoft.Extensions.DependencyInjection;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class ExternalHttpOperationTests
{
    private static readonly InvocationScope Scope = new(new(Guid.NewGuid(), "library"), "reader", "trace-ex05");

    [Fact]
    public async Task Emits_only_the_pinned_operation_and_its_schema_types()
    {
        var spec = Snapshot();
        var input = Reference("CreateReservation", ExternalRetrySafety.NoRetry);
        var artifact = await Emit(input, spec);
        Assert.Equal("POST", artifact.Method);
        Assert.Equal("/reservations", artifact.Path);
        Assert.Equal("ReservationRequest", artifact.Binding.RequestType);
        Assert.Equal("Reservation", artifact.Binding.ResponseType);
        Assert.Contains("Task<Reservation> CreateReservationAsync(ReservationRequest", artifact.Source);
        Assert.DoesNotContain("LookupAvailabilityAsync", artifact.Source);
        Assert.DoesNotContain("remote-credential-for-test", artifact.Source);
        Assert.Equal(artifact.Source, (await Emit(input, spec)).Source);

        var mismatch = await Assert.ThrowsAsync<InvalidOperationException>(() => Emit(input, spec with { Digest = new string('0', 64) }));
        Assert.Contains("DIGEST_MISMATCH", mismatch.Message);
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => Emit(input with { OperationId = "Unknown" }, spec));
        Assert.Contains("OPERATION_MISMATCH", missing.Message);
        var wrongSchema = await Assert.ThrowsAsync<InvalidOperationException>(() => Emit(input,
            Snapshot(json => json.Replace("#/components/schemas/ReservationRequest", "#/components/schemas/Absent", StringComparison.Ordinal))));
        Assert.Contains("REFERENCE_NOT_FOUND", wrongSchema.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, 3, false)]
    [InlineData(HttpStatusCode.TooManyRequests, 2, true)]
    public async Task Safe_reads_retry_only_within_the_policy(HttpStatusCode transient, int attempts, bool succeeds)
    {
        var artifact = await Emit(Reference("LookupAvailability", ExternalRetrySafety.IdempotentOperation, attempts));
        var transport = new Transport((request, attempt, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("https://fixture.invalid/v1/availability", request.RequestUri!.AbsoluteUri);
            return Reply(succeeds && attempt == attempts ? HttpStatusCode.OK : transient);
        });
        using var services = Build(artifact, transport);
        var result = await Operation(artifact, services).InvokeAsync(new("BK-1"), Scope, default);
        Assert.Equal(attempts, transport.Calls);
        Assert.Equal(succeeds ? null : (ExternalFailure?)ExternalFailure.Unavailable, result.Failure);
        if (succeeds) Assert.Equal("BK-1", result.Response?.Code);
    }

    [Fact]
    public async Task Write_retries_need_both_the_pinned_contract_and_a_single_key()
    {
        var noContract = Reference("CreateReservation", ExternalRetrySafety.RequiresIdempotencyKey, 3);
        var rejection = await Assert.ThrowsAsync<InvalidOperationException>(() => Emit(noContract));
        Assert.Contains("IDEMPOTENCY_CONTRACT_MISSING", rejection.Message);
        var artifact = await Emit(Reference("CreateReservation", ExternalRetrySafety.NoRetry));
        var unkeyed = new Transport((_, _, _) => Reply(HttpStatusCode.ServiceUnavailable));
        using (var services = Build(artifact, unkeyed))
        {
            var result = await Operation(artifact, services).InvokeAsync(new("BK-1"), Scope, default);
            Assert.Equal(ExternalFailure.Unavailable, result.Failure);
            Assert.Equal(1, unkeyed.Calls);
        }

        var keyed = await Emit(noContract, Snapshot(json => json.Replace("\"operationId\":\"CreateReservation\",", """
            "operationId":"CreateReservation","x-businessforge-idempotency-key":"Idempotency-Key", "parameters":[
               {"in":"header","name":"Idempotency-Key","required":true,"schema":{"type":"string"}}],
            """, StringComparison.Ordinal)));
        var transport = new Transport((request, attempt, _) =>
        {
            Assert.Equal("reservation-1", Assert.Single(request.Headers.GetValues("Idempotency-Key")));
            return Reply(attempt == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
        });
        using var keyedServices = Build(keyed, transport);
        var operation = Operation(keyed, keyedServices);
        var missingKey = await operation.InvokeAsync(new("BK-1"), Scope, default);
        Assert.Equal("EXTERNAL_IDEMPOTENCY_KEY_REQUIRED", missingKey.Code);
        Assert.Equal(0, transport.Calls);
        Assert.Null((await operation.InvokeAsync(new("BK-1"), Scope with { IdempotencyKey = "reservation-1" }, default)).Failure);
        Assert.Equal(2, transport.Calls);
    }

    [Fact]
    public async Task Timeout_and_caller_cancellation_are_distinct_and_never_replay()
    {
        var artifact = await Emit(Reference("LookupAvailability", ExternalRetrySafety.IdempotentOperation, 3) with
        { Timeout = TimeSpan.FromMilliseconds(500) });
        var transport = new Transport(async (_, _, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException();
        });
        using var services = Build(artifact, transport);
        var operation = Operation(artifact, services);
        Assert.Equal(ExternalFailure.Timeout, (await operation.InvokeAsync(new("BK-1"), Scope, default)).Failure);
        Assert.Equal(1, transport.Calls);

        var callerStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = new Transport(async (_, _, token) =>
        {
            callerStarted.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException();
        });
        var callerArtifact = artifact with { Binding = artifact.Binding with { Timeout = TimeSpan.FromSeconds(10) } };
        using var callerServices = Build(callerArtifact, waiting);
        using var cancel = new CancellationTokenSource();
        var running = Operation(callerArtifact, callerServices).InvokeAsync(new("BK-1"), Scope, cancel.Token);
        await callerStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        Assert.Equal(1, waiting.Calls);
    }

    [Fact]
    public async Task Missing_credentials_and_open_circuit_do_not_call_the_transport()
    {
        var artifact = await Emit(Reference("LookupAvailability", ExternalRetrySafety.NoRetry));
        var transport = new Transport((_, _, _) => Reply(HttpStatusCode.ServiceUnavailable));
        using var services = Build(artifact, transport);
        Assert.Equal(ExternalFailure.MissingCredential,
            (await Operation(artifact, services, false).InvokeAsync(new("BK-1"), Scope, default)).Failure);
        Assert.Equal(0, transport.Calls);
        var operation = Operation(artifact, services);
        for (var i = 0; i < 8; i++)
            Assert.Equal(ExternalFailure.Unavailable, (await operation.InvokeAsync(new("BK-1"), Scope, default)).Failure);
        Assert.Equal(ExternalFailure.CircuitOpen, (await operation.InvokeAsync(new("BK-1"), Scope, default)).Failure);
        Assert.Equal(8, transport.Calls);
    }

    [Fact]
    public async Task Malformed_success_body_returns_an_invalid_response_without_replay()
    {
        var artifact = await Emit(Reference("LookupAvailability", ExternalRetrySafety.IdempotentOperation, 3));
        var transport = new Transport((_, _, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{", System.Text.Encoding.UTF8, "application/json")
        }));
        using var services = Build(artifact, transport);

        var result = await Operation(artifact, services).InvokeAsync(new("BK-1"), Scope, default);

        Assert.Equal(ExternalFailure.InvalidResponse, result.Failure);
        Assert.Equal("EXTERNAL_INVALID_RESPONSE", result.Code);
        Assert.Equal(1, transport.Calls);
    }

    private static ServiceProvider Build(ExternalClientSource source, Transport transport)
    {
        var services = new ServiceCollection();
        services.AddExternalHttpClient("library", new Uri("https://fixture.invalid/v1/"), source)
            .ConfigurePrimaryHttpMessageHandler(() => transport);
        return services.BuildServiceProvider();
    }

    private static IExternalOperation<Request, Result> Operation(ExternalClientSource artifact, ServiceProvider services,
        bool hasCredential = true) => new ExternalHttpOperation<Request, Result>(
        services.GetRequiredService<IHttpClientFactory>(), "library", artifact.Binding, new Credentials(hasCredential),
        async (client, input, key, token) =>
        {
            using var request = new HttpRequestMessage(new HttpMethod(artifact.Method), artifact.Path.TrimStart('/'));
            if (artifact.Method == "POST") request.Content = JsonContent.Create(input);
            if (key is not null) request.Headers.Add("Idempotency-Key", key);
            using var response = await client.SendAsync(request, token);
            return await response.Content.ReadFromJsonAsync<Result>(cancellationToken: token) ?? throw new InvalidDataException();
        });

    private static Task<HttpResponseMessage> Reply(HttpStatusCode status) => Task.FromResult(new HttpResponseMessage(status)
    { Content = JsonContent.Create(new Result("BK-1")) });

    private static ExternalOperationRef Reference(string id, ExternalRetrySafety mode, int attempts = 1) =>
        new(id, "library-production", TimeSpan.FromSeconds(5), attempts, mode);
    private static Task<ExternalClientSource> Emit(ExternalOperationRef input, ApiSpecSnapshot? spec = null) =>
        ExternalClientEmitter.EmitAsync(input, spec ?? Snapshot(), "Fixture.Clients", "LibraryClient");
    private static ApiSpecSnapshot Snapshot(Func<string, string>? edit = null)
    {
        const string specification = """
            {"openapi":"3.0.3","info":{"title":"Library","version":"1.0.0"},"paths":{
              "/availability":{"get":{"operationId":"LookupAvailability","responses":{"200":{"description":"ok",
                "content":{"application/json":{"schema":{"$ref":"#/components/schemas/Reservation"}}}}}}},
              "/reservations":{"post":{"operationId":"CreateReservation","requestBody":{"required":true,
                "content":{"application/json":{"schema":{"$ref":"#/components/schemas/ReservationRequest"}}}},
                "responses":{"201":{"description":"created","content":{"application/json":{"schema":{"$ref":"#/components/schemas/Reservation"}}}}}}}},
              "components":{"schemas":{"Reservation":{"type":"object","properties":{"code":{"type":"string"}}},
                "ReservationRequest":{"type":"object","properties":{"book":{"type":"string"}}}}}}
            """;
        using var json = JsonDocument.Parse(edit?.Invoke(specification) ?? specification);
        return new(ExternalClientEmitter.Digest(json.RootElement), json.RootElement.Clone());
    }

    private sealed record Request(string Book);
    private sealed record Result(string Code);
    private sealed class Credentials(bool available) : IExternalCredentialProvider
    {
        public Task<AuthenticationHeaderValue?> ResolveAsync(string reference, InvocationScope scope, CancellationToken token)
        {
            Assert.Equal("library-production", reference);
            Assert.Equal(Scope.Project, scope.Project);
            return Task.FromResult(available ? new AuthenticationHeaderValue("Bearer", "remote-credential-for-test") : null);
        }
    }

    private sealed class Transport(Func<HttpRequestMessage, int, CancellationToken, Task<HttpResponseMessage>> reply) : HttpMessageHandler
    {
        private int _calls;
        public int Calls => Volatile.Read(ref _calls);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            reply(request, Interlocked.Increment(ref _calls), cancellationToken);
    }
}
