using Microsoft.AspNetCore.Authorization;

namespace BusinessForge.ControlApi.Auth.Authorization;

/// <summary>
/// Centralized definition of authorization policies.
/// </summary>
public static class PolicyClaims
{
    public const string RequireAuthentication = "RequireAuthentication"; // authentication required (default)
    public const string RequireViewer = "RequireViewer";   // role >= Viewer (0)
    public const string RequireEditor = "RequireEditor";   // role >= Editor (1)
    public const string RequireAdmin = "RequireAdmin";       // role == Admin (2)
}
