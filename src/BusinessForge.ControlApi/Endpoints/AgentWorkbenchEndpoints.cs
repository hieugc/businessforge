using System.Text.Json;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.AspNetCore.Mvc;

namespace BusinessForge.ControlApi.Endpoints;

internal static class AgentWorkbenchEndpoints
{
    internal sealed record CreateSpecTaskRequest(string ProjectId, string Title, string RequirementSummary, string? ModelId, IReadOnlyList<string>? Skills);
    internal sealed record TransitionSpecRequest(string Action, string? AgentId, string? ModelId, IReadOnlyList<string>? Skills, string? ResearchNotes, string? ArchitectureCandidatesJson, string? PrototypeSummaryJson, string? SpecContent, string? ReviewNotes, string? ExecutionPlanJson);
    internal sealed record CreateImplTaskRequest(Guid SpecTaskId, string Title, IReadOnlyList<Guid>? DependsOn, string? AssignedAgentId, string? WorktreePath);
    internal sealed record TransitionImplRequest(string Action, string? AssignedAgentId, string? WorktreePath, string? ChangedFilesJson, string? TestSummaryJson, string? CodeReviewNotes, string? AcceptanceEvidenceJson, string? CheckpointJson);
    internal sealed record UpsertAgentRequest(string AgentKey, string Role, string ModelId, string? CurrentWorkflow, string? CurrentTaskId, string? Status, IReadOnlyList<string>? LoadedSkills, IReadOnlyList<string>? AvailableTools, int ContextTokensUsed, int ContextTokenBudget, string? CurrentCheckpoint, string? LastCompletedAction, string? CurrentBlocker, string? NextAction);

