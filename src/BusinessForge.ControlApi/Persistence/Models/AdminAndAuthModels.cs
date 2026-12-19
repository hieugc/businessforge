namespace BusinessForge.ControlApi.Persistence.Models;

public sealed class ControlUserRecord
{
    public string Id { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string NormalizedUsername { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "Viewer";
    public Guid DefaultWorkspaceId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class WorkspaceMembershipRecord
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Role { get; set; } = "Viewer";
    public DateTimeOffset AssignedAt { get; set; }
}

public sealed class WorkspaceDirectoryRecord
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Region { get; set; } = "local";
    public string DefaultTargetStack { get; set; } = "dotnet10-react";
    public string OwnerUserId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ProjectReleaseRecord
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string ProjectId { get; set; } = string.Empty;
    public string VersionTag { get; set; } = string.Empty;
    public Guid? SourceJobId { get; set; }
    public string ArtifactSha256 { get; set; } = string.Empty;
    public string Status { get; set; } = "Staged";
    public string? CommitSha { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ProjectRepositoryBindingRecord
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string ProjectId { get; set; } = string.Empty;
    public string Provider { get; set; } = "github";
    public string RepositoryFullName { get; set; } = string.Empty;
    public string DefaultBranch { get; set; } = "main";
    public string ProjectRoot { get; set; } = string.Empty;
    public long Version { get; set; } = 1L;
    public long? InstallationId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class OpsRegistryAuditRecord
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Actor { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public DateTimeOffset RecordedAt { get; set; }
}

public sealed class OpsRegistrySkillRecord
{
    public string SkillId { get; set; } = string.Empty;
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public bool Enabled { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class OpsRegistryToolRecord
{
    public Guid WorkspaceId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string Kind { get; set; } = "CLI";
    public string Description { get; set; } = string.Empty;
    public string SchemaJson { get; set; } = "{}";
    public long Version { get; set; } = 1;
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class OpsRegistryMemoryRecord
{
    public Guid WorkspaceId { get; set; }
    public string EntryKey { get; set; } = string.Empty;
    public string Scope { get; set; } = "workspace";
    public string? ProjectId { get; set; }
    public string ValueJson { get; set; } = "{}";
    public long Version { get; set; } = 1;
    public DateTimeOffset UpdatedAt { get; set; }
}
