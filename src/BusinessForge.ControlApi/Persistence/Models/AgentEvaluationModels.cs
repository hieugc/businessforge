namespace BusinessForge.ControlApi.Persistence.Models;

public sealed class EvaluationModelEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string ModelId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Tier { get; set; } = "Standard";
    public decimal InputCostPer1K { get; set; }
    public decimal OutputCostPer1K { get; set; }
    public int MaxContextTokens { get; set; } = 128000;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class BenchmarkScenario
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string InputRequirement { get; set; } = string.Empty;
    public string ApprovedSpecRef { get; set; } = string.Empty;
    public string ExpectedChecksJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class EvaluationRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public Guid ScenarioId { get; set; }
    public string ModelId { get; set; } = string.Empty;
    public string SkillMode { get; set; } = "None";
    public string LoadedSkillsJson { get; set; } = "[]";
    public string WorktreeId { get; set; } = string.Empty;
    public string Status { get; set; } = "Completed";
    public string DimensionScoresJson { get; set; } = "{}";
    public double WeightedScore { get; set; }
    public bool Accepted { get; set; }
    public bool CriticalFailure { get; set; }
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public string TokenSource { get; set; } = "Estimated";
    public decimal EstimatedCostUsd { get; set; }
    public long DurationMs { get; set; }
    public int RetryCount { get; set; }
    public int RegressionCount { get; set; }
    public string EvidenceJson { get; set; } = "{}";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
}
