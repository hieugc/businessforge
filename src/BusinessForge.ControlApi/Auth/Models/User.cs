using Microsoft.AspNetCore.Identity;

namespace BusinessForge.ControlApi.Auth.Models;

/// <summary>
/// A person who signs in to the BusinessForge Control API. Belongs to exactly one workspace.
/// Uses string Id stored as a Guid.
/// </summary>
public sealed class User : IdentityUser
{
    public Guid WorkspaceId { get; set; }
    public Role Role { get; set; } = Role.Viewer;
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsActive { get; set; } = true;
}
