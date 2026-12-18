using System.Security.Claims;
using System.Text.Json.Nodes;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Engine.Mcp;

namespace BusinessForge.ControlApi.Endpoints;

internal static class McpHostEndpoints
{
    internal sealed record McpToolDescriptor(string Name, string Phase, string Mode, string RequiredRole);
    internal sealed record McpInvokeRequest(string ToolName, string? ProjectId, string? TaskId, string? SpecId, string? IdempotencyKey);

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

        app.MapPost("/api/mcp/invoke", async (
            McpInvokeRequest request,
            ClaimsPrincipal user,
            WorkspaceAccessor workspaceAccessor,
            IConfiguration configuration,
            IServiceProvider services,
            CancellationToken ct) =>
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

            var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
            var actorId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.Identity?.Name ?? "unknown";
            var repoRoot = configuration["Generation:TrustedRepositoryRoot"] ?? Directory.GetCurrentDirectory();
            var intelligence = new ProjectIntelligenceService(repoRoot, null);
            var projectId = string.IsNullOrWhiteSpace(request.ProjectId) ? "crm" : request.ProjectId.Trim();

            if (descriptor.Mode == "read")
            {
                JsonObject readPayload = descriptor.Name switch
                {
                    "list_project_tasks" => intelligence.ListProjectTasks(projectId, null, null, null, null),
                    "get_project_status" => intelligence.GetProjectStatus(projectId),
                    _ => new JsonObject
                    {
                        ["tool"] = descriptor.Name,
                        ["workspaceId"] = workspaceId.ToString(),
                        ["projectId"] = projectId,
                        ["status"] = "Executed",
                    },
                };
                return Results.Ok(readPayload);
            }

            var adminStore = services.GetService<ControlApiAdminPostgresStore>();
            if (adminStore is null)
            {
                return Results.Problem(
                    title: "Metadata database required",
                    detail: $"MCP write tool '{descriptor.Name}' requires PostgreSQL Metadata persistence.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            if (descriptor.Name == "approve_task")
            {
                if (!Guid.TryParse(request.TaskId, out var taskGuid))
                {
                    return Results.Problem(
                        title: "Invalid taskId",
                        detail: "approve_task requires a valid specification task UUID.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                var (statusCode, error, specTask) = await adminStore.ApproveSpecificationViaMcpAsync(workspaceId, taskGuid, actorId, ct);
                if (specTask is null)
                {
                    return Results.Problem(
                        title: statusCode == StatusCodes.Status409Conflict ? "Self-approval forbidden" : "Specification task not found",
                        detail: error,
                        statusCode: statusCode);
                }

                return Results.Ok(new JsonObject
                {
                    ["tool"] = "approve_task",
                    ["workspaceId"] = workspaceId.ToString(),
                    ["taskId"] = specTask.Id.ToString("D"),
                    ["approvedBy"] = actorId,
                    ["approvedSpecSha256"] = specTask.ApprovedSpecSha256 ?? string.Empty,
                    ["status"] = specTask.Status,
                });
            }

            var head = await adminStore.VerifyRevisionForMcpGenerationAsync(workspaceId, projectId, actorId, ct);
            if (head is null)
            {
                return Results.Problem(
                    title: "Revision required",
                    detail: $"No persisted Business IR revision exists for '{projectId}' in this workspace.",
                    statusCode: StatusCodes.Status422UnprocessableEntity);
            }

            var jobRegistry = services.GetService<GenerationJobRegistry>();
            if (jobRegistry is null)
            {
                return Results.Problem(
                    title: "Generation registry unavailable",
                    detail: "GenerationJobRegistry is required to enqueue MCP generation jobs.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
                ? $"mcp-{projectId}-{head.Digest[..12]}"
                : request.IdempotencyKey.Trim();
            var (job, created) = await jobRegistry.CreateAsync(
                workspaceId,
                idempotencyKey,
                projectId,
                "1.0",
                head.Digest,
                head.CanonicalSnapshot,
                head.Id,
                ct);

            await adminStore.RecordAuditAsync(
                workspaceId,
                actorId,
                "mcp.run_generation.enqueued",
                $"{projectId}@{job.Id:D}",
                created ? "Enqueued" : "IdempotentReplay",
                ct);

            return Results.Accepted($"/api/generation-jobs/{job.Id:D}", new JsonObject
            {
                ["tool"] = "run_generation",
                ["workspaceId"] = workspaceId.ToString(),
                ["projectId"] = projectId,
                ["jobId"] = job.Id.ToString("D"),
                ["created"] = created,
                ["revisionId"] = head.Id.ToString("D"),
                ["manifestSha256"] = head.Digest,
                ["status"] = job.Status,
            });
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
