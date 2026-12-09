using BusinessForge.Application.Abstractions;

namespace BusinessForge.Application.Features.Projects.Validate;

public sealed record ApproveRevisionRequest(Guid RevisionId, string Digest, Guid ExpectedHeadRevisionId);
public sealed record RevisionApprovalReceipt(
    Guid RevisionId, string Digest, DateTimeOffset ApprovedAt, Guid ApprovedBy);

/// <summary>Approve only the inspected head and preserve a single immutable receipt.</summary>
public interface IRevisionApprovalWriter
{
    Task<ContractResult<RevisionApprovalReceipt>> ApproveAsync(
        WorkspaceProject project, Guid actorId, ApproveRevisionRequest request, CancellationToken cancellationToken);
}
