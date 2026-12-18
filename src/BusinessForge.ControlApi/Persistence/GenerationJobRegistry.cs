using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using System.Security.Cryptography;
using System.Text;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.Infrastructure.Persistence.Projects;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BusinessForge.ControlApi.Persistence;

public sealed class IdempotencyConflictException : Exception;

public sealed record GenerationArtifactInput(string Kind, string RelativePath, string Sha256, long SizeBytes);
public sealed record GenerationLeaseOptions(TimeSpan Duration, int MaxAttempts)
{
    public static GenerationLeaseOptions Default { get; } = new(TimeSpan.FromMinutes(5), 3);
}

public sealed class GenerationJobRegistry(MetadataDbContext db, GenerationArtifactStore artifactStore, GenerationLeaseOptions? leaseOptions = null)
{
    private readonly GenerationLeaseOptions _leaseOptions = leaseOptions ?? GenerationLeaseOptions.Default;
    public Task<(GenerationJob Job, bool Created)> CreateAsync(
        Guid workspaceId, string idempotencyKey, string projectId, string manifestVersion,
        string manifestSha256, string manifestSnapshot, CancellationToken cancellationToken = default) =>
        CreateCoreAsync(workspaceId, idempotencyKey, projectId, manifestVersion, manifestSha256, manifestSnapshot, null, null, null, cancellationToken);

    public Task<(GenerationJob Job, bool Created)> CreateAsync(
        Guid workspaceId, string idempotencyKey, string projectId, string manifestVersion,
        string manifestSha256, string manifestSnapshot, Guid? revisionId, CancellationToken cancellationToken = default) =>
        CreateCoreAsync(workspaceId, idempotencyKey, projectId, manifestVersion, manifestSha256, manifestSnapshot, null, null, revisionId, cancellationToken);

    public Task<(GenerationJob Job, bool Created)> CreateAsync(
        Guid workspaceId, string idempotencyKey, string projectId, string manifestVersion,
        string manifestSha256, string manifestSnapshot, PinnedArchitectureProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArchitectureProfileCatalog.ValidatePinned(profile);
        return CreateCoreAsync(workspaceId, idempotencyKey, projectId, manifestVersion, manifestSha256, manifestSnapshot, profile, null, null, cancellationToken);
    }

    public Task<(GenerationJob Job, bool Created)> CreateAsync(
        Guid workspaceId, string idempotencyKey, string projectId, string manifestVersion,
        string manifestSha256, string manifestSnapshot, PinnedArchitectureProfile profile,
        PinnedGenerationOptions options, CancellationToken cancellationToken = default)
    {
        ArchitectureProfileCatalog.ValidatePinned(profile);
        ArgumentNullException.ThrowIfNull(options);
        return CreateCoreAsync(workspaceId, idempotencyKey, projectId, manifestVersion,
            manifestSha256, manifestSnapshot, profile, options, null, cancellationToken);
    }

    public Task<(GenerationJob Job, bool Created)> CreateAsync(
        Guid workspaceId, string idempotencyKey, string projectId, string manifestVersion,
        string manifestSha256, string manifestSnapshot, PinnedArchitectureProfile profile,
        PinnedGenerationOptions options, Guid? revisionId, CancellationToken cancellationToken = default)
    {
        ArchitectureProfileCatalog.ValidatePinned(profile);
        ArgumentNullException.ThrowIfNull(options);
        return CreateCoreAsync(workspaceId, idempotencyKey, projectId, manifestVersion,
            manifestSha256, manifestSnapshot, profile, options, revisionId, cancellationToken);
    }

