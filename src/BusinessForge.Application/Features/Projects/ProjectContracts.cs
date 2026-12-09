namespace BusinessForge.Application.Features.Projects;

public sealed record CreateProjectRequest(string Slug, string Name, string? Description);

public sealed record ManifestSnapshot(string Version, string Sha256, string Content);

public sealed record ProjectSettings
{
    public string ArchitectureProfileId { get; init; } = "modular-monolith-clean-ddd-vslice";
    public string ArchitectureProfileVersion { get; init; } = "1.0.0";
    public string DatabaseProvider { get; init; } = "PostgreSQL";
    public string BuildConfiguration { get; init; } = "Debug";
    public bool GenerateBackend { get; init; } = true;
    public bool GenerateFrontend { get; init; } = true;
}

public sealed record ProjectSummary(
    string Id,
    string Name,
    string Description,
    int EntityCount,
    string File,
    ProjectSettings Settings);
