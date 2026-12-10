using System.Text.Json;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.AspNetCore.Mvc;

namespace BusinessForge.ControlApi.Endpoints;

internal static class OperationsEcosystemEndpoints
{
    internal sealed record SaveCheckpointRequest(string TaskId, string AgentKey, string WorkflowStage, string RevisionSha, IReadOnlyList<string>? Decisions, IReadOnlyList<string>? Artifacts, int TtlHours);
    internal sealed record UpsertToolPolicyRequest(string ToolName, IReadOnlyList<string> AllowedRoles, bool RequiresWorktreeIsolation, int RateLimitPerMinute, bool Enabled);

    internal static void MapOperationsEcosystemEndpoints(this WebApplication app)
    {
        app.MapGet("/api/operations/checkpoints", async (
            [FromServices] OperationsEcosystemStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.ListCheckpointsAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/operations/checkpoints", async (
            SaveCheckpointRequest req,
            [FromServices] OperationsEcosystemStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.TaskId) || string.IsNullOrWhiteSpace(req.AgentKey))
                return Results.BadRequest(new { error = "TaskId and AgentKey are required." });
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var cp = await store.SaveCheckpointAsync(new WorkflowCheckpoint
            {
                WorkspaceId = ws,
                TaskId = req.TaskId.Trim(),
                AgentKey = req.AgentKey.Trim(),
                WorkflowStage = req.WorkflowStage?.Trim() ?? "Unknown",
                RevisionSha = req.RevisionSha?.Trim() ?? "",
                DecisionsJson = JsonSerializer.Serialize(req.Decisions ?? []),
                ArtifactsJson = JsonSerializer.Serialize(req.Artifacts ?? []),
                ExpiresAt = DateTimeOffset.UtcNow.AddHours(req.TtlHours > 0 ? req.TtlHours : 168),
            }, ct);
            return Results.Created($"/api/operations/checkpoints/{cp.Id:D}", cp);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapPost("/api/operations/checkpoints/{id:guid}/resume", async (
            Guid id,
            [FromServices] OperationsEcosystemStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var cp = await store.GetCheckpointTrackedAsync(ws, id, ct);
            if (cp is null) return Results.NotFound();
            if (cp.ExpiresAt <= DateTimeOffset.UtcNow)
                return Results.UnprocessableEntity(new { code = "CheckpointExpired", error = "Checkpoint has expired and cannot be resumed." });

            await store.MarkCheckpointResumedAsync(cp, ct);
            return Results.Ok(cp);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/operations/observability", async (
            [FromServices] OperationsEcosystemStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var events = await store.ListEventsAsync(ws, ct);
            var errorCount = events.Count(e => e.EventType.Contains("Failed", StringComparison.OrdinalIgnoreCase)
                || e.EventType.Contains("Denied", StringComparison.OrdinalIgnoreCase));
            return Results.Ok(new
            {
                totalEvents = events.Count,
                errorCount,
                toolCalls = events.Count(e => !string.IsNullOrWhiteSpace(e.ToolName)),
                events,
            });
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapGet("/api/operations/policies", async (
            [FromServices] OperationsEcosystemStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.ListPoliciesAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPut("/api/operations/policies", async (
            UpsertToolPolicyRequest req,
            [FromServices] OperationsEcosystemStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.ToolName)) return Results.BadRequest(new { error = "ToolName is required." });
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var policy = await store.UpsertPolicyAsync(
                ws, req.ToolName.Trim(), req.AllowedRoles, req.RequiresWorktreeIsolation, req.RateLimitPerMinute, req.Enabled, ct);
            return Results.Ok(policy);
        }).RequireAuthorization(PolicyClaims.RequireAdmin);

        app.MapGet("/api/operations/health", async (
            [FromServices] OperationsEcosystemStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.GetHealthAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);
    }
}
