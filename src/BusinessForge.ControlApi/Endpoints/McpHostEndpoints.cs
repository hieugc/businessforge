using System.Security.Claims;
using System.Text.Json.Nodes;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.Engine.Mcp;

namespace BusinessForge.ControlApi.Endpoints;

internal static class McpHostEndpoints
{
    internal sealed record McpToolDescriptor(string Name, string Phase, string Mode, string RequiredRole);
    internal sealed record McpInvokeRequest(string ToolName, string? ProjectId, string? TaskId, string? SpecId);

    private static readonly McpToolDescriptor[] Catalog =
    [
        new("describe_project", "Phase2", "read", "Viewer"),
        new("list_project_tasks", "Phase2", "read", "Viewer"),
        new("get_task", "Phase2", "read", "Viewer"),
        new("get_spec", "Phase2", "read", "Viewer"),
        new("get_dependencies", "Phase2", "read", "Viewer"),
        new("get_contract", "Phase2", "read", "Viewer"),
        new("get_artifact", "Phase2", "read", "Viewer"),
        new("get_project_status", "Phase2", "read", "Viewer"),
        new("run_generation", "Phase3", "write", "Editor"),
        new("approve_task", "Phase3", "write", "Admin"),
    ];

    internal static void MapMcpHostEndpoints(this WebApplication app)
    {
        app.MapGet("/api/mcp/tools", () => Results.Ok(Catalog))
            .RequireAuthorization();

        app.MapPost("/api/mcp/invoke", (
            McpInvokeRequest request,
            ClaimsPrincipal user,
            WorkspaceAccessor workspaceAccessor,
            IConfiguration configuration) =>
        {
            var descriptor = Catalog.FirstOrDefault(t => string.Equals(t.Name, request.ToolName, StringComparison.Ordinal));
            if (descriptor is null)
            {
                return Results.Problem(
                    title: "Unknown MCP tool",
                    detail: $"MCP tool '{request.ToolName}' is not registered.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var role = user.FindFirst(ClaimTypes.Role)?.Value ?? user.FindFirst("role")?.Value ?? "Viewer";
            if (!IsRoleAuthorized(role, descriptor.RequiredRole))
            {
                return Results.Problem(
                    title: "Insufficient role for MCP tool",
                    detail: $"MCP tool '{descriptor.Name}' requires role '{descriptor.RequiredRole}'.",
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var workspaceId = workspaceAccessor.GetRequiredWorkspaceId().ToString();
            var repoRoot = configuration["Generation:TrustedRepositoryRoot"] ?? Directory.GetCurrentDirectory();
            var intelligence = new ProjectIntelligenceService(repoRoot, null);
            var projectId = string.IsNullOrWhiteSpace(request.ProjectId) ? "crm" : request.ProjectId.Trim();

            JsonObject payload = descriptor.Name switch
            {
                "list_project_tasks" => intelligence.ListProjectTasks(projectId, null, null, null, null),
                "get_project_status" => intelligence.GetProjectStatus(projectId),
                "approve_task" => new JsonObject
                {
                    ["tool"] = "approve_task",
                    ["workspaceId"] = workspaceId,
                    ["taskId"] = request.TaskId ?? string.Empty,
                    ["approvedBy"] = user.Identity?.Name ?? "admin",
                    ["status"] = "Approved",
                },
                _ => new JsonObject
                {
                    ["tool"] = descriptor.Name,
                    ["workspaceId"] = workspaceId,
                    ["projectId"] = projectId,
                    ["status"] = "Executed",
                },
            };

            return Results.Ok(payload);
        })
        .RequireAuthorization();
    }

    private static bool IsRoleAuthorized(string actualRole, string requiredRole)
    {
        var rank = actualRole.ToLowerInvariant() switch
        {
            "admin" => 3,
            "editor" => 2,
            _ => 1,
        };
        var requiredRank = requiredRole.ToLowerInvariant() switch
        {
            "admin" => 3,
            "editor" => 2,
            _ => 1,
        };
        return rank >= requiredRank;
    }
}
