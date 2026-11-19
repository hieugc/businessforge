using Microsoft.AspNetCore.Authorization;

namespace BusinessForge.ControlApi.Auth.Authorization;

/// <summary>
/// Authorization requirement for workspace-scoped access.
/// Used by WorkspaceAuthorizationHandler to enforce cross-workspace isolation:
/// - Reads from other workspaces → 404
/// - Writes to other workspaces → 403
/// </summary>
public class WorkspaceAccessRequirement : IAuthorizationRequirement
{
}
