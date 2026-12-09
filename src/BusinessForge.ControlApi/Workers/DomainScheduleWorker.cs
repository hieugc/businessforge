using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.ControlApi.Persistence.Scheduling;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BusinessForge.ControlApi.Workers;

internal sealed class DomainScheduleWorker(
    IReadOnlyList<RecurringDomainSchedule> schedules,
    IDbContextFactory<DomainJobDbContext> contexts,
    IServiceScopeFactory services,
    TimeProvider clock,
    ILogger<DomainScheduleWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ExecutionBudget = TimeSpan.FromSeconds(90);
    private readonly string _workerId = Guid.NewGuid().ToString("N");

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await ValidateHandlersAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var runtime = schedules.Select(schedule => (Definition: schedule,
            Cursor: new PostgresRecurringSchedule(contexts, schedule))).ToArray();
        var scopes = runtime.Select(entry => entry.Definition.Reference.Scope).Distinct().ToArray();

        // Dispatch and execution tick independently so a slow handler cannot delay durable enqueue.
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var enqueue = TickAsync(EnqueueAsync, lifetime.Token);
        var execute = TickAsync(ExecuteDueAsync, lifetime.Token);
        await Task.WhenAny(enqueue, execute);
        await lifetime.CancelAsync();
        await Task.WhenAll(enqueue, execute);

        async Task EnqueueAsync(CancellationToken ct)
        {
            var now = clock.GetUtcNow();
            foreach (var entry in runtime)
            {
                IScheduledJobDispatcher jobs = Store(entry.Definition.Reference.Scope);
                var error = await entry.Cursor.EnqueueDueAsync(jobs, now, ct);
                if (error is not null)
                    logger.LogWarning("Domain schedule {ScheduleId} in {ProjectId} blocked: {Code}",
                        entry.Definition.Reference.ScheduleId, entry.Definition.Reference.Scope.ProjectId, error);
            }
        }

        async Task ExecuteDueAsync(CancellationToken ct)
        {
            foreach (var project in scopes)
            {
                var store = Store(project);
                IScheduledJobDispatcher dispatcher = store;
                var claim = await dispatcher.ClaimAsync(_workerId, Lease, ct);
                if (claim is null) continue;

                await using var servicesScope = services.CreateAsyncScope();
                IJobExecutor executor = new ScheduledDomainJobExecutor(store,
                    servicesScope.ServiceProvider.GetServices<IScheduledDomainJobHandler>());
                using var budget = new CancellationTokenSource(ExecutionBudget, clock);
                using var operation = CancellationTokenSource.CreateLinkedTokenSource(ct, budget.Token);
                try
                {
                    var outcome = await executor.RunAsync(claim, operation.Token);
                    if (outcome.Disposition == JobDisposition.DeadLetter)
                        logger.LogWarning("Domain job {JobId} dead-lettered: {Code}", claim.JobId.Value, outcome.Code);
                }
                catch (OperationCanceledException) when (budget.IsCancellationRequested && !ct.IsCancellationRequested)
                {
                    // A handler must deduplicate by job ID even if it ignores cancellation.
                    logger.LogWarning("Domain job {JobId} exceeded its execution budget", claim.JobId.Value);
                }
            }
        }
    }

    private PostgresScheduledJobDispatcher Store(WorkspaceProject scope) => new(contexts, scope, clock);

    private async Task ValidateHandlersAsync(CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var registered = scope.ServiceProvider.GetServices<IScheduledDomainJobHandler>()
            .ToLookup(item => (item.HandlerId, item.HandlerVersion));
        if (registered.Any(group => group.Count() != 1) || schedules.Any(schedule =>
            !registered.Contains((schedule.Payload.HandlerId, schedule.Payload.HandlerVersion))))
            throw new InvalidOperationException("Each configured domain schedule requires one explicitly registered pinned handler.");

        await using var db = await contexts.CreateDbContextAsync(ct);
        if (!db.Database.GetMigrations().Any() || (await db.Database.GetPendingMigrationsAsync(ct)).Any())
            throw new InvalidOperationException("Apply the reviewed domain job migration before enabling the worker.");
    }

    private async Task TickAsync(Func<CancellationToken, Task> action, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(PollInterval, clock);
        do
        {
            try
            {
                await action(ct);
            }
            catch (NpgsqlException error) when (error.IsTransient && !ct.IsCancellationRequested)
            {
                logger.LogWarning("Domain job PostgreSQL connection temporarily unavailable; will retry.");
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
