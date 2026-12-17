using System.Text.Json;
using System.Text.RegularExpressions;

namespace BusinessForge.Infrastructure.Persistence.Projects;

public sealed record WorkspaceDirectoryEntry(
    Guid Id,
    string Name,
    string Slug,
    string Region,
    string DefaultTargetStack,
    string Status,
    string Role,
    DateTimeOffset CreatedAtUtc);

public sealed class WorkspaceSlugConflictException(string slug)
    : Exception($"Workspace slug '{slug}' already exists.");

/// <summary>Manages workspace directory metadata and member access under .businessforge/workspaces.</summary>
public sealed class WorkspaceDirectoryStore
{
    private static readonly Regex SlugPattern = new("^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$", RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private sealed record WorkspaceMeta(
        Guid Id,
        string Name,
        string Slug,
        string Region,
        string DefaultTargetStack,
        string Status,
        DateTimeOffset CreatedAtUtc,
        Dictionary<string, string>? Members);

    private readonly string _workspaceRoot;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public WorkspaceDirectoryStore(string workspaceRoot)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot);
    }

    public async Task<IReadOnlyList<WorkspaceDirectoryEntry>> ListForUserAsync(
        string userId, Guid currentWorkspaceId, string currentRole, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var root = Path.Combine(_workspaceRoot, "workspaces");
            var results = new List<WorkspaceDirectoryEntry>();
            var seen = new HashSet<Guid>();

            if (Directory.Exists(root))
            {
                foreach (var dir in Directory.EnumerateDirectories(root))
                {
                    var metaPath = Path.Combine(dir, "workspace.json");
                    if (!File.Exists(metaPath)) continue;
                    var meta = JsonSerializer.Deserialize<WorkspaceMeta>(await File.ReadAllTextAsync(metaPath, ct), JsonOptions);
                    if (meta is null || meta.Id == Guid.Empty) continue;

                    string? memberRole = null;
                    if (meta.Members is not null && meta.Members.TryGetValue(userId, out var r))
                        memberRole = r;
                    else if (meta.Id == currentWorkspaceId)
                        memberRole = currentRole;

                    if (memberRole is null) continue;
                    seen.Add(meta.Id);
                    results.Add(new WorkspaceDirectoryEntry(
                        meta.Id,
                        string.IsNullOrWhiteSpace(meta.Name) ? meta.Id.ToString("D") : meta.Name,
                        string.IsNullOrWhiteSpace(meta.Slug) ? meta.Id.ToString("N")[..8] : meta.Slug,
                        string.IsNullOrWhiteSpace(meta.Region) ? "ap-southeast-1" : meta.Region,
                        string.IsNullOrWhiteSpace(meta.DefaultTargetStack) ? ".NET 10 + React + PostgreSQL" : meta.DefaultTargetStack,
                        string.IsNullOrWhiteSpace(meta.Status) ? "Active" : meta.Status,
                        memberRole,
                        meta.CreatedAtUtc == default ? DateTimeOffset.UtcNow : meta.CreatedAtUtc));
                }
            }

            if (currentWorkspaceId != Guid.Empty && !seen.Contains(currentWorkspaceId))
            {
                results.Add(new WorkspaceDirectoryEntry(
                    currentWorkspaceId,
                    $"Workspace {currentWorkspaceId.ToString("N")[..8]}",
                    currentWorkspaceId.ToString("N")[..12],
                    "ap-southeast-1",
                    ".NET 10 + React + PostgreSQL",
                    "Active",
                    currentRole,
                    DateTimeOffset.UtcNow));
            }

            return results.OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<WorkspaceDirectoryEntry> CreateAsync(
        string name, string slug, string region, string defaultTargetStack, string creatorUserId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Workspace name is required.");
        var normalizedSlug = (slug ?? string.Empty).Trim().ToLowerInvariant();
        if (!SlugPattern.IsMatch(normalizedSlug))
            throw new ArgumentException("Workspace slug must match ^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$.");

        await _gate.WaitAsync(ct);
        try
        {
            var root = Path.Combine(_workspaceRoot, "workspaces");
            Directory.CreateDirectory(root);
            foreach (var dir in Directory.EnumerateDirectories(root))
            {
                var existingPath = Path.Combine(dir, "workspace.json");
                if (!File.Exists(existingPath)) continue;
                var existing = JsonSerializer.Deserialize<WorkspaceMeta>(await File.ReadAllTextAsync(existingPath, ct), JsonOptions);
                if (existing is not null && string.Equals(existing.Slug, normalizedSlug, StringComparison.OrdinalIgnoreCase))
                    throw new WorkspaceSlugConflictException(normalizedSlug);
            }

            var id = Guid.NewGuid();
            var wsDir = Path.Combine(root, id.ToString("D"));
            Directory.CreateDirectory(wsDir);
            Directory.CreateDirectory(Path.Combine(wsDir, "state"));
            Directory.CreateDirectory(Path.Combine(wsDir, "manifests"));
            Directory.CreateDirectory(Path.Combine(wsDir, "settings"));

            var now = DateTimeOffset.UtcNow;
            var cleanRegion = string.IsNullOrWhiteSpace(region) ? "ap-southeast-1" : region.Trim();
            var cleanStack = string.IsNullOrWhiteSpace(defaultTargetStack) ? ".NET 10 + React + PostgreSQL" : defaultTargetStack.Trim();
            var members = new Dictionary<string, string>(StringComparer.Ordinal) { [creatorUserId] = "Admin" };
            var meta = new WorkspaceMeta(id, name.Trim(), normalizedSlug, cleanRegion, cleanStack, "Active", now, members);
            await File.WriteAllTextAsync(Path.Combine(wsDir, "workspace.json"), JsonSerializer.Serialize(meta, JsonOptions), ct);

            return new WorkspaceDirectoryEntry(id, meta.Name, meta.Slug, cleanRegion, cleanStack, "Active", "Admin", now);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<(bool Exists, string? MemberRole)> CheckMembershipAsync(
        Guid workspaceId, string userId, Guid currentWorkspaceId, string currentRole, CancellationToken ct = default)
    {
        if (workspaceId == currentWorkspaceId)
            return (true, currentRole);

        await _gate.WaitAsync(ct);
        try
        {
            var metaPath = Path.Combine(_workspaceRoot, "workspaces", workspaceId.ToString("D"), "workspace.json");
            if (!File.Exists(metaPath))
                return (false, null);

            var meta = JsonSerializer.Deserialize<WorkspaceMeta>(await File.ReadAllTextAsync(metaPath, ct), JsonOptions);
            if (meta is null)
                return (false, null);

            if (meta.Members is not null && meta.Members.TryGetValue(userId, out var role))
                return (true, role);

            return (true, null);
        }
        finally
        {
            _gate.Release();
        }
    }
}
