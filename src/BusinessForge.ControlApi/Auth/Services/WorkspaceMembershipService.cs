using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using Microsoft.AspNetCore.Identity;

namespace BusinessForge.ControlApi.Auth.Services;

/// <summary>
/// Service for managing workspace memberships and validating user access to workspaces.
/// Coordinates with the file-based membership store to persist and retrieve membership data.
/// </summary>
public sealed class WorkspaceMembershipService
{
    private readonly FileWorkspaceMembershipStore _membershipStore;

    public WorkspaceMembershipService(FileWorkspaceMembershipStore membershipStore)
    {
        _membershipStore = membershipStore ?? throw new ArgumentNullException(nameof(membershipStore));
    }

    /// <summary>
    /// Retrieves the workspace membership for the specified user ID.
    /// Validates that the membership exists according to the WorkspaceMembership entity definition.
    /// </summary>
    /// <param name="userId">The user ID to look up (must be a valid GUID per User.Id type).</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>
    /// The WorkspaceMembership if found and active, null if not found or membership has been revoked.
    /// Returns null when the user has no workspace membership or when User.IsActive = false.
    /// </returns>
    public async Task<WorkspaceMembership?> GetUserMembershipAsync(Guid userId, CancellationToken ct)
    {
        var membership = await _membershipStore.GetByUserIdAsync(userId, ct);

        // According to data-model.md: Revoking membership sets User.IsActive = false
        // The membership record exists but user should be considered inactive
        if (membership is not null && !membership.IsActive)
        {
            return null; // Membership has been revoked
        }

        return membership;
    }

    /// <summary>
    /// Removes a user's workspace membership by setting IsActive = false.
    /// According to data-model.md, revoking membership sets User.IsActive = false.
    /// </summary>
    /// <param name="userId">The user ID to revoke membership for.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>
    /// Success if membership was found and updated, failure if membership not found.
    /// </returns>
    public Task<IdentityResult> UpdateRoleAsync(Guid userId, Role role, CancellationToken ct)
    {
        return _membershipStore.SetRoleAsync(userId, role, ct);
    }

    public async Task<IdentityResult> RemoveUserMembershipAsync(Guid userId, CancellationToken ct)
    {
        // According to data-model.md: Revoking membership sets User.IsActive = false
        var result = await _membershipStore.SetActiveAsync(userId, false, ct);
        return result;
    }
}