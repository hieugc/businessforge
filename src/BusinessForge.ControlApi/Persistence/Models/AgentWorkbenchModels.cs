using System.Security.Cryptography;
using System.Text;

namespace BusinessForge.ControlApi.Persistence.Models;

public sealed class SpecificationTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string ProjectId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string RequirementSummary { get; set; } = string.Empty;
    public string Status { get; set; } = "Inbox";
    public string? AssignedAgentId { get; set; }
    public string? ModelId { get; set; }
    public string LoadedSkillsJson { get; set; } = "[]";
    public string ResearchNotes { get; set; } = string.Empty;
    public string ArchitectureCandidatesJson { get; set; } = "[]";
    public string PrototypeSummaryJson { get; set; } = "{}";
    public string SpecContent { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public string ValidationStatus { get; set; } = "NotRun";
    public string? ReviewerId { get; set; }
    public string? ReviewDecision { get; set; }
    public string? ReviewNotes { get; set; }
    public string ExecutionPlanJson { get; set; } = "[]";
    public DateTimeOffset? ApprovedAt { get; set; }
    public int? ApprovedSpecVersion { get; set; }
    public string? ApprovedSpecSha256 { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    internal string ComputeContentSha256() => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(SpecContent)));
}

public sealed class ImplementationTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public Guid SpecTaskId { get; set; }
    public int? SpecVersion { get; set; }
    public string? SpecSha256 { get; set; }
    public string? SpecContentSnapshot { get; set; }
    public string ProjectId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = "Planned";
    public string DependsOnJson { get; set; } = "[]";
    public string? AssignedAgentId { get; set; }
    public string? WorktreePath { get; set; }
    public string ChangedFilesJson { get; set; } = "[]";
    public string TestSummaryJson { get; set; } = "{}";
    public string CodeReviewNotes { get; set; } = string.Empty;
    public string AcceptanceEvidenceJson { get; set; } = "{}";
    public int RetryCount { get; set; }
    public string CheckpointJson { get; set; } = "{}";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AgentRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string AgentKey { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string ModelId { get; set; } = string.Empty;
    public string CurrentWorkflow { get; set; } = "Idle";
    public string? CurrentTaskId { get; set; }
    public string Status { get; set; } = "Idle";
    public string LoadedSkillsJson { get; set; } = "[]";
    public string AvailableToolsJson { get; set; } = "[]";
    public int ContextTokensUsed { get; set; }
    public int ContextTokenBudget { get; set; } = 128000;
    public string CurrentCheckpoint { get; set; } = string.Empty;
    public string LastCompletedAction { get; set; } = string.Empty;
    public string? CurrentBlocker { get; set; }
    public string NextAction { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
