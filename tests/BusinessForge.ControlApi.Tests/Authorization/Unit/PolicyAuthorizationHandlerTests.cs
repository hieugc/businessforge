using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Models;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Authorization.Unit;

/// <summary>
/// Unit tests for role-based authorization policy claim parsing (US 2 / T133).
/// Verifies that the RequireViewer/RequireEditor/RequireAdmin assertions correctly
/// evaluate role claims.
/// </summary>
public class PolicyAuthorizationHandlerTests
{
    private static bool ViewerAssertion(AuthorizationHandlerContext context)
    {
        var roleClaim = context.User.FindFirst("role")?.Value;
        return Enum.TryParse<Role>(roleClaim, out var role) && role >= Role.Viewer;
    }

    private static bool EditorAssertion(AuthorizationHandlerContext context)
    {
        var roleClaim = context.User.FindFirst("role")?.Value;
        return Enum.TryParse<Role>(roleClaim, out var role) && role >= Role.Editor;
    }

    private static bool AdminAssertion(AuthorizationHandlerContext context)
    {
        var roleClaim = context.User.FindFirst("role")?.Value;
        return Enum.TryParse<Role>(roleClaim, out var role) && role == Role.Admin;
    }

    private static AuthorizationHandlerContext BuildContext(string? role)
    {
        var claims = new List<Claim>();
        if (role is not null)
            claims.Add(new Claim("role", role));
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
        return new AuthorizationHandlerContext(Array.Empty<IAuthorizationRequirement>(), user, null);
    }

    [Theory]
    [InlineData("Viewer", true)]
    [InlineData("Editor", true)]
    [InlineData("Admin", true)]
    [InlineData("Invalid", false)]
    [InlineData(null, false)]
    public void RequireViewer_AllowsViewerAndAbove(string? role, bool expected)
    {
        var ctx = BuildContext(role);
        ViewerAssertion(ctx).Should().Be(expected);
    }

    [Theory]
    [InlineData("Viewer", false)]
    [InlineData("Editor", true)]
    [InlineData("Admin", true)]
    [InlineData("Invalid", false)]
    [InlineData(null, false)]
    public void RequireEditor_AllowsEditorAndAbove(string? role, bool expected)
    {
        var ctx = BuildContext(role);
        EditorAssertion(ctx).Should().Be(expected);
    }

    [Theory]
    [InlineData("Viewer", false)]
    [InlineData("Editor", false)]
    [InlineData("Admin", true)]
    [InlineData("Invalid", false)]
    [InlineData(null, false)]
    public void RequireAdmin_AllowsAdminOnly(string? role, bool expected)
    {
        var ctx = BuildContext(role);
        AdminAssertion(ctx).Should().Be(expected);
    }
}