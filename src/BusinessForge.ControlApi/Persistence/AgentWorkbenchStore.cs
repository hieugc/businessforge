using System.Text.Json;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

public sealed class AgentWorkbenchStore(MetadataDbContext db)
{
    internal enum DispatchResult { Created, NotFound, NotApproved, ApprovalConflict }

    internal sealed record ExpectedSpecApproval(int Version, string Sha256);

    public Task<List<SpecificationTask>> ListSpecificationsAsync(Guid workspaceId, CancellationToken ct) =>
        db.SpecificationTasks.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId)
            .OrderByDescending(x => x.UpdatedAt)
            .ToListAsync(ct);

    public async Task<SpecificationTask> CreateSpecificationAsync(
        Guid workspaceId, string projectId, string title, string requirementSummary,
        string? modelId, IReadOnlyList<string>? skills, CancellationToken ct)
    {
        var item = new SpecificationTask
        {
            WorkspaceId = workspaceId,
            ProjectId = projectId.Trim(),
            Title = title.Trim(),
            RequirementSummary = requirementSummary.Trim(),
            ModelId = modelId?.Trim(),
            LoadedSkillsJson = JsonSerializer.Serialize(skills ?? []),
        };
        db.SpecificationTasks.Add(item);
        db.AgentExecutionEvents.Add(new AgentExecutionEvent
        {
            WorkspaceId = workspaceId,
            AgentKey = "system",
            TaskId = item.Id.ToString("D"),
            WorkflowKind = "SpecificationFactory",
            EventType = "Created",
            Summary = $"Specification task created: {item.Title}"
        });
        await db.SaveChangesAsync(ct);
        return item;
    }

    public Task<SpecificationTask?> GetSpecificationTrackedAsync(Guid workspaceId, Guid id, CancellationToken ct) =>
        db.SpecificationTasks.SingleOrDefaultAsync(x => x.Id == id && x.WorkspaceId == workspaceId, ct);

    public async Task SaveSpecificationTransitionAsync(SpecificationTask item, string actorId, string action, CancellationToken ct)
    {
        db.AgentExecutionEvents.Add(new AgentExecutionEvent
        {
            WorkspaceId = item.WorkspaceId,
            AgentKey = item.AssignedAgentId ?? actorId,
            TaskId = item.Id.ToString("D"),
            WorkflowKind = "SpecificationFactory",
            EventType = $"Spec.{action}",
            Summary = $"Specification '{item.Title}' transitioned to {item.Status} (v{item.Version})"
        });
        await db.SaveChangesAsync(ct);
    }

    public Task<List<ImplementationTask>> ListImplementationsAsync(Guid workspaceId, CancellationToken ct) =>
        db.ImplementationTasks.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(ct);

    internal async Task<(DispatchResult Result, ImplementationTask? Task)> CreateImplementationAsync(
        Guid workspaceId, Guid specTaskId, string title, IReadOnlyList<Guid>? dependsOn,
        string? assignedAgentId, string? worktreePath, ExpectedSpecApproval? expectedApproval, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Hold the approval row until the task and its event have been committed.
        var spec = await db.SpecificationTasks.FromSqlInterpolated($"""
            SELECT * FROM specification_tasks WHERE workspace_id = {workspaceId} AND id = {specTaskId} FOR SHARE
            """).AsNoTracking().SingleOrDefaultAsync(ct);
        if (spec is null)
            return (DispatchResult.NotFound, null);
        if (spec.Status is not ("Approved" or "HandedOff"))
            return (DispatchResult.NotApproved, null);

        var approvedSha = spec.ApprovedSpecVersion == spec.Version &&
            spec.ApprovedSpecSha256 is { } recordedSha && recordedSha == spec.ComputeContentSha256() ? recordedSha : null;
        if (expectedApproval is not null && (approvedSha is null || expectedApproval.Version != spec.Version ||
            !string.Equals(expectedApproval.Sha256, approvedSha, StringComparison.OrdinalIgnoreCase)))
            return (DispatchResult.ApprovalConflict, null);

        var task = new ImplementationTask
        {
            WorkspaceId = workspaceId,
            SpecTaskId = spec.Id,
            SpecVersion = approvedSha is null ? null : spec.Version,
            SpecSha256 = approvedSha,
            SpecContentSnapshot = approvedSha is null ? null : spec.SpecContent,
            ProjectId = spec.ProjectId,
            Title = title.Trim(),
            DependsOnJson = JsonSerializer.Serialize(dependsOn ?? []),
            AssignedAgentId = assignedAgentId,
            WorktreePath = worktreePath
        };
        db.ImplementationTasks.Add(task);
        db.AgentExecutionEvents.Add(new AgentExecutionEvent
        {
            WorkspaceId = workspaceId,
            AgentKey = assignedAgentId ?? "planner",
            TaskId = task.Id.ToString("D"),
            WorkflowKind = "ImplementationFactory",
            EventType = "Planned",
            Summary = $"Implementation task planned: {task.Title}"
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (DispatchResult.Created, task);
    }

    public Task<ImplementationTask?> GetImplementationTrackedAsync(Guid workspaceId, Guid id, CancellationToken ct) =>
        db.ImplementationTasks.SingleOrDefaultAsync(x => x.Id == id && x.WorkspaceId == workspaceId, ct);

    public async Task SaveImplementationTransitionAsync(ImplementationTask task, string actorId, string action, CancellationToken ct)
    {
        db.AgentExecutionEvents.Add(new AgentExecutionEvent
        {
            WorkspaceId = task.WorkspaceId,
            AgentKey = task.AssignedAgentId ?? actorId,
            TaskId = task.Id.ToString("D"),
            WorkflowKind = "ImplementationFactory",
            EventType = $"Impl.{action}",
            Summary = $"Implementation '{task.Title}' -> {task.Status} (retries={task.RetryCount})"
        });
        await db.SaveChangesAsync(ct);
    }

    public Task<List<AgentRecord>> ListAgentsAsync(Guid workspaceId, CancellationToken ct) =>
        db.AgentRecords.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId)
            .OrderBy(x => x.AgentKey)
            .ToListAsync(ct);

    public async Task<AgentRecord> UpsertAgentAsync(AgentRecord agent, CancellationToken ct)
    {
        var existing = await db.AgentRecords.SingleOrDefaultAsync(x => x.WorkspaceId == agent.WorkspaceId && x.AgentKey == agent.AgentKey, ct);
        if (existing is null)
        {
            db.AgentRecords.Add(agent);
            await db.SaveChangesAsync(ct);
            return agent;
        }
        existing.Role = agent.Role;
        existing.ModelId = agent.ModelId;
        existing.CurrentWorkflow = agent.CurrentWorkflow;
        existing.CurrentTaskId = agent.CurrentTaskId;
        existing.Status = agent.Status;
        existing.LoadedSkillsJson = agent.LoadedSkillsJson;
        existing.AvailableToolsJson = agent.AvailableToolsJson;
        existing.ContextTokensUsed = agent.ContextTokensUsed;
        existing.ContextTokenBudget = agent.ContextTokenBudget;
        existing.CurrentCheckpoint = agent.CurrentCheckpoint;
        existing.LastCompletedAction = agent.LastCompletedAction;
        existing.CurrentBlocker = agent.CurrentBlocker;
        existing.NextAction = agent.NextAction;
        existing.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return existing;
    }

    public Task<List<AgentExecutionEvent>> GetAgentHistoryAsync(Guid workspaceId, string agentKey, CancellationToken ct) =>
        db.AgentExecutionEvents.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId && x.AgentKey == agentKey)
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .ToListAsync(ct);
}
