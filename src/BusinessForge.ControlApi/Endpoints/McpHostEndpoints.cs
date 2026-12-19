using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using BusinessForge.Application.Features.Projects;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Engine.Mcp;
using BusinessForge.Infrastructure.Persistence.Projects;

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
            var tasksPath = Path.Combine(repoRoot, "tasks", "tasks.json");
            var intelligence = new ProjectIntelligenceService(repoRoot, File.Exists(tasksPath) ? tasksPath : null);

            if (descriptor.Mode == "read")
            {
                if (string.IsNullOrWhiteSpace(request.ProjectId))
                    return Results.Problem(title: "Missing projectId", detail: "MCP read tool requires an explicit projectId; no implicit default project is assumed.", statusCode: StatusCodes.Status400BadRequest);
                var readProjectId = request.ProjectId.Trim();
                if (services.GetService<BusinessForge.Infrastructure.Persistence.Projects.ProjectRegistry>() is { } mcpProjects
                    && await mcpProjects.GetAsync(workspaceId, readProjectId, ct) is null)
                {
                    return Results.Problem(title: "Project not found", detail: $"Project '{readProjectId}' was not found in the active workspace.", statusCode: StatusCodes.Status404NotFound);
                }
                if (descriptor.Name == "get_task" && string.IsNullOrWhiteSpace(request.TaskId))
                    return Results.Problem(title: "Missing taskId", detail: "get_task requires taskId.", statusCode: StatusCodes.Status400BadRequest);
                if (descriptor.Name == "get_spec" && string.IsNullOrWhiteSpace(request.SpecId))
                    return Results.Problem(title: "Missing specId", detail: "get_spec requires specId.", statusCode: StatusCodes.Status400BadRequest);

                JsonObject readPayload = descriptor.Name switch
                {
                    "describe_project" => intelligence.GetProjectStatus(readProjectId),
                    "list_project_tasks" => intelligence.ListProjectTasks(readProjectId, null, null, null, null),
                    "get_task" => intelligence.GetTask(readProjectId, request.TaskId!.Trim()),
                    "get_spec" => intelligence.GetSpec(readProjectId, request.SpecId!.Trim()),
                    "get_dependencies" => intelligence.GetDependencies(readProjectId, request.TaskId),
                    "get_contract" => intelligence.GetContract(readProjectId, string.IsNullOrWhiteSpace(request.SpecId) ? readProjectId : request.SpecId.Trim()),
                    "get_artifact" => intelligence.GetArtifact(readProjectId, string.IsNullOrWhiteSpace(request.TaskId) ? (request.SpecId ?? readProjectId) : request.TaskId.Trim(), includeContent: false),
                    "get_project_status" => intelligence.GetProjectStatus(readProjectId),
                    _ => new JsonObject { ["tool"] = descriptor.Name, ["workspaceId"] = workspaceId.ToString(), ["projectId"] = readProjectId },
                };
                readPayload["tool"] = descriptor.Name;
                readPayload["workspaceId"] = workspaceId.ToString();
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

            if (string.IsNullOrWhiteSpace(request.ProjectId))
                return Results.Problem(title: "Missing projectId", detail: "run_generation requires an explicit projectId.", statusCode: StatusCodes.Status400BadRequest);
            var projectId = request.ProjectId.Trim();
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
            var projectRegistry = services.GetService<ProjectRegistry>();
            var profileCatalog = services.GetService<ArchitectureProfileCatalog>();
            var schemaVersion = "1.0";
            try
            {
                using var revDoc = JsonDocument.Parse(head.CanonicalSnapshot);
                if (revDoc.RootElement.TryGetProperty("schemaVersion", out var sv) && sv.ValueKind == JsonValueKind.String)
                    schemaVersion = sv.GetString() ?? "1.0";
            }
            catch (JsonException) { /* fallback to 1.0 */ }

            (GenerationJob Job, bool Created) jobResult;
            ProjectSettings? settings = null;
            if (projectRegistry is not null)
            {
                try { settings = await projectRegistry.GetSettingsAsync(workspaceId, projectId, ct); }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or InvalidOperationException or KeyNotFoundException) { }
            }
            if (settings is not null && profileCatalog is not null)
            {
                var profile = profileCatalog.Resolve(settings.ArchitectureProfileId, settings.ArchitectureProfileVersion);
                var options = PinnedGenerationOptions.From(
                    settings,
                    configuration.GetValue<bool>("Generation:EnableStarterExecutor"));
                jobResult = await jobRegistry.CreateAsync(
                    workspaceId, idempotencyKey, projectId, schemaVersion, head.Digest, head.CanonicalSnapshot, profile, options, head.Id, ct);
            }
            else if (profileCatalog is not null)
            {
                var profile = profileCatalog.Resolve(ArchitectureProfileCatalog.SupportedProfileId, ArchitectureProfileCatalog.SupportedProfileVersion);
                var options = PinnedGenerationOptions.From(
                    new ProjectSettings(),
                    configuration.GetValue<bool>("Generation:EnableStarterExecutor"));
                jobResult = await jobRegistry.CreateAsync(
                    workspaceId, idempotencyKey, projectId, schemaVersion, head.Digest, head.CanonicalSnapshot, profile, options, head.Id, ct);
            }
            else
            {
                jobResult = await jobRegistry.CreateAsync(
                    workspaceId, idempotencyKey, projectId, schemaVersion, head.Digest, head.CanonicalSnapshot, head.Id, ct);
            }
            var (job, created) = jobResult;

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
