using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Features.Projects.Validate;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

public sealed class ProjectRevisionApprovalStore(MetadataDbContext db, ProjectRevisionStore revisions)
    : IRevisionApprovalWriter
{
    public async Task<ContractResult<RevisionApprovalReceipt>> ApproveAsync(
        WorkspaceProject project, Guid actorId, ApproveRevisionRequest request, CancellationToken cancellationToken)
    {
        if (project.WorkspaceId == Guid.Empty || actorId == Guid.Empty ||
            request.RevisionId == Guid.Empty || request.ExpectedHeadRevisionId == Guid.Empty ||
            request.Digest is not { Length: 64 } || !request.Digest.All(Uri.IsHexDigit))
            return Failure(ContractStatus.Rejected, "APPROVAL_INVALID", "Revision and SHA-256 are required.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await ProjectRevisionLock.AcquireAsync(db, project.WorkspaceId, project.ProjectId, cancellationToken);
        var head = await revisions.GetHeadAsync(project.WorkspaceId, project.ProjectId, cancellationToken);
        if (head is null || head.Id != request.RevisionId || head.Id != request.ExpectedHeadRevisionId ||
            !string.Equals(head.Digest, request.Digest, StringComparison.OrdinalIgnoreCase))
            return Failure(ContractStatus.Conflict, "APPROVAL_STALE", "Revision changed. Review the current head again.");

        // Retrying an already approved head returns its original actor/time, not a second audit row.
        var current = await db.ProjectRevisionApprovals.AsNoTracking().SingleOrDefaultAsync(
            x => x.WorkspaceId == project.WorkspaceId && x.ProjectId == project.ProjectId && x.RevisionId == head.Id,
            cancellationToken);
        if (current is null)
        {
            current = new ProjectRevisionApproval
            {
                Id = Guid.NewGuid(), WorkspaceId = project.WorkspaceId, ProjectId = project.ProjectId,
                RevisionId = head.Id, Digest = head.Digest, ApprovedAt = DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),
                ApprovedBy = actorId
            };
            db.ProjectRevisionApprovals.Add(current);
            await db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return new(ContractStatus.Success, new(current.RevisionId, current.Digest, current.ApprovedAt, current.ApprovedBy), []);
    }

    private static ContractResult<RevisionApprovalReceipt> Failure(ContractStatus status, string code, string message) =>
        new(status, null, [new(code, message)]);
}
