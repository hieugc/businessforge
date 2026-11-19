namespace BusinessForge.ControlApi.Persistence.Models;

public sealed class GenerationJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string ProjectId { get; set; } = string.Empty;
    public string ManifestVersion { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public string? WorkerId { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClaimedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
