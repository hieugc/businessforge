namespace BusinessForge.ControlApi.Persistence.Models;

public sealed class GenerationJobExecution
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public GenerationJob Job { get; set; } = null!;
    public int AttemptNumber { get; set; }
    public string WorkerId { get; set; } = string.Empty;
    public string Status { get; set; } = "Running";
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FinishedAt { get; set; }
    public string? FailureCode { get; set; }
    public string? FailureDetail { get; set; }
}
