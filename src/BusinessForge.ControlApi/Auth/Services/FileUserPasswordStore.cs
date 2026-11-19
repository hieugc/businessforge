using Microsoft.AspNetCore.Identity;
using BusinessForge.ControlApi.Auth.Models;

namespace BusinessForge.ControlApi.Auth.Services;

/// <summary>
/// Wrapper that provides password hashing capabilities using ASP.NET Core Identity's PasswordHasher.
/// </summary>
public sealed class FileUserPasswordStore : IUserPasswordStore<User>
{
    private readonly FileUserStore _inner;
    private readonly PasswordHasher<User> _hasher = new();

    public FileUserPasswordStore(FileUserStore inner)
    {
        _inner = inner;
    }

    public async Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken)
    {
        return await _inner.CreateAsync(user, cancellationToken);
    }

    public async Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken)
    {
        return await _inner.DeleteAsync(user, cancellationToken);
    }

    public async Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        return await _inner.FindByIdAsync(userId, cancellationToken);
    }

    public async Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
    {
        return await _inner.FindByNameAsync(normalizedUserName, cancellationToken);
    }

    public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken)
    {
        return _inner.GetUserIdAsync(user, cancellationToken);
    }

    public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken)
    {
        return _inner.GetUserNameAsync(user, cancellationToken);
    }

    public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken)
    {
        return _inner.SetUserNameAsync(user, userName, cancellationToken);
    }

    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken)
    {
        return _inner.GetNormalizedUserNameAsync(user, cancellationToken);
    }

    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken)
    {
        return _inner.SetNormalizedUserNameAsync(user, normalizedName, cancellationToken);
    }

    public async Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken)
    {
        return await _inner.UpdateAsync(user, cancellationToken);
    }

    public void Dispose()
    {
        _inner.Dispose();
    }

    public Task SetPasswordHashAsync(User user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.PasswordHash = passwordHash;
        return Task.CompletedTask;
    }

    public Task<string?> GetPasswordHashAsync(User user, CancellationToken cancellationToken)
    {
        return Task.FromResult<string?>(user.PasswordHash);
    }

    public Task<bool> HasPasswordAsync(User user, CancellationToken cancellationToken)
    {
        return Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));
    }

    /// <summary>
    /// Hashes a plaintext password using ASP.NET Core Identity's PasswordHasher (PBKDF2, SHA-256, 100k iterations).
    /// </summary>
    public string HashPassword(string password)
    {
        return _hasher.HashPassword(null, password);
    }

    /// <summary>
    /// Verifies a plaintext password against a stored hash.
    /// </summary>
    public PasswordVerificationResult VerifyHashedPassword(User user, string password)
    {
        try
        {
            return _hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        }
        catch (FormatException)
        {
            return PasswordVerificationResult.Failed;
        }
    }
}
