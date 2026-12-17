using System.Text.Json;

namespace BusinessForge.Infrastructure.Persistence.Projects;

public sealed record ProjectRepositoryBindingRecord(
    string ProjectId,
    string Origin,
    string MainRef,
    string DisplayName,
    string ProjectRoot,
    long Version,
    DateTimeOffset UpdatedAtUtc);

public sealed class RepositoryBindingConflictException(string message) : Exception(message);

/// <summary>Stores workspace-scoped project repository bindings with optimistic concurrency.</summary>
public sealed class ProjectRepositoryBindingStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly string _workspaceRoot;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public ProjectRepositoryBindingStore(string workspaceRoot)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot);
    }

    public async Task<ProjectRepositoryBindingRecord?> GetAsync(
        Guid workspaceId, string projectId, CancellationToken ct = default)
    {
        var path = BindingPath(workspaceId, projectId);
        await _gate.WaitAsync(ct);
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<ProjectRepositoryBindingRecord>(
                await File.ReadAllTextAsync(path, ct), JsonOptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProjectRepositoryBindingRecord> SaveAsync(
        Guid workspaceId, string projectId, string remoteUrl, string branch,
        string projectRoot, long? expectedVersion, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(remoteUrl))
            throw new ArgumentException("RemoteUrl is required.");
        var trimmedUrl = remoteUrl.Trim();
        var trimmedBranch = string.IsNullOrWhiteSpace(branch) ? "main" : branch.Trim();
        var trimmedRoot = string.IsNullOrWhiteSpace(projectRoot) ? $"generated-apps/{projectId}" : projectRoot.Trim();

        var path = BindingPath(workspaceId, projectId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await _gate.WaitAsync(ct);
        try
        {
            ProjectRepositoryBindingRecord? existing = null;
            if (File.Exists(path))
            {
                existing = JsonSerializer.Deserialize<ProjectRepositoryBindingRecord>(
                    await File.ReadAllTextAsync(path, ct), JsonOptions);
            }

            if (existing is null)
            {
                if (expectedVersion is not null)
                    throw new RepositoryBindingConflictException("Repository binding does not exist for expectedVersion.");
            }
            else if (expectedVersion is null || existing.Version != expectedVersion.Value)
            {
                throw new RepositoryBindingConflictException("Repository binding version has changed.");
            }

            var nextVersion = existing is null ? 1L : existing.Version + 1L;
            var record = new ProjectRepositoryBindingRecord(
                projectId, trimmedUrl, trimmedBranch, trimmedUrl, trimmedRoot, nextVersion, DateTimeOffset.UtcNow);
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(record, JsonOptions), ct);
            return record;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteAsync(Guid workspaceId, string projectId, CancellationToken ct = default)
    {
        var path = BindingPath(workspaceId, projectId);
        await _gate.WaitAsync(ct);
        try
        {
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private string BindingPath(Guid workspaceId, string projectId)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("WorkspaceId is required.");
        if (string.IsNullOrWhiteSpace(projectId) || projectId.Contains("..") || projectId.Contains('/') || projectId.Contains('\\'))
            throw new ArgumentException("Invalid project identifier.");
        return Path.Combine(_workspaceRoot, "workspaces", workspaceId.ToString("D"), "state", $"{projectId.Trim()}.binding.json");
    }
}
