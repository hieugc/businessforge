namespace BusinessForge.ControlApi.Persistence.Models;

public sealed class GenerationJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string ProjectId { get; set; } = string.Empty;
    public Guid? RevisionId { get; set; }
    public string ManifestVersion { get; set; } = string.Empty;
    public string ManifestSha256 { get; set; } = string.Empty;
    public string ManifestSnapshot { get; set; } = string.Empty;
    public string? ArchitectureProfileId { get; set; }
    public string? ArchitectureProfileVersion { get; set; }
    public string? ArchitectureProfileSnapshot { get; set; }
    public string? ArchitectureProfileSha256 { get; set; }
    public string? ToolchainSnapshot { get; set; }
    public string? ToolchainSha256 { get; set; }
    public string? GenerationOptionsSnapshot { get; set; }
    public string? GenerationOptionsSha256 { get; set; }
    public string RequestFingerprint { get; set; } = string.Empty;
    public ICollection<GenerationArtifact> Artifacts { get; set; } = new List<GenerationArtifact>();
    public ICollection<GenerationJobExecution> Executions { get; set; } = new List<GenerationJobExecution>();
    public string Status { get; set; } = "Pending";
    public string? WorkerId { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset? LeaseExpiresAt { get; set; }
    public string? FailureCode { get; set; }
    public string? FailureDetail { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClaimedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
