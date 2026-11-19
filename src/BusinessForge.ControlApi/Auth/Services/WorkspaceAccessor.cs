using System.Security.Claims;

namespace BusinessForge.ControlApi.Auth.Services;

/// <summary>
/// Resolves the current user's workspace ID from the JWT claim.
/// Used to scope ProjectRegistry and other workspace-aware services.
/// </summary>
public sealed class WorkspaceAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public WorkspaceAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// Gets the workspace ID from the current user's JWT claims.
    /// Returns null if no user is authenticated or if the workspace_id claim is missing.
    /// </summary>
    public Guid? GetWorkspaceId()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user is null) return null;

        var workspaceIdClaim = user.FindFirst("workspace_id");
        if (workspaceIdClaim is null) return null;

        if (Guid.TryParse(workspaceIdClaim.Value, out var workspaceId))
            return workspaceId;

        return null;
    }

    /// <summary>
    /// Gets the workspace ID or throws if not available.
    /// </summary>
    public Guid GetRequiredWorkspaceId()
    {
        var workspaceId = GetWorkspaceId();
        if (workspaceId is null)
            throw new InvalidOperationException("Workspace ID is not available. Ensure the user is authenticated and has a valid workspace_id claim.");

        return workspaceId.Value;
    }
}
