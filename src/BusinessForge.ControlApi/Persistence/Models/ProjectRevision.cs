namespace BusinessForge.ControlApi.Persistence.Models;

public sealed class ProjectRevision
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string ProjectId { get; set; } = string.Empty;
    public Guid? ParentRevisionId { get; set; }
    public string BaseRevisionKey { get; set; } = "ROOT";
    public string Digest { get; set; } = string.Empty;
    public string CanonicalSnapshot { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
