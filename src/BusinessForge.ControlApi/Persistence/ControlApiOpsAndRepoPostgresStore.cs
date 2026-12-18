using System.Text.Json;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.Infrastructure.Persistence.Projects;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

public sealed class ControlApiOpsAndRepoPostgresStore(MetadataDbContext db)
{
    public async Task<IReadOnlyList<SecurityAuditEventRecord>> ListAuditEventsAsync(
        Guid workspaceId, string? actor, string? action, int limit, CancellationToken ct)
    {
        var query = db.OpsRegistryAuditEntries.AsNoTracking().Where(x => x.WorkspaceId == workspaceId);
        if (!string.IsNullOrWhiteSpace(actor))
            query = query.Where(x => x.Actor == actor);
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(x => x.Action == action);
        var bounded = Math.Clamp(limit, 1, 200);
        var rows = await query.OrderByDescending(x => x.RecordedAt).Take(bounded).ToListAsync(ct);
        return rows.Select(r => new SecurityAuditEventRecord(
            r.Id, r.WorkspaceId, r.Actor, r.Action, "ops", r.Target, r.Outcome, r.RecordedAt)).ToList();
    }

    public async Task<IReadOnlyList<AgentSkillRecord>> ListSkillsAsync(Guid workspaceId, CancellationToken ct)
    {
        var rows = await db.OpsRegistrySkills.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId).OrderBy(x => x.SkillId).ToListAsync(ct);
        return rows.Select(r => new AgentSkillRecord(
            r.SkillId, r.Name, r.Version, string.Empty, "General", r.Enabled, r.UpdatedAt)).ToList();
    }

    public async Task<AgentSkillRecord> UpsertSkillAsync(
        Guid workspaceId, string actor, string skillKey, string name, string version,
        string description, string category, bool enabled, bool createOnly, CancellationToken ct)
    {
        var key = skillKey.Trim();
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("SkillKey is required.", nameof(skillKey));
        var now = DateTimeOffset.UtcNow;
        var existing = await db.OpsRegistrySkills.FirstOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.SkillId == key, ct);
        if (createOnly && existing is not null)
            throw new OpsRegistryConflictException("SKILL_EXISTS", $"Skill '{key}' already exists.");
        if (!createOnly && existing is null)
            throw new KeyNotFoundException($"Skill '{key}' not found.");

        if (existing is null)
        {
            existing = new OpsRegistrySkillRecord
            {
                WorkspaceId = workspaceId, SkillId = key, Name = name.Trim(),
                Version = version, Enabled = enabled, UpdatedAt = now,
            };
            db.OpsRegistrySkills.Add(existing);
        }
        else
        {
            existing.Name = name.Trim();
            existing.Version = version;
            existing.Enabled = enabled;
            existing.UpdatedAt = now;
        }
        db.OpsRegistryAuditEntries.Add(NewAudit(workspaceId, actor, createOnly ? "skill.create" : "skill.update", key, "Success", now));
        await db.SaveChangesAsync(ct);
        return new AgentSkillRecord(existing.SkillId, existing.Name, existing.Version, description, category, existing.Enabled, now);
    }

    public async Task<bool> DeleteSkillAsync(Guid workspaceId, string actor, string skillKey, CancellationToken ct)
    {
        var existing = await db.OpsRegistrySkills.FirstOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.SkillId == skillKey, ct);
        if (existing is null) return false;
        db.OpsRegistrySkills.Remove(existing);
        db.OpsRegistryAuditEntries.Add(NewAudit(workspaceId, actor, "skill.delete", skillKey, "Success", DateTimeOffset.UtcNow));
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<ToolInventoryRecord>> ListToolsAsync(Guid workspaceId, CancellationToken ct)
    {
        var rows = await db.OpsRegistryTools.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId).OrderBy(x => x.ToolName).ToListAsync(ct);
        return rows.Select(r => new ToolInventoryRecord(r.ToolName, r.Kind, r.Description, r.SchemaJson, r.UpdatedAt)).ToList();
    }

    public async Task<ToolInventoryRecord> UpsertToolAsync(
        Guid workspaceId, string actor, string toolName, string kind, string description,
        string schemaJson, bool createOnly, CancellationToken ct)
    {
        var name = toolName.Trim();
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("ToolName is required.", nameof(toolName));
        using var _ = JsonDocument.Parse(schemaJson);
        var now = DateTimeOffset.UtcNow;
        var existing = await db.OpsRegistryTools.FirstOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.ToolName == name, ct);
        if (createOnly && existing is not null)
            throw new OpsRegistryConflictException("TOOL_EXISTS", $"Tool '{name}' already exists.");
        if (!createOnly && existing is null)
            throw new KeyNotFoundException($"Tool '{name}' not found.");

        if (existing is null)
        {
            existing = new OpsRegistryToolRecord
            {
                WorkspaceId = workspaceId, ToolName = name, Kind = kind, Description = description,
                SchemaJson = schemaJson, Version = 1, UpdatedAt = now,
            };
            db.OpsRegistryTools.Add(existing);
        }
        else
        {
            existing.Kind = kind;
            existing.Description = description;
            existing.SchemaJson = schemaJson;
            existing.Version += 1;
            existing.UpdatedAt = now;
        }
        db.OpsRegistryAuditEntries.Add(NewAudit(workspaceId, actor, createOnly ? "tool.create" : "tool.update", name, "Success", now));
        await db.SaveChangesAsync(ct);
        return new ToolInventoryRecord(existing.ToolName, existing.Kind, existing.Description, existing.SchemaJson, now);
    }

    public async Task<IReadOnlyList<WorkspaceMemoryEntryRecord>> ListMemoryAsync(
        Guid workspaceId, string? scope, string? projectId, CancellationToken ct)
    {
        var query = db.OpsRegistryMemoryEntries.AsNoTracking().Where(x => x.WorkspaceId == workspaceId);
        if (!string.IsNullOrWhiteSpace(scope)) query = query.Where(x => x.Scope == scope);
        if (!string.IsNullOrWhiteSpace(projectId)) query = query.Where(x => x.ProjectId == projectId);
        var rows = await query.OrderBy(x => x.EntryKey).ToListAsync(ct);
        return rows.Select(r => new WorkspaceMemoryEntryRecord(r.EntryKey, r.Scope, r.ProjectId, r.ValueJson, r.Version, r.UpdatedAt)).ToList();
    }

    public async Task<WorkspaceMemoryEntryRecord> UpsertMemoryAsync(
        Guid workspaceId, string actor, string entryKey, string scope, string? projectId,
        string valueJson, long? expectedVersion, CancellationToken ct)
    {
        var key = entryKey.Trim();
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("EntryKey is required.", nameof(entryKey));
        using var _ = JsonDocument.Parse(valueJson);
        var now = DateTimeOffset.UtcNow;
        var existing = await db.OpsRegistryMemoryEntries.FirstOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.EntryKey == key, ct);
        if (expectedVersion.HasValue && (existing?.Version ?? 0) != expectedVersion.Value)
            throw new OpsRegistryConflictException("MEMORY_VERSION_CONFLICT", $"Expected version {expectedVersion.Value} for '{key}'.");

        if (existing is null)
        {
            existing = new OpsRegistryMemoryRecord
            {
                WorkspaceId = workspaceId, EntryKey = key, Scope = scope, ProjectId = projectId,
                ValueJson = valueJson, Version = 1, UpdatedAt = now,
            };
            db.OpsRegistryMemoryEntries.Add(existing);
        }
        else
        {
            existing.Scope = scope;
            existing.ProjectId = projectId;
            existing.ValueJson = valueJson;
            existing.Version += 1;
            existing.UpdatedAt = now;
        }
        db.OpsRegistryAuditEntries.Add(NewAudit(workspaceId, actor, "memory.upsert", key, "Success", now));
        await db.SaveChangesAsync(ct);
        return new WorkspaceMemoryEntryRecord(existing.EntryKey, existing.Scope, existing.ProjectId, existing.ValueJson, existing.Version, now);
    }

    public async Task<bool> DeleteMemoryAsync(Guid workspaceId, string actor, string entryKey, CancellationToken ct)
    {
        var existing = await db.OpsRegistryMemoryEntries.FirstOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.EntryKey == entryKey, ct);
        if (existing is null) return false;
        db.OpsRegistryMemoryEntries.Remove(existing);
        db.OpsRegistryAuditEntries.Add(NewAudit(workspaceId, actor, "memory.delete", entryKey, "Success", DateTimeOffset.UtcNow));
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteRepoBindingAsync(Guid workspaceId, string projectId, CancellationToken ct)
    {
        var existing = await db.ProjectRepositoryBindings.FirstOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId, ct);
        if (existing is null) return false;
        db.ProjectRepositoryBindings.Remove(existing);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public Task<List<ControlUserRecord>> ListUsersByWorkspaceAsync(Guid workspaceId, CancellationToken ct)
        => db.ControlUsers.AsNoTracking().Where(x => x.DefaultWorkspaceId == workspaceId).OrderBy(x => x.CreatedAt).ToListAsync(ct);

    public async Task UpsertMembershipAsync(Guid workspaceId, string userId, string role, CancellationToken ct)
    {
        var existing = await db.WorkspaceMemberships.FirstOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.UserId == userId, ct);
        if (existing is null)
        {
            db.WorkspaceMemberships.Add(new WorkspaceMembershipRecord
            {
                Id = Guid.NewGuid(), WorkspaceId = workspaceId, UserId = userId, Role = role, AssignedAt = DateTimeOffset.UtcNow,
            });
        }
        else
        {
            existing.Role = role;
        }
        await db.SaveChangesAsync(ct);
    }

    private static OpsRegistryAuditRecord NewAudit(Guid ws, string actor, string action, string target, string outcome, DateTimeOffset now)
        => new() { Id = Guid.NewGuid(), WorkspaceId = ws, Actor = actor, Action = action, Target = target, Outcome = outcome, RecordedAt = now };
}