    internal static void MapAgentWorkbenchEndpoints(this WebApplication app)
    {
        app.MapGet("/api/agent/specifications", async (
            [FromServices] AgentWorkbenchStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.ListSpecificationsAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/agent/specifications", async (
            CreateSpecTaskRequest req,
            [FromServices] AgentWorkbenchStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.ProjectId) || string.IsNullOrWhiteSpace(req.Title))
                return Results.BadRequest(new { error = "ProjectId and Title are required." });
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var item = await store.CreateSpecificationAsync(
                ws, req.ProjectId, req.Title, req.RequirementSummary ?? "", req.ModelId, req.Skills, ct);
            return Results.Created($"/api/agent/specifications/{item.Id:D}", item);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapPost("/api/agent/specifications/{id:guid}/transition", async (
            Guid id,
            TransitionSpecRequest req,
            HttpContext http,
            [FromServices] AgentWorkbenchStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var item = await store.GetSpecificationTrackedAsync(ws, id, ct);
            if (item is null) return Results.NotFound();

            var actorId = http.User.FindFirst("sub")?.Value ?? "unknown";
            var isAdmin = http.User.IsInRole("Admin") || http.User.HasClaim("role", "Admin");

            if (req.Action is "approve" or "reject")
            {
                if (!isAdmin) return Results.Forbid();
                if (!string.IsNullOrWhiteSpace(item.AssignedAgentId) && string.Equals(item.AssignedAgentId, actorId, StringComparison.OrdinalIgnoreCase))
                    return Results.Conflict(new { error = "Self-approval is not permitted." });
            }

            if (req.AgentId is not null) item.AssignedAgentId = req.AgentId;
            if (req.ModelId is not null) item.ModelId = req.ModelId;
            if (req.Skills is not null) item.LoadedSkillsJson = JsonSerializer.Serialize(req.Skills);
            if (req.ResearchNotes is not null) item.ResearchNotes = req.ResearchNotes;
            if (req.ArchitectureCandidatesJson is not null) item.ArchitectureCandidatesJson = req.ArchitectureCandidatesJson;
            if (req.PrototypeSummaryJson is not null) item.PrototypeSummaryJson = req.PrototypeSummaryJson;
            if (req.SpecContent is not null) item.SpecContent = req.SpecContent;
            if (req.ExecutionPlanJson is not null) item.ExecutionPlanJson = req.ExecutionPlanJson;

            item.Status = req.Action switch
            {
                "analyze" => "Analyzing",
                "research" => "Researching",
                "arena" => "ArchitectureArena",
                "prototype" => "Prototype",
                "review" => "CrossModelReview",
                "validate" => "Validated",
                "approve" => "Approved",
                "reject" => "Rejected",
                "handoff" => item.Status == "Approved" ? "HandedOff" : throw new InvalidOperationException("Only approved specs can hand off."),
                "version" => item.Status,
                _ => throw new ArgumentException($"Unknown specification action '{req.Action}'.")
            };

            if (req.Action == "validate")
                item.ValidationStatus = string.IsNullOrWhiteSpace(item.SpecContent) ? "Failed" : "Passed";
            if (req.Action == "version")
                item.Version++;
            if (req.Action is "approve" or "reject")
            {
                item.ReviewerId = actorId;
                item.ReviewDecision = req.Action == "approve" ? "Approved" : "Rejected";
                item.ReviewNotes = req.ReviewNotes ?? "";
                if (req.Action == "approve") item.ApprovedAt = DateTimeOffset.UtcNow;
            }
            item.UpdatedAt = DateTimeOffset.UtcNow;

            await store.SaveSpecificationTransitionAsync(item, actorId, req.Action, ct);
            return Results.Ok(item);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/agent/implementations", async (
            [FromServices] AgentWorkbenchStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.ListImplementationsAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/agent/implementations", async (
            CreateImplTaskRequest req,
            [FromServices] AgentWorkbenchStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var spec = await store.GetSpecificationAsync(ws, req.SpecTaskId, ct);
            if (spec is null) return Results.NotFound(new { error = "Specification task not found." });
            if (spec.Status is not ("Approved" or "HandedOff"))
                return Results.UnprocessableEntity(new { error = "Implementation tasks require an Approved or HandedOff specification." });

            var task = await store.CreateImplementationAsync(
                ws, spec, req.Title, req.DependsOn, req.AssignedAgentId, req.WorktreePath, ct);
            return Results.Created($"/api/agent/implementations/{task.Id:D}", task);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapPost("/api/agent/implementations/{id:guid}/transition", async (
            Guid id,
            TransitionImplRequest req,
            HttpContext http,
            [FromServices] AgentWorkbenchStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var task = await store.GetImplementationTrackedAsync(ws, id, ct);
            if (task is null) return Results.NotFound();
            var actorId = http.User.FindFirst("sub")?.Value ?? "unknown";

            var isAdmin = http.User.IsInRole("Admin") || http.User.HasClaim("role", "Admin");
            if (req.Action is "accept" or "reject" or "release" && !isAdmin)
                return Results.Forbid();

            if (req.AssignedAgentId is not null) task.AssignedAgentId = req.AssignedAgentId;
            if (req.WorktreePath is not null) task.WorktreePath = req.WorktreePath;
            if (req.ChangedFilesJson is not null) task.ChangedFilesJson = req.ChangedFilesJson;
            if (req.TestSummaryJson is not null) task.TestSummaryJson = req.TestSummaryJson;
            if (req.CodeReviewNotes is not null) task.CodeReviewNotes = req.CodeReviewNotes;
            if (req.AcceptanceEvidenceJson is not null) task.AcceptanceEvidenceJson = req.AcceptanceEvidenceJson;
            if (req.CheckpointJson is not null) task.CheckpointJson = req.CheckpointJson;

            task.Status = req.Action switch
            {
                "assign" => "Queued",
                "start" or "resume" => "Running",
                "pause" => "Paused",
                "fail" => "Failed",
                "retry" => "Running",
                "submit-review" => "ReviewPending",
                "accept" => "Accepted",
                "reject" => "Rejected",
                "release" => task.Status == "Accepted" ? "Released" : throw new InvalidOperationException("Only accepted tasks can release."),
                _ => throw new ArgumentException($"Unknown implementation action '{req.Action}'.")
            };
            if (req.Action == "retry") task.RetryCount++;
            task.UpdatedAt = DateTimeOffset.UtcNow;

            await store.SaveImplementationTransitionAsync(task, actorId, req.Action, ct);
            return Results.Ok(task);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/agent/agents", async (
            [FromServices] AgentWorkbenchStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.ListAgentsAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/agent/agents", async (
            UpsertAgentRequest req,
            [FromServices] AgentWorkbenchStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.AgentKey)) return Results.BadRequest(new { error = "AgentKey is required." });
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var agent = await store.UpsertAgentAsync(new AgentRecord
            {
                WorkspaceId = ws,
                AgentKey = req.AgentKey.Trim(),
                Role = req.Role,
                ModelId = req.ModelId,
                CurrentWorkflow = req.CurrentWorkflow ?? "SpecificationFactory",
                CurrentTaskId = req.CurrentTaskId,
                Status = req.Status ?? "Idle",
                LoadedSkillsJson = JsonSerializer.Serialize(req.LoadedSkills ?? []),
                AvailableToolsJson = JsonSerializer.Serialize(req.AvailableTools ?? []),
                ContextTokensUsed = req.ContextTokensUsed,
                ContextTokenBudget = req.ContextTokenBudget > 0 ? req.ContextTokenBudget : 128000,
                CurrentCheckpoint = req.CurrentCheckpoint ?? "",
                LastCompletedAction = req.LastCompletedAction ?? "",
                CurrentBlocker = req.CurrentBlocker,
                NextAction = req.NextAction ?? "",
            }, ct);
            return Results.Ok(agent);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/agent/agents/{agentKey}/history", async (
            string agentKey,
            [FromServices] AgentWorkbenchStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.GetAgentHistoryAsync(ws, agentKey, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);
    }
}
