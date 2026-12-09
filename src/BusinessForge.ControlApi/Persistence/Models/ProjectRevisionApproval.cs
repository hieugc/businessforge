namespace BusinessForge.ControlApi.Persistence.Models;

public sealed class ProjectRevisionApproval
{
    public Guid Id { get; init; }
    public Guid WorkspaceId { get; init; }
    public required string ProjectId { get; init; }
    public Guid RevisionId { get; init; }
    public required string Digest { get; init; }
    public DateTimeOffset ApprovedAt { get; init; }
    public Guid ApprovedBy { get; init; }
}
