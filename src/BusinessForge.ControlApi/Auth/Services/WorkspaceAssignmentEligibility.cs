using BusinessForge.ControlApi.Auth.Models;

namespace BusinessForge.ControlApi.Auth.Services;

public enum WorkspaceAssignmentDecision { Forbidden, Ineligible, Eligible }

public interface IWorkspaceAssignmentEligibility
{
    Task<WorkspaceAssignmentDecision> CheckAsync(Guid workspaceId, Guid actorId, Guid recipientId, CancellationToken ct);
}

public sealed class WorkspaceAssignmentEligibility(
    WorkspaceMembershipService memberships, FileUserStore users) : IWorkspaceAssignmentEligibility
{
    public async Task<WorkspaceAssignmentDecision> CheckAsync(
        Guid workspaceId, Guid actorId, Guid recipientId, CancellationToken ct)
    {
        if (workspaceId == Guid.Empty || actorId == Guid.Empty ||
            !await IsActiveAsync(workspaceId, actorId, Role.Editor, ct))
            return WorkspaceAssignmentDecision.Forbidden;

        if (recipientId == Guid.Empty || !await IsActiveAsync(workspaceId, recipientId, null, ct))
            return WorkspaceAssignmentDecision.Ineligible;

        return WorkspaceAssignmentDecision.Eligible;
    }

    private async Task<bool> IsActiveAsync(Guid workspaceId, Guid userId, Role? requiredRole, CancellationToken ct)
    {
        // Check both records; deletion, deactivation, and partially applied membership changes fail closed.
        var membership = await memberships.GetUserMembershipAsync(userId, ct);
        if (membership is null || membership.WorkspaceId != workspaceId ||
            requiredRole is { } role && membership.Role != role)
            return false;

        var user = await users.FindByIdAsync(userId.ToString(), ct);
        return user is { IsActive: true } && user.WorkspaceId == workspaceId
            && user.Role == membership.Role && Enum.IsDefined(user.Role);
    }
}
