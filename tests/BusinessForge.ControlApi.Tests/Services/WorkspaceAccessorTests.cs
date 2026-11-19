using BusinessForge.ControlApi.Auth.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Services;

public class WorkspaceAccessorTests
{
    private static readonly Guid ValidWorkspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static WorkspaceAccessor CreateAccessor(ClaimsPrincipal? user)
    {
        var context = new DefaultHttpContext();
        if (user is not null)
            context.User = user;

        var httpContextAccessor = new HttpContextAccessor();
        httpContextAccessor.HttpContext = context;
        return new WorkspaceAccessor(httpContextAccessor);
    }

    private static ClaimsPrincipal PrincipalWithWorkspace(string workspaceId)
    {
        var identity = new ClaimsIdentity(
            new[] { new Claim("sub", "user-1"), new Claim("workspace_id", workspaceId) },
            "TestAuth");
        return new ClaimsPrincipal(identity);
    }

    [Fact]
    public void GetWorkspaceId_ShouldReturnWorkspaceId_WhenClaimIsPresentAndValid()
    {
        var accessor = CreateAccessor(PrincipalWithWorkspace(ValidWorkspaceId.ToString()));

        var result = accessor.GetWorkspaceId();

        result.Should().Be(ValidWorkspaceId);
    }

    [Fact]
    public void GetWorkspaceId_ShouldReturnNull_WhenWorkspaceIdClaimIsMissing()
    {
        var identity = new ClaimsIdentity(new[] { new Claim("sub", "user-1") }, "TestAuth");
        var accessor = CreateAccessor(new ClaimsPrincipal(identity));

        var result = accessor.GetWorkspaceId();

        result.Should().BeNull();
    }

    [Fact]
    public void GetWorkspaceId_ShouldReturnNull_WhenWorkspaceIdClaimIsNotAGuid()
    {
        var accessor = CreateAccessor(PrincipalWithWorkspace("not-a-guid"));

        var result = accessor.GetWorkspaceId();

        result.Should().BeNull();
    }

    [Fact]
    public void GetWorkspaceId_ShouldReturnNull_WhenUserIsNotAuthenticated()
    {
        var accessor = CreateAccessor(null);

        var result = accessor.GetWorkspaceId();

        result.Should().BeNull();
    }

    [Fact]
    public void GetRequiredWorkspaceId_ShouldThrow_WhenWorkspaceIdIsMissing()
    {
        var identity = new ClaimsIdentity(new[] { new Claim("sub", "user-1") }, "TestAuth");
        var accessor = CreateAccessor(new ClaimsPrincipal(identity));

        var act = () => accessor.GetRequiredWorkspaceId();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void GetRequiredWorkspaceId_ShouldThrow_WhenUserIsNotAuthenticated()
    {
        var accessor = CreateAccessor(null);

        var act = () => accessor.GetRequiredWorkspaceId();

        act.Should().Throw<InvalidOperationException>();
    }
}