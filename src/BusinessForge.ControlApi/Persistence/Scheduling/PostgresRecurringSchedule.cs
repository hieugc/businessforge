using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using Microsoft.EntityFrameworkCore;
using Quartz;

namespace BusinessForge.ControlApi.Persistence.Scheduling;

/// <summary>Uses Quartz for fire times and PostgreSQL to resume bounded, ordered catch-up.</summary>
internal sealed class PostgresRecurringSchedule(
    IDbContextFactory<DomainJobDbContext> contexts, RecurringDomainSchedule schedule)
{
    private readonly CronExpression _cron = schedule.CreateCron();
    private readonly string _fingerprint = schedule.Fingerprint;
    private const int BatchSize = 32;

    public async Task<string?> EnqueueDueAsync(IScheduledJobDispatcher jobs, DateTimeOffset nowUtc, CancellationToken ct)
    {
        var key = schedule.Reference;
        await using var db = await contexts.CreateDbContextAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO domain_schedule_cursors ("WorkspaceId","ProjectId","ScheduleId","ThroughUtc","Fingerprint")
            VALUES ({key.Scope.WorkspaceId}, {key.Scope.ProjectId}, {key.ScheduleId},
                    {schedule.StartsAtUtc.AddSeconds(-1)}, {_fingerprint})
            ON CONFLICT ("WorkspaceId","ProjectId","ScheduleId") DO NOTHING
            """, ct);
        var query = db.Cursors.Where(row => row.WorkspaceId == key.Scope.WorkspaceId &&
            row.ProjectId == key.Scope.ProjectId && row.ScheduleId == key.ScheduleId);
        var cursor = await query.AsNoTracking().SingleAsync(ct);
        if (cursor.Fingerprint != _fingerprint)
            return "JOB_SCHEDULE_CONFIGURATION_CONFLICT";

        var through = cursor.ThroughUtc;
        for (var count = 0; count < BatchSize; count++)
        {
            var candidate = _cron.GetNextValidTimeAfter(through);
            if (candidate is not { } fire || fire > nowUtc) break;

            var occurrence = fire.ToUniversalTime();
            var result = await jobs.EnqueueAsync(key, occurrence, schedule.Payload, ct);
            if (result.Status != ContractStatus.Success) return "JOB_SCHEDULE_ENQUEUE_REJECTED";

            // Advance only after enqueue. A crash in between safely redelivers that same occurrence.
            await query.Where(row => row.ThroughUtc < occurrence)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ThroughUtc, occurrence), ct);
            through = occurrence;
        }

        return null;
    }
}
