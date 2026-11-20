using System.Text.Json;
using BusinessForge.ControlApi.Auth.Models;
using Microsoft.AspNetCore.Identity;

namespace BusinessForge.ControlApi.Auth.Services;

/// <summary>
/// File‑based store for WorkspaceMembership entities.
/// Persists memberships in a single JSON file under the .businessforge/identity directory.
/// </summary>
public sealed class FileWorkspaceMembershipStore : IDisposable
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public FileWorkspaceMembershipStore(string workspaceRoot)
    {
        var root = Path.GetFullPath(workspaceRoot);
        var dir = Path.Combine(root, ".businessforge", "identity");
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, "memberships.json");
        if (!File.Exists(_filePath))
        {
            File.WriteAllText(_filePath, "[]");
        }
    }

    private async Task<IList<WorkspaceMembership>> LoadAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var text = await File.ReadAllTextAsync(_filePath, ct);
            var list = JsonSerializer.Deserialize<List<WorkspaceMembership>>(text, _jsonOptions) ?? new();
            return list;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveAsync(IList<WorkspaceMembership> memberships, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var json = JsonSerializer.Serialize(memberships, _jsonOptions);
            var temp = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllTextAsync(temp, json, ct);
            File.Move(temp, _filePath, overwrite: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Adds a new membership. Fails if the UserId already exists (one membership per user).
    /// </summary>
    public async Task<IdentityResult> AddAsync(WorkspaceMembership membership, CancellationToken ct)
    {
        var memberships = await LoadAsync(ct);
        if (memberships.Any(m => m.UserId == membership.UserId))
            return IdentityResult.Failed(new IdentityError { Description = "User already has a workspace membership." });

        memberships.Add(membership);
        await SaveAsync(memberships, ct);
        return IdentityResult.Success;
    }

    /// <summary>
    /// Returns the membership for the given UserId, or null if not found.
    /// </summary>
    public async Task<WorkspaceMembership?> GetByUserIdAsync(Guid userId, CancellationToken ct)
    {
        var memberships = await LoadAsync(ct);
        return memberships.FirstOrDefault(m => m.UserId == userId);
    }

    /// <summary>
    /// Returns all memberships for the given WorkspaceId.
    /// </summary>
    public async Task<IReadOnlyList<WorkspaceMembership>> GetByWorkspaceIdAsync(Guid workspaceId, CancellationToken ct)
    {
        var memberships = await LoadAsync(ct);
        return memberships.Where(m => m.WorkspaceId == workspaceId).ToList().AsReadOnly();
    }

    /// <summary>
    /// Sets the IsActive flag for the user's membership.
    /// </summary>
    public async Task<IdentityResult> SetActiveAsync(Guid userId, bool isActive, CancellationToken ct)
    {
        var memberships = await LoadAsync(ct);
        var membership = memberships.FirstOrDefault(m => m.UserId == userId);
        if (membership is null)
            return IdentityResult.Failed(new IdentityError { Description = "Membership not found." });

        membership.IsActive = isActive;
        await SaveAsync(memberships, ct);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> SetRoleAsync(Guid userId, Role role, CancellationToken ct)
    {
        var memberships = await LoadAsync(ct);
        var membership = memberships.FirstOrDefault(m => m.UserId == userId);
        if (membership is null)
            return IdentityResult.Failed(new IdentityError { Description = "Membership not found." });

        membership.Role = role;
        await SaveAsync(memberships, ct);
        return IdentityResult.Success;
    }

    public void Dispose() { /* No unmanaged resources */ }
}
