using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BusinessForge.ControlApi.Persistence;

public sealed class RevisionConflictException(string message = "The project revision base is stale.")
    : Exception(message);

public sealed record CommitProjectRevisionRequest(
    Guid? BaseRevisionId,
    string CanonicalSnapshot,
    string Digest);

/// <summary>
/// Appends immutable project revisions. A unique workspace/project/base key is the
/// cross-process concurrency gate: only one writer can commit a child from a given base.
/// </summary>
public sealed class ProjectRevisionStore(MetadataDbContext db)
{
    private static readonly Regex ProjectIdPattern = new(
        "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<ProjectRevision> CommitAsync(
        Guid workspaceId,
        string projectId,
        Guid? expectedBaseRevisionId,
        string canonicalSnapshot,
        string digest,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("Workspace ID is required.", nameof(workspaceId));
        if (string.IsNullOrWhiteSpace(projectId) || !ProjectIdPattern.IsMatch(projectId))
            throw new ArgumentException("Project ID is invalid.", nameof(projectId));
        if (string.IsNullOrWhiteSpace(canonicalSnapshot) || canonicalSnapshot.Length > 4 * 1024 * 1024)
            throw new ArgumentException("Canonical snapshot must contain 1–4 MiB of JSON.", nameof(canonicalSnapshot));
        if (digest.Length != 64 || !digest.All(Uri.IsHexDigit))
            throw new ArgumentException("Revision digest must be a SHA-256 hex value.", nameof(digest));

        var actualDigest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalSnapshot)))
            .ToLowerInvariant();
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(actualDigest),
                Encoding.ASCII.GetBytes(digest.ToLowerInvariant())))
            throw new ArgumentException("Canonical snapshot does not match its SHA-256 digest.", nameof(digest));

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await ProjectRevisionLock.AcquireAsync(db, workspaceId, projectId, cancellationToken);
        var currentHead = await GetHeadAsync(workspaceId, projectId, cancellationToken);
        if (currentHead?.Id != expectedBaseRevisionId)
            throw new RevisionConflictException();

        var revision = new ProjectRevision
        {
            WorkspaceId = workspaceId,
            ProjectId = projectId,
            ParentRevisionId = expectedBaseRevisionId,
            BaseRevisionKey = expectedBaseRevisionId?.ToString("N") ?? "ROOT",
            Digest = actualDigest,
            CanonicalSnapshot = canonicalSnapshot,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.ProjectRevisions.Add(revision);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return revision;
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(revision).State = EntityState.Detached;
            throw new RevisionConflictException();
        }
    }

    public Task<ProjectRevision?> GetHeadAsync(
        Guid workspaceId,
        string projectId,
        CancellationToken cancellationToken = default) =>
        db.ProjectRevisions.AsNoTracking()
            .Where(item => item.WorkspaceId == workspaceId && item.ProjectId == projectId)
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<ProjectRevision?> GetAsync(
        Guid workspaceId,
        string projectId,
        Guid revisionId,
        CancellationToken cancellationToken = default) =>
        db.ProjectRevisions.AsNoTracking().SingleOrDefaultAsync(
            item => item.WorkspaceId == workspaceId &&
                    item.ProjectId == projectId &&
                    item.Id == revisionId,
            cancellationToken);
}
