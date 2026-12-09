using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.ControlApi.Composition;
using BusinessForge.ControlApi.Persistence.Scheduling;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class DomainScheduleWorkerTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly Clock _clock = new();
    private readonly Guid _workspace = Guid.NewGuid();

    public Task InitializeAsync() => _postgres.StartAsync();
    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Migrated_host_workers_catch_up_after_restart_without_duplicate_jobs_or_effects()
    {
        await using var first = Host();
        await using var second = Host();
        var hosted = first.GetRequiredService<IHostedService>();
        var peer = second.GetRequiredService<IHostedService>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var ct = deadline.Token;
        // An opt-in hosted worker does not create or migrate any tables.
        await Assert.ThrowsAsync<InvalidOperationException>(() => hosted.StartAsync(ct));
        await using var db = await first.GetRequiredService<IDbContextFactory<DomainJobDbContext>>().CreateDbContextAsync(ct);
        Assert.DoesNotContain("domain_scheduled_jobs", await db.Database.SqlQueryRaw<string>(
            """SELECT table_name AS "Value" FROM information_schema.tables WHERE table_schema = 'public'""").ToListAsync(ct));

        // Same explicit migration history and model as the production CLI, on a disposable PostgreSQL.
        await db.Database.MigrateAsync(ct);
        await db.Database.MigrateAsync(ct);
        Assert.Single(await db.Database.GetAppliedMigrationsAsync(ct));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(ct));
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE fixture_recurring_effects (job_id uuid PRIMARY KEY)", ct);

        await Task.WhenAll(hosted.StartAsync(ct), peer.StartAsync(ct));
        try
        {
            await UntilCount(db, 3, ct);
        }
        finally
        {
            await Task.WhenAll(hosted.StopAsync(ct), peer.StopAsync(ct));
        }

        _clock.Advance(TimeSpan.FromSeconds(20));
        await using var resumed = Host();
        var reloaded = resumed.GetRequiredService<IHostedService>();
        await reloaded.StartAsync(ct);
        try
        {
            await UntilCount(db, 5, ct);
            Assert.Equal(0, await db.Database.SqlQueryRaw<int>(
                """SELECT count(*)::int AS "Value" FROM domain_scheduled_jobs WHERE "Attempt" <> 1 OR "Status" <> 'completed'""")
                .SingleAsync(ct));
        }
        finally
        {
            await reloaded.StopAsync(ct);
        }

        // A conflicting replica configuration must not advance the stored cursor.
        _clock.Advance(TimeSpan.FromSeconds(10));
        await using var wrong = Host(cron: "0/5 0 15 * * ?");
        var rejected = wrong.GetRequiredService<IHostedService>();
        await rejected.StartAsync(ct);
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), ct);
            Assert.Equal(5, await JobCount(db, ct));
        }
        finally
        {
            await rejected.StopAsync(ct);
        }
    }

    [Fact]
    public async Task Missing_handler_fails_before_touching_postgresql()
    {
        await using var host = Host(includeHandler: false);
        var worker = host.GetRequiredService<IHostedService>();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => worker.StartAsync(default));
        Assert.Contains("pinned handler", error.Message);
    }

    private ServiceProvider Host(string cron = "0/10 0 15 * * ?", bool includeHandler = true)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [], EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DomainJobs"] = _postgres.GetConnectionString(),
            ["DomainJobs:Enabled"] = "true",
            ["DomainJobs:Schedules:0:WorkspaceId"] = _workspace.ToString(),
            ["DomainJobs:Schedules:0:ProjectId"] = "fixture",
            ["DomainJobs:Schedules:0:ScheduleId"] = "recurring",
            ["DomainJobs:Schedules:0:Cron"] = cron,
            ["DomainJobs:Schedules:0:Zone"] = "Asia/Ho_Chi_Minh",
            ["DomainJobs:Schedules:0:StartsAtUtc"] = "2026-12-09T08:00:00Z",
            ["DomainJobs:Schedules:0:HandlerId"] = "Fixture.Effect",
            ["DomainJobs:Schedules:0:HandlerVersion"] = "1.0.0",
            ["DomainJobs:Schedules:0:RevisionDigest"] = new string('a', 64)
        });
        builder.Services.AddSingleton<TimeProvider>(_clock);
        if (includeHandler)
            builder.Services.AddScoped<IScheduledDomainJobHandler, FixtureHandler>();
        builder.AddDomainJobRuntime(migrate: false);
        return builder.Services.BuildServiceProvider();
    }

    private static async Task UntilCount(DomainJobDbContext db, int count, CancellationToken ct)
    {
        while (await db.Database.SqlQueryRaw<int>(
            """
            SELECT count(*)::int AS "Value" FROM domain_scheduled_jobs j
            JOIN fixture_recurring_effects e ON e.job_id = j."Id" WHERE "Status" = 'completed'
            """).SingleAsync(ct) < count)
            await Task.Delay(100, ct);
        Assert.Equal(count, await JobCount(db, ct));
    }

    private static Task<int> JobCount(DomainJobDbContext db, CancellationToken ct) =>
        db.Database.SqlQueryRaw<int>("""SELECT count(*)::int AS "Value" FROM domain_scheduled_jobs""").SingleAsync(ct);

    private sealed class Clock : TimeProvider
    {
        private long _ticks = new DateTimeOffset(2026, 12, 9, 8, 0, 20, TimeSpan.Zero).UtcTicks;
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);
        public void Advance(TimeSpan elapsed) => Interlocked.Add(ref _ticks, elapsed.Ticks);
    }

    private sealed class FixtureHandler(IDbContextFactory<DomainJobDbContext> contexts) : IScheduledDomainJobHandler
    {
        public string HandlerId => "Fixture.Effect";
        public string HandlerVersion => "1.0.0";

        public async Task<ScheduledJobAttemptResult> ExecuteAsync(ScheduledJobInvocation invocation, CancellationToken ct)
        {
            await using var db = await contexts.CreateDbContextAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO fixture_recurring_effects (job_id) VALUES ({invocation.Claim.JobId.Value}) ON CONFLICT DO NOTHING", ct);
            return new(ScheduledJobAttemptStatus.Completed);
        }
    }
}
