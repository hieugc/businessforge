using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BusinessForge.ControlApi.Persistence;

public sealed class GenerationJobRegistry(MetadataDbContext db)
{
    public async Task<GenerationJob> CreateAsync(Guid workspaceId, string idempotencyKey, string projectId, string manifestVersion, CancellationToken cancellationToken = default)
    {
        var existing = await db.GenerationJobs.SingleOrDefaultAsync(
            job => job.WorkspaceId == workspaceId && job.IdempotencyKey == idempotencyKey,
            cancellationToken);
        if (existing is not null)
            return existing;

        var job = new GenerationJob
        {
            WorkspaceId = workspaceId,
            IdempotencyKey = idempotencyKey,
            ProjectId = projectId,
            ManifestVersion = manifestVersion
        };
        db.GenerationJobs.Add(job);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return job;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(job).State = EntityState.Detached;
            return await db.GenerationJobs.SingleAsync(
                item => item.WorkspaceId == workspaceId && item.IdempotencyKey == idempotencyKey,
                cancellationToken);
        }
    }

    public async Task<GenerationJob?> ClaimNextAsync(string workerId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var jobs = await db.GenerationJobs
            .FromSqlRaw("SELECT * FROM generation_jobs WHERE status = 'Pending' ORDER BY created_at FOR UPDATE SKIP LOCKED LIMIT 1")
            .ToListAsync(cancellationToken);
        var job = jobs.SingleOrDefault();
        if (job is null)
            return null;

        job.Status = "Running";
        job.WorkerId = workerId;
        job.ClaimedAt = DateTimeOffset.UtcNow;
        job.AttemptCount++;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return job;
    }
}
