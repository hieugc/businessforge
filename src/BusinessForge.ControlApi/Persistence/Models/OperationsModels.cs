namespace BusinessForge.ControlApi.Persistence.Models;

public sealed class AgentExecutionEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string AgentKey { get; set; } = string.Empty;
    public string TaskId { get; set; } = string.Empty;
    public string WorkflowKind { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string? ToolName { get; set; }
    public long DurationMs { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class WorkflowCheckpoint
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string TaskId { get; set; } = string.Empty;
    public string AgentKey { get; set; } = string.Empty;
    public string WorkflowStage { get; set; } = string.Empty;
    public string RevisionSha { get; set; } = string.Empty;
    public string DecisionsJson { get; set; } = "[]";
    public string ArtifactsJson { get; set; } = "[]";
    public bool Resumed { get; set; }
    public DateTimeOffset ExpiresAt { get; set; } = DateTimeOffset.UtcNow.AddDays(7);
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ToolPermissionPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string AllowedRolesJson { get; set; } = "[\"Editor\",\"Admin\"]";
    public bool RequiresWorktreeIsolation { get; set; } = true;
    public int RateLimitPerMinute { get; set; } = 60;
    public bool Enabled { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
