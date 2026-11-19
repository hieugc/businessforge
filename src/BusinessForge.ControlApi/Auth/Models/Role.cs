namespace BusinessForge.ControlApi.Auth.Models;

/// <summary>
/// Authorization level within a workspace. Hierarchical: Editor inherits Viewer, Admin inherits Editor.
/// </summary>
public enum Role
{
    Viewer = 0,
    Editor = 1,
    Admin = 2
}
