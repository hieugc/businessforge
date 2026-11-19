using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Models;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;
using System.Security.Claims;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Authorization;

internal class TestRoutingFeature : IRoutingFeature
{
    public RouteData RouteData { get; set; } = new();
}

public class WorkspaceAuthorizationHandlerTests
{
    private static readonly Guid WorkspaceA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid WorkspaceB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static WorkspaceAuthorizationHandler CreateHandler() => new();

    private static ClaimsPrincipal CreatePrincipalForWorkspace(Guid workspaceId, string role = "Admin")
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim("sub", "user-1"),
            new Claim("workspace_id", workspaceId.ToString()),
            new Claim("role", role)
        }, "TestAuth");
        return new ClaimsPrincipal(identity);
    }

    private static HttpContext CreateHttpContext(string method, string? workspaceIdRouteValue = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;

        if (workspaceIdRouteValue != null)
        {
            var routeData = new RouteData(new RouteValueDictionary
            {
                ["workspaceId"] = workspaceIdRouteValue
            });
            context.Features.Set<IRoutingFeature>(new TestRoutingFeature { RouteData = routeData });
        }

        return context;
    }

    private async Task<AuthorizationHandlerContext> AuthorizeAsync(
        HttpContext httpContext,
        ClaimsPrincipal user,
        WorkspaceAccessRequirement requirement)
    {
        var context = new AuthorizationHandlerContext(new[] { requirement }, user, httpContext);
        var handler = CreateHandler();
        await handler.HandleAsync(context);
        return context;
    }

    [Fact]
    public async Task SameWorkspace_Get_ShouldSucceed()
    {
        var httpContext = CreateHttpContext(HttpMethods.Get, WorkspaceA.ToString());
        var user = CreatePrincipalForWorkspace(WorkspaceA);

        var result = await AuthorizeAsync(httpContext, user, new WorkspaceAccessRequirement());

        result.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task DifferentWorkspace_Get_ShouldFail()
    {
        var httpContext = CreateHttpContext(HttpMethods.Get, WorkspaceB.ToString());
        var user = CreatePrincipalForWorkspace(WorkspaceA);

        var result = await AuthorizeAsync(httpContext, user, new WorkspaceAccessRequirement());

        result.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task DifferentWorkspace_Post_ShouldFail()
    {
        var httpContext = CreateHttpContext(HttpMethods.Post, WorkspaceB.ToString());
        var user = CreatePrincipalForWorkspace(WorkspaceA);

        var result = await AuthorizeAsync(httpContext, user, new WorkspaceAccessRequirement());

        result.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task NoWorkspaceInRoute_ShouldSucceed()
    {
        // No workspaceId in route values → treat as same workspace
        var httpContext = CreateHttpContext(HttpMethods.Get);
        var user = CreatePrincipalForWorkspace(WorkspaceA);

        var result = await AuthorizeAsync(httpContext, user, new WorkspaceAccessRequirement());

        result.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task NoWorkspaceClaim_ShouldFail()
    {
        // User has no workspace_id claim
        var identity = new ClaimsIdentity(new[] { new Claim("sub", "user-1") }, "TestAuth");
        var user = new ClaimsPrincipal(identity);
        var httpContext = CreateHttpContext(HttpMethods.Get, WorkspaceA.ToString());

        var result = await AuthorizeAsync(httpContext, user, new WorkspaceAccessRequirement());

        result.HasSucceeded.Should().BeFalse();
    }
}