    private async Task<(GenerationJob Job, bool Created)> CreateCoreAsync(
        Guid workspaceId, string idempotencyKey, string projectId, string manifestVersion,
        string manifestSha256, string manifestSnapshot, PinnedArchitectureProfile? profile,
        PinnedGenerationOptions? options, Guid? revisionId, CancellationToken cancellationToken)
    {
        idempotencyKey = idempotencyKey.Trim();
        if (idempotencyKey.Length is < 1 or > 200)
            throw new ArgumentException("Idempotency-Key must contain 1–200 characters.", nameof(idempotencyKey));
        if (string.IsNullOrWhiteSpace(projectId) || projectId.Length > 100)
            throw new ArgumentException("Project id must contain 1–100 characters.", nameof(projectId));
        if (string.IsNullOrWhiteSpace(manifestVersion) || manifestVersion.Length > 100)
            throw new ArgumentException("Manifest version must contain 1–100 characters.", nameof(manifestVersion));
        if (manifestSha256.Length != 64 || !manifestSha256.All(Uri.IsHexDigit))
            throw new ArgumentException("Manifest SHA-256 is invalid.", nameof(manifestSha256));
        var actualDigest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(manifestSnapshot))).ToLowerInvariant();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(actualDigest), Encoding.ASCII.GetBytes(manifestSha256.ToLowerInvariant())))
            throw new ArgumentException("Manifest snapshot does not match its SHA-256.", nameof(manifestSnapshot));

        var fingerprintInput = profile is null
            ? projectId + "\n" + manifestVersion + "\n" + actualDigest
            : string.Join("\n", projectId, manifestVersion, actualDigest, profile.Id,
                profile.Version, profile.Sha256, profile.ToolchainSha256);
        if (options is not null)
            fingerprintInput += "\n" + options.Sha256;
        if (revisionId is not null)
            fingerprintInput += "\n" + revisionId.Value.ToString("D");
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprintInput))).ToLowerInvariant();
        var existing = await db.GenerationJobs.SingleOrDefaultAsync(
            job => job.WorkspaceId == workspaceId && job.IdempotencyKey == idempotencyKey,
            cancellationToken);
        if (existing is not null)
            return EnsureSameRequest(existing, fingerprint);

        var job = new GenerationJob
        {
            WorkspaceId = workspaceId,
            IdempotencyKey = idempotencyKey,
            ProjectId = projectId,
            RevisionId = revisionId,
            ManifestVersion = manifestVersion,
            ManifestSha256 = actualDigest,
            ManifestSnapshot = manifestSnapshot,
            ArchitectureProfileId = profile?.Id,
            ArchitectureProfileVersion = profile?.Version,
            ArchitectureProfileSnapshot = profile?.Snapshot,
            ArchitectureProfileSha256 = profile?.Sha256,
            ToolchainSnapshot = profile?.ToolchainSnapshot,
            ToolchainSha256 = profile?.ToolchainSha256,
            GenerationOptionsSnapshot = options?.Snapshot,
            GenerationOptionsSha256 = options?.Sha256,
            RequestFingerprint = fingerprint
        };
        db.GenerationJobs.Add(job);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return (job, true);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(job).State = EntityState.Detached;
            var winner = await db.GenerationJobs.SingleAsync(
                item => item.WorkspaceId == workspaceId && item.IdempotencyKey == idempotencyKey,
                cancellationToken);
            return EnsureSameRequest(winner, fingerprint);
        }
    }

    public Task<GenerationJob?> GetAsync(Guid workspaceId, Guid jobId, CancellationToken cancellationToken = default) =>
        db.GenerationJobs.AsNoTracking().Include(job => job.Artifacts).Include(job => job.Executions)
            .SingleOrDefaultAsync(job => job.WorkspaceId == workspaceId && job.Id == jobId, cancellationToken);

    public Task<GenerationArtifact?> GetArtifactAsync(Guid workspaceId, Guid jobId, Guid artifactId, CancellationToken cancellationToken = default) =>
        db.GenerationArtifacts.AsNoTracking()
            .Where(artifact => artifact.Id == artifactId && artifact.JobId == jobId && artifact.Job.WorkspaceId == workspaceId)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task CompleteAsync(Guid jobId, string workerId, int attemptCount, IReadOnlyCollection<GenerationArtifactInput> artifacts, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var workspaceId = await db.GenerationJobs
            .Where(item => item.Id == jobId)
            .Select(item => (Guid?)item.WorkspaceId)
            .SingleOrDefaultAsync(cancellationToken);
        if (workspaceId is null)
            throw new InvalidOperationException("The job is not owned by this worker attempt.");

        var verifiedArtifacts = new List<GenerationArtifactInput>(artifacts.Count);
        foreach (var artifact in artifacts)
        {
            var verified = await artifactStore.DescribeAsync(workspaceId.Value, jobId, artifact.Kind, artifact.RelativePath, cancellationToken);
            if (artifact.SizeBytes != verified.SizeBytes
                || !string.Equals(artifact.Sha256, verified.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Artifact metadata does not match generated file content.", nameof(artifacts));
            verifiedArtifacts.Add(verified);
        }

        var updated = await db.GenerationJobs
            .Where(item => item.Id == jobId
                && item.Status == "Running"
                && item.WorkerId == workerId
                && item.AttemptCount == attemptCount
                && (item.LeaseExpiresAt == null || item.LeaseExpiresAt >= now))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.Status, "Completed")
                .SetProperty(item => item.LeaseExpiresAt, (DateTimeOffset?)null)
                .SetProperty(item => item.CompletedAt, now), cancellationToken);
        if (updated != 1)
            throw new InvalidOperationException("The job is not owned by this worker attempt.");

        await db.GenerationJobExecutions
            .Where(exec => exec.JobId == jobId && exec.AttemptNumber == attemptCount && exec.Status == "Running")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(exec => exec.Status, "Completed")
                .SetProperty(exec => exec.FinishedAt, now), cancellationToken);

        var existingPaths = await db.GenerationArtifacts
            .Where(item => item.JobId == jobId)
            .Select(item => item.RelativePath)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var verified in verifiedArtifacts)
        {
            if (existingPaths.Contains(verified.RelativePath))
                continue;
            db.GenerationArtifacts.Add(new GenerationArtifact
            {
                JobId = jobId,
                Kind = verified.Kind,
                RelativePath = verified.RelativePath,
                Sha256 = verified.Sha256,
                SizeBytes = verified.SizeBytes
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<GenerationJob?> ClaimNextAsync(string workerId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(workerId) || workerId.Length > 200)
            throw new ArgumentException("Worker id must contain 1–200 characters.", nameof(workerId));
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        await db.GenerationJobExecutions
            .Where(exec => exec.Status == "Running"
                && db.GenerationJobs.Any(job => job.Id == exec.JobId && job.Status == "Running" && job.LeaseExpiresAt < now && job.AttemptCount == exec.AttemptNumber))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(exec => exec.Status, "LeaseExpired")
                .SetProperty(exec => exec.FinishedAt, now)
                .SetProperty(exec => exec.FailureCode, "LeaseExpired"), cancellationToken);

        await db.GenerationJobs.Where(item => item.Status == "Running"
                && item.LeaseExpiresAt < now && item.AttemptCount >= _leaseOptions.MaxAttempts)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.Status, "Failed")
                .SetProperty(item => item.WorkerId, (string?)null)
                .SetProperty(item => item.LeaseExpiresAt, (DateTimeOffset?)null)
                .SetProperty(item => item.FailureCode, "LeaseExpired"), cancellationToken);
        var jobs = await db.GenerationJobs.FromSqlInterpolated($"""
            SELECT * FROM generation_jobs
            WHERE (status = 'Pending' OR (status = 'Running' AND lease_expires_at < {now}))
              AND attempt_count < {_leaseOptions.MaxAttempts}
            ORDER BY created_at FOR UPDATE SKIP LOCKED LIMIT 1
            """).ToListAsync(cancellationToken);
        var job = jobs.SingleOrDefault();
        if (job is null)
        {
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        job.Status = "Running";
        job.WorkerId = workerId;
        job.ClaimedAt = now;
        job.LeaseExpiresAt = now.Add(_leaseOptions.Duration);
        job.FailureCode = null;
        job.FailureDetail = null;
        job.AttemptCount++;
        db.GenerationJobExecutions.Add(new GenerationJobExecution
        {
            JobId = job.Id,
            AttemptNumber = job.AttemptCount,
            WorkerId = workerId,
            Status = "Running",
            StartedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return job;
    }

    public async Task<bool> RenewLeaseAsync(Guid jobId, string workerId, int attemptCount, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var updated = await db.GenerationJobs.Where(item => item.Id == jobId
                && item.Status == "Running" && item.WorkerId == workerId && item.AttemptCount == attemptCount
                && item.LeaseExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.LeaseExpiresAt, now.Add(_leaseOptions.Duration)), cancellationToken);
        return updated == 1;
    }

    public async Task FailAsync(Guid jobId, string workerId, int attemptCount, string failureCode, string failureDetail, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var job = await db.GenerationJobs.SingleOrDefaultAsync(item => item.Id == jobId && item.Status == "Running"
                && item.WorkerId == workerId && item.AttemptCount == attemptCount, cancellationToken)
            ?? throw new InvalidOperationException("The job is not owned by this worker attempt.");
        var sanitizedCode = Sanitize(failureCode, 100);
        const string sanitizedDetail = "Generation attempt failed; see structured logs for the exception type.";
        job.Status = job.AttemptCount >= _leaseOptions.MaxAttempts ? "Failed" : "Pending";
        job.WorkerId = null;
        job.LeaseExpiresAt = null;
        job.FailureCode = sanitizedCode;
        job.FailureDetail = sanitizedDetail;

        await db.GenerationJobExecutions
            .Where(exec => exec.JobId == jobId && exec.AttemptNumber == attemptCount && exec.Status == "Running")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(exec => exec.Status, "Failed")
                .SetProperty(exec => exec.FinishedAt, now)
                .SetProperty(exec => exec.FailureCode, sanitizedCode)
                .SetProperty(exec => exec.FailureDetail, sanitizedDetail), cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> CancelAsync(Guid workspaceId, Guid jobId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var updated = await db.GenerationJobs
            .Where(item => item.WorkspaceId == workspaceId && item.Id == jobId
                && (item.Status == "Pending" || item.Status == "Running"))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.Status, "Cancelled")
                .SetProperty(item => item.WorkerId, (string?)null)
                .SetProperty(item => item.LeaseExpiresAt, (DateTimeOffset?)null)
                .SetProperty(item => item.CompletedAt, now), cancellationToken);
        if (updated != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await db.GenerationJobExecutions
            .Where(exec => exec.JobId == jobId && exec.Status == "Running")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(exec => exec.Status, "Cancelled")
                .SetProperty(exec => exec.FinishedAt, now), cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static string Sanitize(string value, int maximumLength) =>
        new string(value.Where(character => !char.IsControl(character)).Take(maximumLength).ToArray());

    private static (GenerationJob Job, bool Created) EnsureSameRequest(GenerationJob job, string fingerprint)
    {
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(job.RequestFingerprint), Encoding.UTF8.GetBytes(fingerprint)))
            throw new IdempotencyConflictException();
        return (job, false);
    }
}
