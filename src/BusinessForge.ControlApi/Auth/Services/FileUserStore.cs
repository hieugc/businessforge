using System.Collections.Concurrent;
using System.Text.Json;
using BusinessForge.ControlApi.Auth.Models;
using Microsoft.AspNetCore.Identity;

namespace BusinessForge.ControlApi.Auth.Services;

/// <summary>
/// File‑based implementation of <see cref="IUserStore{User}"/>.
/// Persists users in a single JSON file under the .businessforge directory.
/// </summary>
public sealed class FileUserStore : IUserStore<User>, IUserPasswordStore<User>
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public FileUserStore(string workspaceRoot)
    {
        var root = Path.GetFullPath(workspaceRoot);
        var dir = Path.Combine(root, ".businessforge", "identity");
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, "users.json");
        // Ensure file exists.
        if (!File.Exists(_filePath))
        {
            File.WriteAllText(_filePath, "[]");
        }
    }

    // ---------- Helper models ----------
    private sealed record StoredUser(
        string Id,
        string UserName,
        string NormalizedUserName,
        string? PasswordHash,
        Guid WorkspaceId,
        int Role,
        DateTimeOffset CreatedAt,
        bool IsActive);

    private async Task<IList<StoredUser>> LoadAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var text = await File.ReadAllTextAsync(_filePath, ct);
            var list = JsonSerializer.Deserialize<List<StoredUser>>(text, _jsonOptions) ?? new();
            return list;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveAsync(IList<StoredUser> users, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var json = JsonSerializer.Serialize(users, _jsonOptions);
            var temp = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllTextAsync(temp, json, ct);
            File.Move(temp, _filePath, overwrite: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    // ---------- IUserStore implementation ----------
    public async Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken)
    {
        var users = await LoadAsync(cancellationToken);
        if (users.Any(u => u.Id == user.Id))
            return IdentityResult.Failed(new IdentityError { Description = "User with same Id already exists." });

        var stored = new StoredUser(
            user.Id,
            user.UserName ?? string.Empty,
            user.NormalizedUserName ?? string.Empty,
            user.PasswordHash,
            user.WorkspaceId,
            (int)user.Role,
            user.CreatedAt,
            user.IsActive);
        users.Add(stored);
        await SaveAsync(users, cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken)
    {
        var users = await LoadAsync(cancellationToken);
        var list = users.ToList();
        var removed = list.RemoveAll(u => u.Id == user.Id) > 0;
        if (!removed) return IdentityResult.Failed(new IdentityError { Description = "User not found." });
        await SaveAsync(list, cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        var users = await LoadAsync(cancellationToken);
        var stored = users.FirstOrDefault(u => u.Id == userId);
        return stored is null ? null : FromStored(stored);
    }

    public async Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
    {
        var users = await LoadAsync(cancellationToken);
        var stored = users.FirstOrDefault(u => u.NormalizedUserName.Equals(normalizedUserName, StringComparison.OrdinalIgnoreCase));
        return stored is null ? null : FromStored(stored);
    }

    public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.Id.ToString());
    public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.UserName);
    public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken)
    {
        user.UserName = userName ?? string.Empty;
        return Task.CompletedTask;
    }
    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.NormalizedUserName);
    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken)
    {
        user.NormalizedUserName = normalizedName ?? string.Empty;
        return Task.CompletedTask;
    }

    public async Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken)
    {
        var users = await LoadAsync(cancellationToken);
        var existing = users.FirstOrDefault(u => u.Id == user.Id);
        if (existing is null)
            return IdentityResult.Failed(new IdentityError { Description = "User not found." });

        var stored = new StoredUser(
            user.Id,
            user.UserName ?? string.Empty,
            user.NormalizedUserName ?? string.Empty,
            user.PasswordHash,
            user.WorkspaceId,
            (int)user.Role,
            user.CreatedAt,
            user.IsActive);
        var list = users.ToList();
        var index = list.FindIndex(u => u.Id == user.Id);
        list[index] = stored;
        await SaveAsync(list, cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<IList<User>> ListAllAsync(CancellationToken cancellationToken)
    {
        var users = await LoadAsync(cancellationToken);
        return users.Select(FromStored).ToList();
    }

    public void Dispose() { /* No unmanaged resources */ }

    // ---------- IUserPasswordStore implementation ----------
    public Task SetPasswordHashAsync(User user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.PasswordHash = passwordHash;
        return Task.CompletedTask;
    }
    public Task<string?> GetPasswordHashAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.PasswordHash);
    public Task<bool> HasPasswordAsync(User user, CancellationToken cancellationToken) => Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));

    // ---------- Conversion helpers ----------
    private static User FromStored(StoredUser su)
    {
        return new User
        {
            Id = su.Id,
            UserName = su.UserName,
            NormalizedUserName = su.NormalizedUserName,
            PasswordHash = su.PasswordHash,
            WorkspaceId = su.WorkspaceId,
            Role = (Role)su.Role,
            CreatedAt = su.CreatedAt,
            IsActive = su.IsActive
        };
    }
}
