using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

public sealed class ControlApiAdminPostgresStore(MetadataDbContext db)
{
    public async Task<ControlUserRecord> UpsertUserAsync(ControlUserRecord record, CancellationToken ct)
    {
        var existing = await db.ControlUsers.FirstOrDefaultAsync(x => x.Id == record.Id, ct);
        if (existing is null)
        {
            db.ControlUsers.Add(record);
        }
        else
        {
            existing.Username = record.Username;
            existing.NormalizedUsername = record.NormalizedUsername;
            existing.PasswordHash = record.PasswordHash;
            existing.Role = record.Role;
            existing.DefaultWorkspaceId = record.DefaultWorkspaceId;
        }
        await db.SaveChangesAsync(ct);
        return record;
    }

    public Task<ControlUserRecord?> FindUserByNormalizedNameAsync(string normalizedUsername, CancellationToken ct)
        => db.ControlUsers.AsNoTracking().FirstOrDefaultAsync(x => x.NormalizedUsername == normalizedUsername, ct);

    public async Task<ControlUserRecord?> UpdateUserRoleAsync(Guid workspaceId, string userId, string role, CancellationToken ct)
    {
        var user = await db.ControlUsers.FirstOrDefaultAsync(x => x.Id == userId && x.DefaultWorkspaceId == workspaceId, ct);
        if (user is null) return null;
        user.Role = role;
        var membership = await db.WorkspaceMemberships.FirstOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.UserId == userId, ct);
        if (membership is not null) membership.Role = role;
        await db.SaveChangesAsync(ct);
        return user;
    }

    public async Task<bool> DeleteUserAsync(Guid workspaceId, string userId, CancellationToken ct)
    {
        var user = await db.ControlUsers.FirstOrDefaultAsync(x => x.Id == userId && x.DefaultWorkspaceId == workspaceId, ct);
        if (user is null) return false;
        var memberships = await db.WorkspaceMemberships.Where(x => x.UserId == userId && x.WorkspaceId == workspaceId).ToListAsync(ct);
        if (memberships.Count > 0) db.WorkspaceMemberships.RemoveRange(memberships);
        db.ControlUsers.Remove(user);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<WorkspaceDirectoryRecord> UpsertWorkspaceAsync(WorkspaceDirectoryRecord record, CancellationToken ct)
    {
        var existing = await db.WorkspaceDirectory.FirstOrDefaultAsync(x => x.Id == record.Id, ct);
        if (existing is null)
        {
            db.WorkspaceDirectory.Add(record);
        }
        else
        {
            existing.Name = record.Name;
            existing.Region = record.Region;
            existing.DefaultTargetStack = record.DefaultTargetStack;
        }
        await db.SaveChangesAsync(ct);
        return record;
    }

    public Task<List<WorkspaceDirectoryRecord>> ListWorkspacesAsync(CancellationToken ct)
        => db.WorkspaceDirectory.AsNoTracking().OrderBy(x => x.CreatedAt).ToListAsync(ct);

    public async Task<List<(WorkspaceDirectoryRecord Workspace, string Role)>> ListAuthorizedWorkspacesAsync(
        string userId,
        Guid currentWorkspaceId,
        string fallbackRole,
        CancellationToken ct)
    {
        var memberships = await db.WorkspaceMemberships.AsNoTracking()
            .Where(m => m.UserId == userId)
            .ToDictionaryAsync(m => m.WorkspaceId, m => m.Role, ct);
        var rows = await db.WorkspaceDirectory.AsNoTracking()
            .Where(w => w.OwnerUserId == userId || w.Id == currentWorkspaceId || memberships.Keys.Contains(w.Id))
            .OrderBy(w => w.CreatedAt)
            .ToListAsync(ct);
        return rows.Select(row =>
        {
            var effectiveRole = memberships.TryGetValue(row.Id, out var mRole)
                ? mRole
                : (string.Equals(row.OwnerUserId, userId, StringComparison.Ordinal) ? "Admin" : fallbackRole);
            return (row, effectiveRole);
        }).ToList();
    }

    public async Task<ProjectReleaseRecord> AddReleaseAsync(ProjectReleaseRecord record, CancellationToken ct)
    {
        db.ProjectReleases.Add(record);
        await db.SaveChangesAsync(ct);
        return record;
    }

    public Task<List<ProjectReleaseRecord>> ListReleasesAsync(Guid workspaceId, string projectId, CancellationToken ct)
        => db.ProjectReleases.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task<ProjectRepositoryBindingRecord> UpsertRepoBindingAsync(
        ProjectRepositoryBindingRecord record,
        CancellationToken ct,
        long? expectedVersion = null)
    {
        var existing = await db.ProjectRepositoryBindings
            .FirstOrDefaultAsync(x => x.WorkspaceId == record.WorkspaceId && x.ProjectId == record.ProjectId, ct);
        if (existing is null)
        {
            if (expectedVersion is > 0)
                throw new BusinessForge.Infrastructure.Persistence.Projects.RepositoryBindingConflictException($"Repository binding '{record.ProjectId}' does not exist at version {expectedVersion}.");
            record.Version = 1L;
            db.ProjectRepositoryBindings.Add(record);
            await db.SaveChangesAsync(ct);
            return record;
        }
        if (expectedVersion.HasValue && existing.Version != expectedVersion.Value)
            throw new BusinessForge.Infrastructure.Persistence.Projects.RepositoryBindingConflictException($"Repository binding '{record.ProjectId}' version mismatch: expected {expectedVersion.Value}, current {existing.Version}.");

        existing.Provider = record.Provider;
        existing.RepositoryFullName = record.RepositoryFullName;
        existing.DefaultBranch = record.DefaultBranch;
        existing.ProjectRoot = record.ProjectRoot;
        existing.Version += 1L;
        existing.InstallationId = record.InstallationId;
        existing.UpdatedAt = record.UpdatedAt;
        await db.SaveChangesAsync(ct);
        return existing;
    }

    public async Task<OpsRegistrySkillRecord> UpsertSkillAsync(OpsRegistrySkillRecord record, CancellationToken ct)
    {
        var existing = await db.OpsRegistrySkills
            .FirstOrDefaultAsync(x => x.WorkspaceId == record.WorkspaceId && x.SkillId == record.SkillId, ct);
        if (existing is null)
        {
            db.OpsRegistrySkills.Add(record);
        }
        else
        {
            existing.Name = record.Name;
            existing.Version = record.Version;
            existing.Enabled = record.Enabled;
            existing.UpdatedAt = record.UpdatedAt;
        }
        await db.SaveChangesAsync(ct);
        return record;
    }

    public async Task<(int StatusCode, string? Error, SpecificationTask? Task)> ApproveSpecificationViaMcpAsync(
        Guid workspaceId,
        Guid taskId,
        string actorId,
        CancellationToken ct)
    {
        var specTask = await db.SpecificationTasks
            .SingleOrDefaultAsync(x => x.Id == taskId && x.WorkspaceId == workspaceId, ct);
        if (specTask is null)
            return (StatusCodes.Status404NotFound, $"Specification task '{taskId}' does not exist in this workspace.", null);

        if (string.Equals(specTask.AssignedAgentId, actorId, StringComparison.OrdinalIgnoreCase))
            return (StatusCodes.Status409Conflict, "Independent reviewer must differ from the assigned author.", null);

        var now = DateTimeOffset.UtcNow;
        specTask.Status = "Approved";
        specTask.ReviewDecision = "Approved";
        specTask.ReviewerId = actorId;
        specTask.ApprovedAt = now;
        specTask.ApprovedSpecVersion = specTask.Version;
        specTask.ApprovedSpecSha256 = specTask.ComputeContentSha256();
        specTask.UpdatedAt = now;

        db.AgentExecutionEvents.Add(new AgentExecutionEvent
        {
            WorkspaceId = workspaceId,
            AgentKey = actorId,
            TaskId = specTask.Id.ToString("D"),
            WorkflowKind = "SpecificationFactory",
            EventType = "McpApproved",
            Summary = $"Approved via MCP by {actorId}",
        });
        db.OpsRegistryAuditEntries.Add(new OpsRegistryAuditRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Actor = actorId,
            Action = "mcp.approve_task",
            Target = specTask.Id.ToString("D"),
            Outcome = "Approved",
            RecordedAt = now,
        });
        await db.SaveChangesAsync(ct);
        return (StatusCodes.Status200OK, null, specTask);
    }

    public async Task<ProjectRevision?> VerifyRevisionForMcpGenerationAsync(
        Guid workspaceId,
        string projectId,
        string actorId,
        CancellationToken ct)
    {
        var head = await db.ProjectRevisions
            .AsNoTracking()
            .Where(r => r.WorkspaceId == workspaceId && r.ProjectId == projectId)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (head is null) return null;

        db.OpsRegistryAuditEntries.Add(new OpsRegistryAuditRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Actor = actorId,
            Action = "mcp.run_generation",
            Target = $"{projectId}@{head.Digest}",
            Outcome = "RevisionVerified",
            RecordedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(ct);
        return head;
    }

    public async Task RecordAuditAsync(
        Guid workspaceId,
        string actor,
        string action,
        string target,
        string outcome,
        CancellationToken ct)
    {
        db.OpsRegistryAuditEntries.Add(new OpsRegistryAuditRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Actor = actor,
            Action = action,
            Target = target,
            Outcome = outcome,
            RecordedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    public Task<int> GetEffectiveRateLimitPerMinuteAsync(Guid workspaceId, int defaultLimit, CancellationToken ct)
        => GetEffectiveRateLimitPerMinuteAsync(workspaceId, string.Empty, defaultLimit, ct);

    public async Task<int> GetEffectiveRateLimitPerMinuteAsync(Guid workspaceId, string requestPath, int defaultLimit, CancellationToken ct)
    {
        var policies = await db.ToolPermissionPolicies
            .AsNoTracking()
            .Where(p => p.WorkspaceId == workspaceId && p.Enabled && p.RateLimitPerMinute > 0)
            .ToListAsync(ct);
        var matched = policies
            .Where(p => IsPolicyApplicableToPath(p.ToolName, requestPath))
            .Select(p => p.RateLimitPerMinute)
            .ToList();
        return matched.Count > 0 ? matched.Min() : defaultLimit;
    }

    private static bool IsPolicyApplicableToPath(string toolKey, string requestPath)
    {
        if (string.IsNullOrWhiteSpace(toolKey)) return false;
        if (toolKey is "*" or "global" or "default") return true;
        if (string.IsNullOrWhiteSpace(requestPath)) return true;
        return requestPath.Contains(toolKey, StringComparison.OrdinalIgnoreCase);
    }

    public Task<List<OpsRegistryAuditRecord>> ListAuditEntriesAsync(Guid workspaceId, CancellationToken ct)
        => db.OpsRegistryAuditEntries.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId)
            .OrderByDescending(x => x.RecordedAt)
            .Take(200)
            .ToListAsync(ct);

    public Task<List<OpsRegistrySkillRecord>> ListSkillsAsync(Guid workspaceId, CancellationToken ct)
        => db.OpsRegistrySkills.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId)
            .OrderBy(x => x.SkillId)
            .ToListAsync(ct);

    public Task<ProjectRepositoryBindingRecord?> GetRepoBindingAsync(Guid workspaceId, string projectId, CancellationToken ct)
        => db.ProjectRepositoryBindings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId, ct);
}
