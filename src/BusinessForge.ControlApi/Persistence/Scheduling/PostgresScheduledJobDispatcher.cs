using System.Text;
using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence.Scheduling;

/// <summary>
/// Persists occurrences and lease outcomes. Instantiate with a trusted project scope;
/// this does not schedule cron occurrences or execute arbitrary handler names.
/// </summary>
public sealed class PostgresScheduledJobDispatcher(
    IDbContextFactory<DomainJobDbContext> contexts, WorkspaceProject authorizedScope, TimeProvider clock)
    : IScheduledJobDispatcher
{
    private const string Ready = "ready";
    private const string Claimed = "claimed";
    private const string DeadLetter = "dead-letter";
    private const string Completed = "completed";
    private const int MaxAttempts = 4;

    public async Task<ContractResult<ScheduledJobId>> EnqueueAsync(JobScheduleRef schedule,
        DateTimeOffset fireTimeUtc, ScheduledJobPayload payload, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (authorizedScope.WorkspaceId == Guid.Empty || schedule.Scope != authorizedScope)
            return Failure(ContractStatus.Forbidden, "JOB_SCOPE_FORBIDDEN");
        if (Validate(schedule, payload) is { } error)
            return Failure(ContractStatus.Rejected, error);
        var json = payload.Data.GetRawText();
        var digest = payload.RevisionDigest;

        var occurrence = NormalizeUtc(fireTimeUtc);
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var id = Guid.NewGuid();
        // Keep INSERT atomic across writers, including when applications restart between calls.
        await db.Database.ExecuteSqlInterpolatedAsync($$"""
            INSERT INTO domain_scheduled_jobs
              ("Id","WorkspaceId","ProjectId","ScheduleId","OccurrenceUtc","DueAtUtc","Status",
               "Attempt","Fence","HandlerId","HandlerVersion","RevisionDigest","PayloadJson")
            VALUES ({{id}}, {{authorizedScope.WorkspaceId}}, {{authorizedScope.ProjectId}}, {{schedule.ScheduleId}},
                    {{occurrence}}, {{occurrence}}, {{Ready}}, 0, 0, {{payload.HandlerId}}, {{payload.HandlerVersion}},
                    {{digest.ToLowerInvariant()}}, CAST({{json}} AS jsonb))
            ON CONFLICT ("WorkspaceId","ProjectId","ScheduleId","OccurrenceUtc") DO NOTHING
            """, cancellationToken);
        var stored = await Scope(db).AsNoTracking().SingleAsync(item =>
            item.ScheduleId == schedule.ScheduleId && item.OccurrenceUtc == occurrence, cancellationToken);
        using var persisted = JsonDocument.Parse(stored.PayloadJson);
        if (stored.HandlerId != payload.HandlerId || stored.HandlerVersion != payload.HandlerVersion ||
            !string.Equals(stored.RevisionDigest, digest, StringComparison.OrdinalIgnoreCase) ||
            !JsonElement.DeepEquals(persisted.RootElement, payload.Data))
            return Failure(ContractStatus.Conflict, "JOB_OCCURRENCE_CONFLICT");

        return new(ContractStatus.Success, new ScheduledJobId(stored.Id), []);
    }

    public async Task<JobClaim?> ClaimAsync(string workerId, TimeSpan lease, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (authorizedScope.WorkspaceId == Guid.Empty || !Token(authorizedScope.ProjectId) ||
            !Token(workerId) || lease < TimeSpan.FromSeconds(1) || lease > TimeSpan.FromHours(1))
            throw new ArgumentException("A valid scope, worker and lease are required.");

        var now = NormalizeUtc(clock.GetUtcNow());
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await Scope(db).Where(item => item.Status == Claimed && item.LeaseUntilUtc <= now && item.Attempt >= MaxAttempts)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, DeadLetter)
                .SetProperty(item => item.OutcomeCode, "JOB_LEASE_EXHAUSTED")
                .SetProperty(item => item.LeaseUntilUtc, (DateTimeOffset?)null)
                .SetProperty(item => item.Worker, (string?)null), cancellationToken);

        var rows = await db.Jobs.FromSqlInterpolated($$"""
            SELECT * FROM domain_scheduled_jobs
            WHERE "WorkspaceId" = {{authorizedScope.WorkspaceId}} AND "ProjectId" = {{authorizedScope.ProjectId}}
              AND "Attempt" < {{MaxAttempts}} AND (
                ("Status" = {{Ready}} AND "DueAtUtc" <= {{now}}) OR
                ("Status" = {{Claimed}} AND "LeaseUntilUtc" <= {{now}}))
            ORDER BY "DueAtUtc", "Id"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToArrayAsync(cancellationToken);
        var job = rows.SingleOrDefault();
        if (job is null)
        {
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        job.Status = Claimed;
        job.Worker = workerId;
        job.Attempt++;
        job.Fence = checked(job.Fence + 1);
        job.LeaseUntilUtc = NormalizeUtc(now.Add(lease));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(new(authorizedScope, job.ScheduleId), new(job.Id), job.Attempt, job.Fence, job.LeaseUntilUtc.Value);
    }

    /// <summary>Reads the payload associated with an unexpired, exact lease; never returns another project's job.</summary>
    public async Task<ScheduledJobPayload?> ReadClaimedPayloadAsync(
        JobClaim claim, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (claim.Schedule.Scope != authorizedScope) return null;
        var now = NormalizeUtc(clock.GetUtcNow());
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var row = await Fence(db, claim, now).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (row is null) return null;
        using var json = JsonDocument.Parse(row.PayloadJson);
        return new(row.HandlerId, row.HandlerVersion, row.RevisionDigest, json.RootElement.Clone());
    }

    public async Task<JobOutcome> FinishAsync(JobClaim claim, bool completed, string? safeCode,
        CancellationToken cancellationToken, bool allowRetry = true)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (claim.Schedule.Scope != authorizedScope || claim.Attempt is < 1 or > MaxAttempts || claim.Fence < 1)
            return new(JobDisposition.StaleClaim, null, "JOB_STALE_CLAIM");
        if (!completed && !Token(safeCode))
            throw new ArgumentException("A stable non-sensitive error code is required.");

        var now = NormalizeUtc(clock.GetUtcNow());
        var retry = !completed && allowRetry && claim.Attempt < MaxAttempts;
        var next = retry ? NormalizeUtc(now.AddSeconds(5 * (1 << (claim.Attempt - 1)))) : (DateTimeOffset?)null;
        var status = completed ? Completed : retry ? Ready : DeadLetter;
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var update = await Fence(db, claim, now).ExecuteUpdateAsync(setters => setters
            .SetProperty(item => item.Status, status)
            .SetProperty(item => item.DueAtUtc, item => next ?? item.DueAtUtc)
            .SetProperty(item => item.OutcomeCode, completed ? null : safeCode)
            .SetProperty(item => item.LeaseUntilUtc, (DateTimeOffset?)null)
            .SetProperty(item => item.Worker, (string?)null), cancellationToken);
        return update == 1
            ? new(completed ? JobDisposition.Completed : retry ? JobDisposition.RetryScheduled : JobDisposition.DeadLetter,
                next, completed ? null : safeCode)
            : new(JobDisposition.StaleClaim, null, "JOB_STALE_CLAIM");
    }

    private IQueryable<DomainJobRow> Scope(DomainJobDbContext db) => db.Jobs.Where(item =>
        item.WorkspaceId == authorizedScope.WorkspaceId && item.ProjectId == authorizedScope.ProjectId);

    private IQueryable<DomainJobRow> Fence(DomainJobDbContext db, JobClaim claim, DateTimeOffset now) =>
        Scope(db).Where(item => item.Id == claim.JobId.Value && item.ScheduleId == claim.Schedule.ScheduleId &&
            item.Status == Claimed && item.Attempt == claim.Attempt && item.Fence == claim.Fence &&
            item.LeaseUntilUtc == claim.LeaseUntilUtc && item.LeaseUntilUtc > now);

    internal static string? Validate(JobScheduleRef schedule, ScheduledJobPayload payload)
    {
        if (schedule.Scope.WorkspaceId == Guid.Empty || !Token(schedule.Scope.ProjectId) ||
            !Token(schedule.ScheduleId) || !Token(payload.HandlerId) || !Token(payload.HandlerVersion) ||
            payload.RevisionDigest is not { Length: 64 } digest || !digest.All(Uri.IsHexDigit) ||
            payload.Data.ValueKind != JsonValueKind.Object || !ValidDocument(payload.Data, 0))
            return "JOB_PAYLOAD_INVALID";

        return Encoding.UTF8.GetByteCount(payload.Data.GetRawText()) > 64 * 1024
            ? "JOB_PAYLOAD_TOO_LARGE"
            : null;
    }

    private static bool ValidDocument(JsonElement value, int depth)
    {
        if (depth > 16) return false;
        if (value.ValueKind == JsonValueKind.Array)
            return value.EnumerateArray().All(child => ValidDocument(child, depth + 1));
        if (value.ValueKind != JsonValueKind.Object) return true;
        var names = new HashSet<string>(StringComparer.Ordinal);
        return value.EnumerateObject().All(child => names.Add(child.Name) && ValidDocument(child.Value, depth + 1));
    }

    private static bool Token(string? value) => value is { Length: > 0 and <= 128 } &&
        value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '.' or '-' or '_' or ':');

    private static DateTimeOffset NormalizeUtc(DateTimeOffset time)
    {
        var ticks = time.UtcTicks;
        return new(ticks - ticks % 10, TimeSpan.Zero);
    }

    private static ContractResult<ScheduledJobId> Failure(ContractStatus status, string code) =>
        new(status, default, [new(code, "The scheduled job occurrence was not accepted.")]);
}
