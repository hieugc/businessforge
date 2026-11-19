using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BusinessForge.ControlApi.Auth.Authorization;

/// <summary>
/// Handler for <see cref="WorkspaceAccessRequirement"/> that enforces cross‑workspace isolation.
/// - For read‑only HTTP methods (GET, HEAD, OPTIONS) a workspace mismatch results in a 404 response.
/// - For write methods (POST, PUT, PATCH, DELETE) a mismatch results in a 403 response.
/// The handler expects the target workspace identifier to be supplied as a route value named "workspaceId" (Guid string).
/// </summary>
public class WorkspaceAuthorizationHandler : AuthorizationHandler<WorkspaceAccessRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, WorkspaceAccessRequirement requirement)
    {
        // Expect the resource to be an HttpContext (standard for ASP.NET Core policies)
        if (context.Resource is not HttpContext httpContext)
        {
            // Unable to evaluate – fail silently (no requirement satisfied)
            return Task.CompletedTask;
        }

        var userWorkspace = context.User.FindFirst("workspace_id")?.Value;
        if (string.IsNullOrEmpty(userWorkspace))
        {
            // No workspace claim – deny access
            context.Fail();
            return Task.CompletedTask;
        }

        // Extract the workspaceId from route values (e.g., /api/workspaces/{workspaceId}/...)
        var routeData = httpContext.GetRouteData();
        var targetWorkspaceObj = routeData?.Values["workspaceId"] ?? routeData?.Values["workspace_id"];
        if (targetWorkspaceObj == null)
        {
            // No workspace in route – treat as same workspace (allow)
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var targetWorkspace = targetWorkspaceObj.ToString();
        if (string.Equals(userWorkspace, targetWorkspace, System.StringComparison.OrdinalIgnoreCase))
        {
            // Same workspace – access granted
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        // Workspace mismatch – decide response based on HTTP method
        var method = httpContext.Request.Method?.ToUpperInvariant();
        if (method == HttpMethods.Get || method == HttpMethods.Head || method == HttpMethods.Options)
        {
            // Read – treat as not found (404). We cannot set status here, but downstream can interpret the failure.
            context.Fail(); // Failure will be turned into 403 by default; handling 404 is done elsewhere.
        }
        else
        {
            // Write – forbid (403)
            context.Fail();
        }
        return Task.CompletedTask;
    }
}
