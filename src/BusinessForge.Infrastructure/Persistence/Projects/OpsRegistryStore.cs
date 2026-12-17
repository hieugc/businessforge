using System.Text.Json;

namespace BusinessForge.Infrastructure.Persistence.Projects;

public sealed record SecurityAuditEventRecord(
    Guid Id,
    Guid WorkspaceId,
    string ActorUserId,
    string Action,
    string TargetType,
    string TargetId,
    string Summary,
    DateTimeOffset OccurredAtUtc);

public sealed record AgentSkillRecord(
    string SkillKey,
    string Name,
    string Version,
    string Description,
    string Category,
    bool Enabled,
    DateTimeOffset UpdatedAtUtc);

public sealed record ToolInventoryRecord(
    string ToolName,
    string Kind,
    string Description,
    string SchemaJson,
    DateTimeOffset UpdatedAtUtc);

public sealed record WorkspaceMemoryEntryRecord(
    string EntryKey,
    string Scope,
    string? ProjectId,
    string ValueJson,
    long Version,
    DateTimeOffset UpdatedAtUtc);

public sealed class OpsRegistryConflictException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>Stores workspace-scoped security audit events, skills, tool inventory, and memory entries.</summary>
public sealed class OpsRegistryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _workspaceRoot;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public OpsRegistryStore(string workspaceRoot)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot);
    }

    public async Task AppendAuditAsync(
        Guid workspaceId, string actorUserId, string action, string targetType, string targetId, string summary, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await AppendAuditLockedAsync(workspaceId, actorUserId, action, targetType, targetId, summary, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<SecurityAuditEventRecord>> ListAuditEventsAsync(
        Guid workspaceId, string? actor, string? action, int limit, CancellationToken ct = default)
    {
        var path = StatePath(workspaceId, "audit-events.json");
        await _gate.WaitAsync(ct);
        try
        {
            var items = await ReadLockedAsync<SecurityAuditEventRecord>(path, ct);
            IEnumerable<SecurityAuditEventRecord> q = items;
            if (!string.IsNullOrWhiteSpace(actor))
                q = q.Where(x => x.ActorUserId.Contains(actor.Trim(), StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(action))
                q = q.Where(x => x.Action.Contains(action.Trim(), StringComparison.OrdinalIgnoreCase));
            return q.OrderByDescending(x => x.OccurredAtUtc).Take(Math.Clamp(limit, 1, 100)).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<AgentSkillRecord>> ListSkillsAsync(Guid workspaceId, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return (await ReadLockedAsync<AgentSkillRecord>(StatePath(workspaceId, "agent-skills.json"), ct))
                .OrderBy(s => s.SkillKey, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<AgentSkillRecord> UpsertSkillAsync(
        Guid workspaceId, string actorUserId, string skillKey, string name, string version,
        string description, string category, bool enabled, bool createOnly, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(skillKey) || string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("SkillKey and Name are required.");

        var key = skillKey.Trim();
        var path = StatePath(workspaceId, "agent-skills.json");
        await _gate.WaitAsync(ct);
        try
        {
            var list = await ReadLockedAsync<AgentSkillRecord>(path, ct);
            var idx = list.FindIndex(s => string.Equals(s.SkillKey, key, StringComparison.OrdinalIgnoreCase));
            if (createOnly && idx >= 0)
                throw new OpsRegistryConflictException("SKILL_EXISTS", $"Skill '{key}' already exists.");
            if (!createOnly && idx < 0)
                throw new KeyNotFoundException($"Skill '{key}' not found.");

            var record = new AgentSkillRecord(
                key, name.Trim(), string.IsNullOrWhiteSpace(version) ? "1.0.0" : version.Trim(),
                description?.Trim() ?? string.Empty, string.IsNullOrWhiteSpace(category) ? "General" : category.Trim(),
                enabled, DateTimeOffset.UtcNow);
            if (idx >= 0) list[idx] = record; else list.Add(record);
            await WriteLockedAsync(path, list, ct);
            await AppendAuditLockedAsync(workspaceId, actorUserId, createOnly ? "Skill.Created" : "Skill.Updated", "AgentSkill", key, $"{record.Name} ({record.Version})", ct);
            return record;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteSkillAsync(Guid workspaceId, string actorUserId, string skillKey, CancellationToken ct = default)
    {
        var path = StatePath(workspaceId, "agent-skills.json");
        await _gate.WaitAsync(ct);
        try
        {
            var list = await ReadLockedAsync<AgentSkillRecord>(path, ct);
            var removed = list.RemoveAll(s => string.Equals(s.SkillKey, skillKey.Trim(), StringComparison.OrdinalIgnoreCase));
            if (removed == 0) return false;
            await WriteLockedAsync(path, list, ct);
            await AppendAuditLockedAsync(workspaceId, actorUserId, "Skill.Deleted", "AgentSkill", skillKey.Trim(), $"Deleted skill {skillKey.Trim()}", ct);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<ToolInventoryRecord>> ListToolsAsync(Guid workspaceId, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return (await ReadLockedAsync<ToolInventoryRecord>(StatePath(workspaceId, "tool-inventory.json"), ct))
                .OrderBy(t => t.ToolName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ToolInventoryRecord> UpsertToolAsync(
        Guid workspaceId, string actorUserId, string toolName, string kind, string description,
        string schemaJson, bool createOnly, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(toolName))
            throw new ArgumentException("ToolName is required.");

        var key = toolName.Trim();
        var path = StatePath(workspaceId, "tool-inventory.json");
        await _gate.WaitAsync(ct);
        try
        {
            var list = await ReadLockedAsync<ToolInventoryRecord>(path, ct);
            var idx = list.FindIndex(t => string.Equals(t.ToolName, key, StringComparison.OrdinalIgnoreCase));
            if (createOnly && idx >= 0)
                throw new OpsRegistryConflictException("TOOL_EXISTS", $"Tool '{key}' already exists.");
            if (!createOnly && idx < 0)
                throw new KeyNotFoundException($"Tool '{key}' not found.");

            var record = new ToolInventoryRecord(
                key, string.IsNullOrWhiteSpace(kind) ? "CLI" : kind.Trim(),
                description?.Trim() ?? string.Empty,
                string.IsNullOrWhiteSpace(schemaJson) ? "{}" : schemaJson.Trim(),
                DateTimeOffset.UtcNow);
            if (idx >= 0) list[idx] = record; else list.Add(record);
            await WriteLockedAsync(path, list, ct);
            await AppendAuditLockedAsync(workspaceId, actorUserId, createOnly ? "Tool.Created" : "Tool.Updated", "ToolInventory", key, $"{record.ToolName} ({record.Kind})", ct);
            return record;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<WorkspaceMemoryEntryRecord>> ListMemoryAsync(
        Guid workspaceId, string? scope, string? projectId, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            IEnumerable<WorkspaceMemoryEntryRecord> q = await ReadLockedAsync<WorkspaceMemoryEntryRecord>(StatePath(workspaceId, "memory-entries.json"), ct);
            if (!string.IsNullOrWhiteSpace(scope))
                q = q.Where(m => string.Equals(m.Scope, scope.Trim(), StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(projectId))
                q = q.Where(m => string.Equals(m.ProjectId, projectId.Trim(), StringComparison.OrdinalIgnoreCase));
            return q.OrderBy(m => m.EntryKey, StringComparer.OrdinalIgnoreCase).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<WorkspaceMemoryEntryRecord> UpsertMemoryAsync(
        Guid workspaceId, string actorUserId, string entryKey, string scope, string? projectId,
        string valueJson, long? expectedVersion, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(entryKey))
            throw new ArgumentException("EntryKey is required.");
        if (string.IsNullOrWhiteSpace(valueJson) || valueJson.Length > 65536)
            throw new ArgumentException("ValueJson is required and must be <= 64KB.");
        using var _ = JsonDocument.Parse(valueJson);

        var key = entryKey.Trim();
        var path = StatePath(workspaceId, "memory-entries.json");
        await _gate.WaitAsync(ct);
        try
        {
            var list = await ReadLockedAsync<WorkspaceMemoryEntryRecord>(path, ct);
            var idx = list.FindIndex(m => string.Equals(m.EntryKey, key, StringComparison.OrdinalIgnoreCase));
            var existing = idx >= 0 ? list[idx] : null;
            if (existing is null)
            {
                if (expectedVersion is not null)
                    throw new OpsRegistryConflictException("MEMORY_VERSION_CONFLICT", "Memory entry does not exist for expectedVersion.");
            }
            else if (expectedVersion is null || existing.Version != expectedVersion.Value)
            {
                throw new OpsRegistryConflictException("MEMORY_VERSION_CONFLICT", "Memory entry version has changed.");
            }

            var nextVersion = existing is null ? 1L : existing.Version + 1L;
            var record = new WorkspaceMemoryEntryRecord(
                key, string.IsNullOrWhiteSpace(scope) ? "workspace" : scope.Trim(),
                string.IsNullOrWhiteSpace(projectId) ? null : projectId.Trim(),
                valueJson, nextVersion, DateTimeOffset.UtcNow);
            if (idx >= 0) list[idx] = record; else list.Add(record);
            await WriteLockedAsync(path, list, ct);
            await AppendAuditLockedAsync(workspaceId, actorUserId, "Memory.Upserted", "MemoryEntry", key, $"{key} v{nextVersion}", ct);
            return record;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteMemoryAsync(Guid workspaceId, string actorUserId, string entryKey, CancellationToken ct = default)
    {
        var path = StatePath(workspaceId, "memory-entries.json");
        await _gate.WaitAsync(ct);
        try
        {
            var list = await ReadLockedAsync<WorkspaceMemoryEntryRecord>(path, ct);
            var removed = list.RemoveAll(m => string.Equals(m.EntryKey, entryKey.Trim(), StringComparison.OrdinalIgnoreCase));
            if (removed == 0) return false;
            await WriteLockedAsync(path, list, ct);
            await AppendAuditLockedAsync(workspaceId, actorUserId, "Memory.Deleted", "MemoryEntry", entryKey.Trim(), $"Deleted memory {entryKey.Trim()}", ct);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task AppendAuditLockedAsync(
        Guid workspaceId, string actorUserId, string action, string targetType, string targetId, string summary, CancellationToken ct)
    {
        var path = StatePath(workspaceId, "audit-events.json");
        var list = await ReadLockedAsync<SecurityAuditEventRecord>(path, ct);
        list.Add(new SecurityAuditEventRecord(Guid.NewGuid(), workspaceId, actorUserId, action, targetType, targetId, summary, DateTimeOffset.UtcNow));
        if (list.Count > 500) list = list[^500..];
        await WriteLockedAsync(path, list, ct);
    }

    private static async Task<List<T>> ReadLockedAsync<T>(string path, CancellationToken ct)
    {
        if (!File.Exists(path)) return [];
        return JsonSerializer.Deserialize<List<T>>(await File.ReadAllTextAsync(path, ct), JsonOptions) ?? [];
    }

    private static async Task WriteLockedAsync<T>(string path, List<T> list, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(list, JsonOptions), ct);
    }

    private string StatePath(Guid workspaceId, string fileName)
    {
        if (workspaceId == Guid.Empty) throw new ArgumentException("WorkspaceId is required.");
        return Path.Combine(_workspaceRoot, "workspaces", workspaceId.ToString("D"), "state", fileName);
    }
}
