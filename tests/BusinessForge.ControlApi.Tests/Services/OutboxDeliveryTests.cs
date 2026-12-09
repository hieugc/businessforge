using System.Diagnostics;
using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.Infrastructure.Persistence.Outbox;
using Npgsql;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Services;

[Trait("Category", "PostgreSQL")]
public sealed class OutboxDeliveryTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly WorkspaceProject _scope = new(Guid.NewGuid(), "library");
    private readonly Clock _clock = new();
    private NpgsqlDataSource _database = null!;
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(10);

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _database = NpgsqlDataSource.Create(_postgres.GetConnectionString());
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(repo.FullName, "BusinessForge.Build.proj"))) repo = repo.Parent!;
        var migration = Path.Combine(repo.FullName,
            "src/BusinessForge.Infrastructure/Persistence/Outbox/Migrations/001_execution_outbox.sql");
        await using var command = _database.CreateCommand(await File.ReadAllTextAsync(migration));
        await command.ExecuteNonQueryAsync();
        await using var fixture = _database.CreateCommand("""
            CREATE TABLE fixture_reservations(id uuid PRIMARY KEY);
            CREATE TABLE fixture_effects(id uuid NOT NULL);
            """);
        await fixture.ExecuteNonQueryAsync();
        _clock.Now = DateTimeOffset.UtcNow.AddSeconds(5);
    }

    public async Task DisposeAsync()
    {
        if (_database is not null) await _database.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task Business_rollback_removes_event_and_concurrent_replays_keep_one_message()
    {
        var message = Message();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using (var connection = await _database.OpenConnectionAsync(timeout.Token))
        await using (var transaction = await connection.BeginTransactionAsync(timeout.Token))
        {
            await using var write = new NpgsqlCommand("INSERT INTO fixture_reservations VALUES (@id)", connection, transaction);
            write.Parameters.AddWithValue("id", message.MessageId);
            await write.ExecuteNonQueryAsync(timeout.Token);
            IOutboxWriter outbox = new PostgresOutboxTransaction(transaction, _scope);
            Assert.Equal(AppendDisposition.Appended, (await outbox.AppendAsync(message, timeout.Token)).Disposition);
            var (claims, _) = CreateWorker(new Publisher((_, _) => throw new InvalidOperationException()));
            Assert.Null(await claims.ClaimAsync(Lease, timeout.Token));
            await transaction.RollbackAsync(timeout.Token);
        }
        Assert.Equal(0L, await ScalarAsync<long>("SELECT count(*) FROM fixture_reservations"));
        Assert.Equal(0L, await ScalarAsync<long>("SELECT count(*) FROM bf_execution_outbox"));

        var both = await Task.WhenAll(AppendAsync(message, timeout.Token),
            AppendAsync(message with { MessageId = Guid.NewGuid(), TraceId = "replay-trace" }, timeout.Token));
        Assert.Single(both, result => result.Disposition == AppendDisposition.Appended);
        Assert.Single(both, result => result.Disposition == AppendDisposition.AlreadyExists);
        Assert.Equal(both[0].MessageId, both[1].MessageId);
        var conflict = message with { Payload = JsonSerializer.SerializeToElement(new { book = "different" }) };
        Assert.Equal(AppendDisposition.Conflict, (await AppendAsync(conflict, timeout.Token)).Disposition);
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM bf_execution_outbox"));
    }

    [Fact]
    public async Task Lost_ack_redelivers_same_message_but_consumer_effect_and_trace_stay_consistent()
    {
        var message = Message();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await AppendAsync(message, timeout.Token);
        var attempts = new List<OutboxEnvelope>();
        var traces = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == PostgresOutboxDispatcher.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity => traces.Add(activity)
        };
        ActivitySource.AddActivityListener(listener);
        var transport = new Publisher(async (delivery, token) =>
        {
            attempts.Add(delivery);
            await ConsumeAsync(delivery, token);
            if (attempts.Count == 1) throw new IOException("Fixture lost the acknowledgment");
            return OutboxPublishResult.Acknowledged;
        });
        var (workerClaims, worker) = CreateWorker(transport);
        var (competitorClaims, competitor) = CreateWorker(transport);
        var claims = await Task.WhenAll(workerClaims.ClaimAsync(Lease, timeout.Token),
            competitorClaims.ClaimAsync(Lease, timeout.Token));
        var first = Assert.IsType<OutboxClaim>(Assert.Single(claims, claim => claim is not null));
        await Assert.ThrowsAsync<IOException>(() => worker.DispatchAsync(first, timeout.Token));
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM fixture_effects"));
        Assert.Equal(0L, await ScalarAsync<long>("SELECT count(*) FROM bf_execution_outbox WHERE sent_at IS NOT NULL"));
        Assert.Null(await competitorClaims.ClaimAsync(Lease, timeout.Token));

        _clock.Now += Lease + TimeSpan.FromSeconds(1);
        var second = Assert.IsType<OutboxClaim>(await competitorClaims.ClaimAsync(Lease, timeout.Token));
        Assert.True(second.Fence > first.Fence);
        Assert.Equal(DispatchDisposition.StaleClaim, (await worker.DispatchAsync(first, timeout.Token)).Disposition);
        Assert.Equal(DispatchDisposition.Sent, (await competitor.DispatchAsync(second, timeout.Token)).Disposition);
        await Task.WhenAll(ConsumeAsync(message, timeout.Token), ConsumeAsync(message, timeout.Token));
        Assert.Equal(2, attempts.Count);
        Assert.All(attempts, item => Assert.Equal(message.MessageId, item.MessageId));
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM fixture_effects"));
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM bf_execution_inbox"));
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM bf_execution_outbox WHERE sent_at IS NOT NULL"));
        Assert.Equal(2, traces.Count);
        Assert.All(traces, activity =>
        {
            Assert.Equal(message.TraceId, activity.GetTagItem("businessforge.trace.id"));
            Assert.Equal(message.CorrelationId, activity.GetTagItem("businessforge.correlation.id"));
            Assert.Equal(message.MessageId, activity.GetTagItem("messaging.message.id"));
        });
        Assert.Equal("Sent", traces[1].GetTagItem("businessforge.outbox.disposition"));
    }

    [Fact]
    public async Task Rolled_back_inbox_can_retry_and_exhausted_dispatch_is_dead_lettered()
    {
        var message = Message();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using (var connection = await _database.OpenConnectionAsync(timeout.Token))
        await using (var transaction = await connection.BeginTransactionAsync(timeout.Token))
        {
            IInbox inbox = new PostgresOutboxTransaction(transaction, _scope);
            Assert.True(await inbox.TryRecordAsync(_scope, message.MessageId, "reservations", timeout.Token));
            await transaction.RollbackAsync(timeout.Token);
        }
        await ConsumeAsync(message, timeout.Token);
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM fixture_effects"));

        await AppendAsync(message, timeout.Token);
        var (claims, worker) = CreateWorker(new Publisher((_, _) => Task.FromResult(OutboxPublishResult.Retryable)),
            maxAttempts: 2);
        var first = Assert.IsType<OutboxClaim>(await claims.ClaimAsync(Lease, timeout.Token));
        var retry = await worker.DispatchAsync(first, timeout.Token);
        Assert.Equal(DispatchDisposition.RetryScheduled, retry.Disposition);
        Assert.Null(await claims.ClaimAsync(Lease, timeout.Token));
        _clock.Now = retry.NextAtUtc!.Value.AddMilliseconds(1);
        var second = Assert.IsType<OutboxClaim>(await claims.ClaimAsync(Lease, timeout.Token));
        Assert.Equal(DispatchDisposition.DeadLetter, (await worker.DispatchAsync(second, timeout.Token)).Disposition);
        Assert.Equal("OUTBOX_RETRY_EXHAUSTED", await ScalarAsync<string>("SELECT outcome_code FROM bf_execution_outbox"));
        Assert.Equal("trace-reserve", await ScalarAsync<string>("SELECT trace_id FROM bf_execution_outbox"));
        Assert.Null(await claims.ClaimAsync(Lease, timeout.Token));
    }

    [Fact]
    public async Task Other_workspace_cannot_claim_or_dispatch_a_reserved_message()
    {
        var message = Message();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await AppendAsync(message, timeout.Token);
        var transport = new Publisher((_, _) => Task.FromResult(OutboxPublishResult.Acknowledged));
        var (ownerClaims, ownerDispatch) = CreateWorker(transport);
        var (foreignClaims, foreignDispatch) = CreateWorker(
            new Publisher((_, _) => throw new InvalidOperationException("Cross-workspace transport call")),
            scope: new WorkspaceProject(Guid.NewGuid(), _scope.ProjectId));

        Assert.Null(await foreignClaims.ClaimAsync(Lease, timeout.Token));
        var claim = Assert.IsType<OutboxClaim>(await ownerClaims.ClaimAsync(Lease, timeout.Token));
        Assert.Equal(DispatchDisposition.StaleClaim, (await foreignDispatch.DispatchAsync(claim, timeout.Token)).Disposition);
        Assert.Equal(DispatchDisposition.Sent, (await ownerDispatch.DispatchAsync(claim, timeout.Token)).Disposition);
    }

    private async Task<AppendOutcome> AppendAsync(OutboxEnvelope message, CancellationToken token)
    {
        await using var connection = await _database.OpenConnectionAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(token);
        IOutboxWriter writer = new PostgresOutboxTransaction(transaction, _scope);
        var result = await writer.AppendAsync(message, token);
        await transaction.CommitAsync(token);
        return result;
    }

    private async Task ConsumeAsync(OutboxEnvelope message, CancellationToken token)
    {
        await using var connection = await _database.OpenConnectionAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(token);
        IInbox inbox = new PostgresOutboxTransaction(transaction, _scope);
        if (await inbox.TryRecordAsync(message.Scope, message.MessageId, "reservations", token))
        {
            await using var effect = new NpgsqlCommand("INSERT INTO fixture_effects VALUES (@id)", connection, transaction);
            effect.Parameters.AddWithValue("id", message.MessageId);
            await effect.ExecuteNonQueryAsync(token);
        }
        await transaction.CommitAsync(token);
    }

    private OutboxEnvelope Message() => new(_scope, Guid.NewGuid(), "reserve-1", "Book.Reserved", "1.0.0",
        JsonSerializer.SerializeToElement(new { book = "BK-1" }), "trace-reserve", "command-reserve");

    private (IOutboxClaimSource Claims, IOutboxDispatcher Dispatch) CreateWorker(IOutboxPublisher transport,
        int maxAttempts = 4, WorkspaceProject? scope = null)
    {
        var dispatcher = new PostgresOutboxDispatcher(_database, scope ?? _scope, _clock, transport, maxAttempts);
        return (dispatcher, dispatcher);
    }

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var command = _database.CreateCommand(sql);
        return Assert.IsType<T>(await command.ExecuteScalarAsync());
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Publisher(Func<OutboxEnvelope, CancellationToken, Task<OutboxPublishResult>> publish) : IOutboxPublisher
    {
        public Task<OutboxPublishResult> PublishAsync(OutboxEnvelope message, CancellationToken cancellationToken) =>
            publish(message, cancellationToken);
    }
}
