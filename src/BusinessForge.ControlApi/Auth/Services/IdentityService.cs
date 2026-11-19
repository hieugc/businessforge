using System.Text.RegularExpressions;
using BusinessForge.ControlApi.Auth.Models;
using Microsoft.AspNetCore.Identity;

namespace BusinessForge.ControlApi.Auth.Services;

/// <summary>
/// User identity operations: load by ID and create users with workspace assignment.
/// Enforces data-model.md constraints: one workspace per user, unique username
/// case-insensitive within a workspace, username pattern, and minimum password length.
/// </summary>
public sealed class IdentityService
{
    private static readonly Regex UsernamePattern = new(
        @"^[a-zA-Z0-9_-]+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private const int MinUsernameLength = 2;
    private const int MaxUsernameLength = 64;
    private const int MinPasswordLength = 6;

    private readonly FileUserStore _userStore;
    private readonly FileUserPasswordStore _passwordStore;
    private readonly FileWorkspaceMembershipStore _membershipStore;

    public IdentityService(
        FileUserStore userStore,
        FileUserPasswordStore passwordStore,
        FileWorkspaceMembershipStore membershipStore)
    {
        _userStore = userStore;
        _passwordStore = passwordStore;
        _membershipStore = membershipStore;
    }

    public FileUserStore UserStore => _userStore;
    public FileUserPasswordStore PasswordStore => _passwordStore;
    public FileWorkspaceMembershipStore MembershipStore => _membershipStore;

    /// <summary>
    /// Loads a user by ID, or null if not found.
    /// </summary>
    public async Task<User?> LoadUserByIdAsync(string userId, CancellationToken cancellationToken)
    {
        return await _userStore.FindByIdAsync(userId, cancellationToken);
    }

    /// <summary>
    /// Creates a new user with workspace assignment and a matching workspace membership.
    /// </summary>
    public async Task<CreateUserResult> CreateUserAsync(
        string username,
        string password,
        Guid workspaceId,
        Role role,
        CancellationToken cancellationToken)
    {
        var validation = Validate(username, password, role);
        if (validation is not null)
            return new CreateUserResult(IdentityResult.Failed(validation), null);

        var normalized = username.ToUpperInvariant();
        var existing = await _userStore.FindByNameAsync(normalized, cancellationToken);
        if (existing is not null)
            return new CreateUserResult(
                IdentityResult.Failed(new IdentityError
                {
                    Code = "DuplicateUserName",
                    Description = "A user with that username already exists in this workspace."
                }),
                null);

        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            UserName = username,
            NormalizedUserName = normalized,
            WorkspaceId = workspaceId,
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = true,
            PasswordHash = _passwordStore.HashPassword(password)
        };

        var createResult = await _userStore.CreateAsync(user, cancellationToken);
        if (!createResult.Succeeded)
            return new CreateUserResult(createResult, null);

        var membership = new WorkspaceMembership
        {
            UserId = Guid.Parse(user.Id),
            WorkspaceId = workspaceId,
            Role = role,
            JoinedAt = DateTimeOffset.UtcNow,
            IsActive = true
        };

        var membershipResult = await _membershipStore.AddAsync(membership, cancellationToken);
        if (!membershipResult.Succeeded)
        {
            await _userStore.DeleteAsync(user, cancellationToken);
            return new CreateUserResult(
                IdentityResult.Failed(new IdentityError
                {
                    Code = "MembershipCreationFailed",
                    Description = "Failed to create workspace membership for the new user."
                }),
                null);
        }

        return new CreateUserResult(IdentityResult.Success, user);
    }

    /// <summary>
    /// Updates a user with the provided fields.
    /// </summary>
    public async Task<UpdateUserResult> UpdateUserAsync(
        string userId,
        UpdateUserFields fields,
        CancellationToken cancellationToken)
    {
        var user = await LoadUserByIdAsync(userId, cancellationToken);
        if (user is null)
            return new UpdateUserResult(
                IdentityResult.Failed(new IdentityError { Description = "User not found." }),
                null);

        if (fields.Role.HasValue)
            user.Role = fields.Role.Value;
        if (fields.IsActive.HasValue)
            user.IsActive = fields.IsActive.Value;

        var result = await _userStore.UpdateAsync(user, cancellationToken);
        return result.Succeeded
            ? new UpdateUserResult(IdentityResult.Success, user)
            : new UpdateUserResult(result, null);
    }

    /// <summary>
    /// Deletes a user by ID.
    /// </summary>
    public async Task<IdentityResult> DeleteUserAsync(string userId, CancellationToken cancellationToken)
    {
        var user = await LoadUserByIdAsync(userId, cancellationToken);
        if (user is null)
            return IdentityResult.Failed(new IdentityError { Description = "User not found." });

        return await _userStore.DeleteAsync(user, cancellationToken);
    }

    private static IdentityError[]? Validate(string username, string password, Role role)
    {
        if (string.IsNullOrEmpty(username))
            return new[] { new IdentityError { Code = "InvalidUserName", Description = "Username is required." } };

        if (username.Length < MinUsernameLength || username.Length > MaxUsernameLength)
            return new[]
            {
                new IdentityError
                {
                    Code = "InvalidUserName",
                    Description = $"Username must be between {MinUsernameLength} and {MaxUsernameLength} characters."
                }
            };

        if (!UsernamePattern.IsMatch(username))
            return new[]
            {
                new IdentityError
                {
                    Code = "InvalidUserName",
                    Description = "Username may only contain letters, digits, underscores and hyphens."
                }
            };

        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            return new[]
            {
                new IdentityError
                {
                    Code = "InvalidPassword",
                    Description = $"Password must be at least {MinPasswordLength} characters."
                }
            };

        if (!Enum.IsDefined(role))
            return new[]
            {
                new IdentityError
                {
                    Code = "InvalidRole",
                    Description = "Invalid role."
                }
            };

        return null;
    }
}

/// <summary>
/// Result of a user creation attempt.
/// </summary>
public sealed record CreateUserResult(IdentityResult Result, User? User);

/// <summary>
/// Result of a user update attempt.
/// </summary>
public sealed record UpdateUserResult(IdentityResult Result, User? User);