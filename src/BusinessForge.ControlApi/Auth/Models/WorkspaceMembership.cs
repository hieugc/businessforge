namespace BusinessForge.ControlApi.Auth.Models;

/// <summary>
/// Association between a User and a Workspace. Each user belongs to exactly one workspace.
/// Revoking membership sets User.IsActive = false.
/// </summary>
public class WorkspaceMembership
{
    public Guid UserId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Role Role { get; set; } = Role.Viewer;
    public DateTimeOffset JoinedAt { get; set; }
    public bool IsActive { get; set; } = true;
}
