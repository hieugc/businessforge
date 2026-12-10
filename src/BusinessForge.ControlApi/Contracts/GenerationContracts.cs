public sealed record CreateGenerationJobRequest(string ManifestVersion, string ManifestSha256);
public sealed record GenerationArtifactResponse(Guid Id, string Kind, string RelativePath, string Sha256, long SizeBytes);
public sealed record GenerationExecutionResponse(Guid Id, int AttemptNumber, string WorkerId, string Status, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string? FailureCode, string? FailureDetail);
public sealed record GenerationJobResponse(Guid Id, string Status, string ProjectId, string ManifestVersion, string ManifestSha256,
    int AttemptCount, DateTimeOffset CreatedAt, DateTimeOffset? ClaimedAt, DateTimeOffset? CompletedAt,
    IReadOnlyList<GenerationArtifactResponse> ArtifactRefs)
{
    public Guid? RevisionId { get; init; }
    public string? ArchitectureProfileId { get; init; }
    public string? ArchitectureProfileVersion { get; init; }
    public string? ArchitectureProfileSha256 { get; init; }
    public string? ToolchainSha256 { get; init; }
    public string? GenerationOptionsSha256 { get; init; }
    public System.Text.Json.JsonElement? GenerationOptions { get; init; }
    public IReadOnlyList<GenerationExecutionResponse> ExecutionHistory { get; init; } = [];

    public static GenerationJobResponse From(BusinessForge.ControlApi.Persistence.Models.GenerationJob job) => new(
        job.Id, job.Status, job.ProjectId, job.ManifestVersion, job.ManifestSha256, job.AttemptCount, job.CreatedAt,
        job.ClaimedAt, job.CompletedAt,
        job.Artifacts.Select(item => new GenerationArtifactResponse(item.Id, item.Kind, item.RelativePath, item.Sha256, item.SizeBytes)).ToList())
    {
        RevisionId = job.RevisionId,
        ArchitectureProfileId = job.ArchitectureProfileId,
        ArchitectureProfileVersion = job.ArchitectureProfileVersion,
        ArchitectureProfileSha256 = job.ArchitectureProfileSha256,
        ToolchainSha256 = job.ToolchainSha256,
        GenerationOptionsSha256 = job.GenerationOptionsSha256,
        GenerationOptions = job.GenerationOptionsSnapshot is { } snapshot
            ? System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(snapshot) : null,
        ExecutionHistory = job.Executions
            .OrderBy(item => item.AttemptNumber)
            .Select(item => new GenerationExecutionResponse(
                item.Id, item.AttemptNumber, item.WorkerId, item.Status,
                item.StartedAt, item.FinishedAt, item.FailureCode, item.FailureDetail))
            .ToList()
    };
}
