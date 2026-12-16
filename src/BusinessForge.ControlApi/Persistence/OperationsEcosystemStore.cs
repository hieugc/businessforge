using System.Text.Json;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BusinessForge.ControlApi.Persistence;

public sealed record OperationsHealthReport(
    string Status,
    bool DatabaseReachable,
    int? PendingGenerationJobs,
    int? RunningGenerationJobs,
    int? ActiveAgents,
    int? ResumableCheckpoints,
    DateTimeOffset CheckedAtUtc);

public sealed class OperationsEcosystemStore(MetadataDbContext db)
{
    public Task<List<WorkflowCheckpoint>> ListCheckpointsAsync(Guid workspaceId, CancellationToken ct) =>
        db.WorkflowCheckpoints.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .ToListAsync(ct);

    public async Task<WorkflowCheckpoint> SaveCheckpointAsync(WorkflowCheckpoint cp, CancellationToken ct)
    {
        db.WorkflowCheckpoints.Add(cp);
        db.AgentExecutionEvents.Add(new AgentExecutionEvent
        {
            WorkspaceId = cp.WorkspaceId,
            AgentKey = cp.AgentKey,
            TaskId = cp.TaskId,
            WorkflowKind = cp.WorkflowStage,
            EventType = "Checkpoint.Saved",
            Summary = $"Saved checkpoint for {cp.TaskId} at {cp.WorkflowStage} ({cp.RevisionSha})"
        });
        await db.SaveChangesAsync(ct);
        return cp;
    }

    public Task<WorkflowCheckpoint?> GetCheckpointTrackedAsync(Guid workspaceId, Guid id, CancellationToken ct) =>
        db.WorkflowCheckpoints.SingleOrDefaultAsync(x => x.Id == id && x.WorkspaceId == workspaceId, ct);

    public async Task MarkCheckpointResumedAsync(WorkflowCheckpoint cp, CancellationToken ct)
    {
        cp.Resumed = true;
        db.AgentExecutionEvents.Add(new AgentExecutionEvent
        {
            WorkspaceId = cp.WorkspaceId,
            AgentKey = cp.AgentKey,
            TaskId = cp.TaskId,
            WorkflowKind = cp.WorkflowStage,
            EventType = "Checkpoint.Resumed",
            Summary = $"Resumed workflow from checkpoint {cp.Id:D} at {cp.WorkflowStage}"
        });
        await db.SaveChangesAsync(ct);
    }

    public Task<List<AgentExecutionEvent>> ListEventsAsync(Guid workspaceId, CancellationToken ct) =>
        db.AgentExecutionEvents.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .ToListAsync(ct);

    public Task<List<ToolPermissionPolicy>> ListPoliciesAsync(Guid workspaceId, CancellationToken ct) =>
        db.ToolPermissionPolicies.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId)
            .OrderBy(x => x.ToolName)
            .ToListAsync(ct);

    public async Task<ToolPermissionPolicy> UpsertPolicyAsync(
        Guid workspaceId, string toolName, IReadOnlyList<string> allowedRoles,
        bool requiresWorktreeIsolation, int rateLimitPerMinute, bool enabled, CancellationToken ct)
    {
        var existing = await db.ToolPermissionPolicies.SingleOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.ToolName == toolName, ct);
        var policy = existing ?? new ToolPermissionPolicy { WorkspaceId = workspaceId, ToolName = toolName };
        policy.AllowedRolesJson = JsonSerializer.Serialize(allowedRoles);
        policy.RequiresWorktreeIsolation = requiresWorktreeIsolation;
        policy.RateLimitPerMinute = rateLimitPerMinute > 0 ? rateLimitPerMinute : 60;
        policy.Enabled = enabled;
        policy.UpdatedAt = DateTimeOffset.UtcNow;
        if (existing is null) db.ToolPermissionPolicies.Add(policy);
        db.AgentExecutionEvents.Add(new AgentExecutionEvent
        {
            WorkspaceId = workspaceId,
            AgentKey = "admin",
            TaskId = policy.ToolName,
            WorkflowKind = "SecurityPolicy",
            EventType = "Policy.Updated",
            ToolName = policy.ToolName,
            Summary = $"Updated policy for tool '{policy.ToolName}' (enabled={policy.Enabled}, isolated={policy.RequiresWorktreeIsolation})"
        });
        await db.SaveChangesAsync(ct);
        return policy;
    }

    public async Task<OperationsHealthReport> GetHealthAsync(Guid workspaceId, CancellationToken ct)
    {
        try
        {
            var now = DateTimeOffset.UtcNow;
            var pendingJobs = await db.GenerationJobs.AsNoTracking().CountAsync(x => x.WorkspaceId == workspaceId && x.Status == "Pending", ct);
            var runningJobs = await db.GenerationJobs.AsNoTracking().CountAsync(x => x.WorkspaceId == workspaceId && x.Status == "Running", ct);
            var activeAgents = await db.AgentRecords.AsNoTracking().CountAsync(x => x.WorkspaceId == workspaceId && x.Status == "Working", ct);
            var checkpoints = await db.WorkflowCheckpoints.AsNoTracking()
                .CountAsync(x => x.WorkspaceId == workspaceId && !x.Resumed && x.ExpiresAt > now, ct);
            return new("Healthy", true, pendingJobs, runningJobs, activeAgents, checkpoints, DateTimeOffset.UtcNow);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested && exception is
            NpgsqlException { IsTransient: true } or InvalidOperationException { InnerException: NpgsqlException { IsTransient: true } })
        {
            return new("Degraded", false, null, null, null, null, DateTimeOffset.UtcNow);
        }
    }
}
