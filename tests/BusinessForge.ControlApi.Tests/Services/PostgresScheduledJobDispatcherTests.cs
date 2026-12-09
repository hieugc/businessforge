using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.ControlApi.Persistence.Scheduling;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class PostgresScheduledJobDispatcherTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly WorkspaceProject _scope = new(Guid.NewGuid(), "crm");
    private readonly Clock _clock = new();
    private const string Digest = "1111111111111111111111111111111111111111111111111111111111111111";
    private static ScheduledJobPayload Payload(string raw) => new("Lead.Notify", "1.0.0", Digest,
        JsonSerializer.Deserialize<JsonElement>(raw));

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = Factory().CreateDbContext();
        await db.Database.EnsureCreatedAsync();
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Duplicate_occurrences_restart_and_stale_lease_do_not_duplicate_job_or_finish()
    {
        var schedule = new JobScheduleRef(_scope, "morning");
        var due = _clock.GetUtcNow();
        var original = new PostgresScheduledJobDispatcher(Factory(), _scope, _clock);
        var restarted = new PostgresScheduledJobDispatcher(Factory(), _scope, _clock);
        var inserted = await Task.WhenAll(
            original.EnqueueAsync(schedule, due, Payload("""{"a":1,"b":2}"""), default),
            restarted.EnqueueAsync(schedule, due.ToOffset(TimeSpan.FromHours(7)), Payload("""{"b":2,"a":1}"""), default));
        Assert.All(inserted, item => Assert.Equal(ContractStatus.Success, item.Status));
        Assert.Equal(inserted[0].Value, inserted[1].Value);
        var mismatch = await restarted.EnqueueAsync(schedule, due, Payload("""{"a":2,"b":2}"""), default);
        Assert.Equal(ContractStatus.Conflict, mismatch.Status);
        var other = new PostgresScheduledJobDispatcher(Factory(), _scope with { WorkspaceId = Guid.NewGuid() }, _clock);
        Assert.Equal(ContractStatus.Forbidden, (await other.EnqueueAsync(schedule, due, Payload("{}"), default)).Status);
        Assert.Null(await other.ClaimAsync("outsider", TimeSpan.FromSeconds(10), default));

        var competing = await Task.WhenAll(
            original.ClaimAsync("first", TimeSpan.FromSeconds(10), default),
            restarted.ClaimAsync("second", TimeSpan.FromSeconds(10), default));
        var first = Assert.IsType<JobClaim>(Assert.Single(competing, candidate => candidate is not null));
        Assert.Equal(1, first.Attempt);
        Assert.Equal(inserted[0].Value, first.JobId);
        Assert.Null(await other.ReadClaimedPayloadAsync(first, default));
        Assert.NotNull(await restarted.ReadClaimedPayloadAsync(first, default));

        _clock.Advance(TimeSpan.FromSeconds(11));
        Assert.Null(await original.ReadClaimedPayloadAsync(first, default));
        var current = Assert.IsType<JobClaim>(await restarted.ClaimAsync("third", TimeSpan.FromSeconds(10), default));
        Assert.Equal(first.JobId, current.JobId);
        Assert.True(current.Fence > first.Fence);
        Assert.Equal(2, current.Attempt);
        Assert.Equal(JobDisposition.StaleClaim, (await original.FinishAsync(first, true, null, default)).Disposition);
        Assert.Equal(JobDisposition.Completed, (await restarted.FinishAsync(current, true, null, default)).Disposition);
        Assert.Equal(JobDisposition.StaleClaim, (await restarted.FinishAsync(current, true, null, default)).Disposition);
        Assert.Null(await original.ClaimAsync("fourth", TimeSpan.FromSeconds(10), default));
    }

    [Fact]
    public async Task Retries_wait_until_due_and_fourth_failure_dead_letters()
    {
        var store = new PostgresScheduledJobDispatcher(Factory(), _scope, _clock);
        var schedule = new JobScheduleRef(_scope, "delayed");
        var due = _clock.GetUtcNow().AddMinutes(1);
        Assert.Equal(ContractStatus.Success, (await store.EnqueueAsync(schedule, due, Payload("{}"), default)).Status);
        Assert.Null(await store.ClaimAsync("worker", TimeSpan.FromSeconds(10), default));
        _clock.Advance(TimeSpan.FromMinutes(1));

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var claim = Assert.IsType<JobClaim>(await store.ClaimAsync("worker", TimeSpan.FromSeconds(10), default));
            Assert.Equal(attempt, claim.Attempt);
            var result = await store.FinishAsync(claim, false, "FIXTURE_FAILURE", default);
            Assert.Equal("FIXTURE_FAILURE", result.Code);
            if (attempt == 4)
            {
                Assert.Equal(JobDisposition.DeadLetter, result.Disposition);
                Assert.Null(result.NextAtUtc);
                break;
            }
            Assert.Equal(JobDisposition.RetryScheduled, result.Disposition);
            var next = Assert.IsType<DateTimeOffset>(result.NextAtUtc);
            Assert.Equal(_clock.GetUtcNow().AddSeconds(5 * (1 << (attempt - 1))), next);
            Assert.Null(await store.ClaimAsync("worker", TimeSpan.FromSeconds(10), default));
            _clock.Advance(next - _clock.GetUtcNow());
        }

        Assert.Null(await store.ClaimAsync("worker", TimeSpan.FromSeconds(10), default));
    }

    [Fact]
    public async Task Restart_before_ack_reuses_job_and_only_one_idempotent_effect_is_persisted()
    {
        var factory = Factory();
        await using (var db = factory.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("CREATE TABLE fixture_job_effects (job_id uuid PRIMARY KEY)");
        var schedule = new JobScheduleRef(_scope, "effect");
        var store = new PostgresScheduledJobDispatcher(factory, _scope, _clock);
        await store.EnqueueAsync(schedule, _clock.GetUtcNow(), Payload("{}"), default);
        var beforeCrash = Assert.IsType<JobClaim>(await store.ClaimAsync("first", TimeSpan.FromSeconds(10), default));
        using var shutdown = new CancellationTokenSource();
        var first = new ScheduledDomainJobExecutor(store, [new EffectHandler(factory, shutdown)]);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.RunAsync(beforeCrash, shutdown.Token));

        _clock.Advance(TimeSpan.FromSeconds(11));
        var reopenedFactory = Factory();
        var reopened = new PostgresScheduledJobDispatcher(reopenedFactory, _scope, _clock);
        var afterCrash = Assert.IsType<JobClaim>(await reopened.ClaimAsync("second", TimeSpan.FromSeconds(10), default));
        Assert.Equal(beforeCrash.JobId, afterCrash.JobId);
        var after = new ScheduledDomainJobExecutor(reopened, [new EffectHandler(reopenedFactory, null)]);
        Assert.Equal(JobDisposition.StaleClaim, (await after.RunAsync(beforeCrash, default)).Disposition);
        Assert.Equal(JobDisposition.Completed, (await after.RunAsync(afterCrash, default)).Disposition);
        await using var inspect = reopenedFactory.CreateDbContext();
        Assert.Equal(1, await inspect.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM fixture_job_effects").SingleAsync());
    }

    private sealed class EffectHandler(FactoryImpl factory, CancellationTokenSource? crash) : IScheduledDomainJobHandler
    {
        public string HandlerId => "Lead.Notify";
        public string HandlerVersion => "1.0.0";

        public async Task<ScheduledJobAttemptResult> ExecuteAsync(
            ScheduledJobInvocation invocation, CancellationToken cancellationToken)
        {
            Assert.Equal(invocation.Claim.JobId.Value.ToString("N"), invocation.TraceId);
            await using var db = factory.CreateDbContext();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO fixture_job_effects (job_id) VALUES ({invocation.Claim.JobId.Value}) ON CONFLICT DO NOTHING",
                cancellationToken);
            crash?.Cancel();
            return new(ScheduledJobAttemptStatus.Completed);
        }
    }

    private FactoryImpl Factory() => new(new DbContextOptionsBuilder<DomainJobDbContext>()
        .UseNpgsql(_postgres.GetConnectionString()).Options);

    private sealed class FactoryImpl(DbContextOptions<DomainJobDbContext> options) : IDbContextFactory<DomainJobDbContext>
    {
        public DomainJobDbContext CreateDbContext() => new(options);
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 9, 7, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan time) => _now = _now.Add(time);
    }
}
