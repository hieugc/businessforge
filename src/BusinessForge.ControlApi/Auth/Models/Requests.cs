namespace BusinessForge.ControlApi.Auth.Models;

/// <summary>
/// Request body for POST /api/users (create a new user in the current workspace).
/// </summary>
public sealed record CreateUserRequest(string Username, string Password, string Role);

/// <summary>
/// Request body for PUT /api/users/{userId}/role (change a user's role).
/// </summary>
public sealed record RoleRequest(string Role);

/// <summary>
/// Fields that can be updated on a user.
/// </summary>
public sealed record UpdateUserFields(Role? Role = null, bool? IsActive = null);
