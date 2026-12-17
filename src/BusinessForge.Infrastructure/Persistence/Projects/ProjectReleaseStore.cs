using System.Text.Json;

namespace BusinessForge.Infrastructure.Persistence.Projects;

public sealed record ProjectReleaseRecord(
    Guid Id,
    string ProjectId,
    string VersionTag,
    Guid GenerationJobId,
    Guid ArtifactId,
    string ArtifactSha256,
    string Status,
    string? PublishedCommitSha,
    DateTimeOffset? PublishedAtUtc,
    string Notes,
    long Version,
    DateTimeOffset CreatedAtUtc);

public sealed class ReleaseTagConflictException(string versionTag)
    : Exception($"Release tag '{versionTag}' already exists for this project.");

public sealed class ReleaseVersionConflictException(string message)
    : Exception(message);

/// <summary>Stores workspace-scoped product releases separate from Task Release and ZIP Artifacts.</summary>
public sealed class ProjectReleaseStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _workspaceRoot;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public ProjectReleaseStore(string workspaceRoot)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot);
    }

    public async Task<IReadOnlyList<ProjectReleaseRecord>> ListAsync(
        Guid workspaceId, string projectId, CancellationToken ct = default)
    {
        var path = ReleasesPath(workspaceId, projectId);
        await _gate.WaitAsync(ct);
        try
        {
            return (await ReadLockedAsync(path, ct))
                .OrderByDescending(r => r.CreatedAtUtc)
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProjectReleaseRecord> CreateCandidateAsync(
        Guid workspaceId, string projectId, string versionTag, Guid generationJobId,
        Guid artifactId, string artifactSha256, string notes, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(versionTag))
            throw new ArgumentException("VersionTag is required.");
        if (generationJobId == Guid.Empty || artifactId == Guid.Empty)
            throw new ArgumentException("GenerationJobId and ArtifactId are required.");
        if (string.IsNullOrWhiteSpace(artifactSha256) || artifactSha256.Trim().Length < 32)
            throw new ArgumentException("ArtifactSha256 is required.");

        var normalizedTag = versionTag.Trim();
        var path = ReleasesPath(workspaceId, projectId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await _gate.WaitAsync(ct);
        try
        {
            var list = await ReadLockedAsync(path, ct);
            if (list.Any(r => string.Equals(r.VersionTag, normalizedTag, StringComparison.OrdinalIgnoreCase)))
                throw new ReleaseTagConflictException(normalizedTag);

            var record = new ProjectReleaseRecord(
                Guid.NewGuid(),
                projectId.Trim(),
                normalizedTag,
                generationJobId,
                artifactId,
                artifactSha256.Trim(),
                "Candidate",
                null,
                null,
                notes?.Trim() ?? string.Empty,
                1L,
                DateTimeOffset.UtcNow);
            list.Add(record);
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(list, JsonOptions), ct);
            return record;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProjectReleaseRecord?> GetAsync(
        Guid workspaceId, string projectId, Guid releaseId, CancellationToken ct = default)
    {
        var path = ReleasesPath(workspaceId, projectId);
        await _gate.WaitAsync(ct);
        try
        {
            var list = await ReadLockedAsync(path, ct);
            return list.FirstOrDefault(r => r.Id == releaseId);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProjectReleaseRecord?> MarkPublishedAsync(
        Guid workspaceId, string projectId, Guid releaseId, long expectedVersion,
        string commitSha, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(commitSha))
            throw new ArgumentException("Published commit SHA is required.");

        var path = ReleasesPath(workspaceId, projectId);
        await _gate.WaitAsync(ct);
        try
        {
            var list = await ReadLockedAsync(path, ct);
            var index = list.FindIndex(r => r.Id == releaseId);
            if (index < 0) return null;

            var existing = list[index];
            if (existing.Version != expectedVersion)
                throw new ReleaseVersionConflictException("Release version has changed.");

            var updated = existing with
            {
                Status = "Published",
                PublishedCommitSha = commitSha.Trim(),
                PublishedAtUtc = DateTimeOffset.UtcNow,
                Version = existing.Version + 1L,
            };
            list[index] = updated;
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(list, JsonOptions), ct);
            return updated;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static async Task<List<ProjectReleaseRecord>> ReadLockedAsync(string path, CancellationToken ct)
    {
        if (!File.Exists(path)) return [];
        return JsonSerializer.Deserialize<List<ProjectReleaseRecord>>(await File.ReadAllTextAsync(path, ct), JsonOptions) ?? [];
    }

    private string ReleasesPath(Guid workspaceId, string projectId)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("WorkspaceId is required.");
        if (string.IsNullOrWhiteSpace(projectId) || projectId.Contains("..") || projectId.Contains('/') || projectId.Contains('\\'))
            throw new ArgumentException("Invalid project identifier.");
        return Path.Combine(_workspaceRoot, "workspaces", workspaceId.ToString("D"), "state", $"{projectId.Trim()}.releases.json");
    }
}
