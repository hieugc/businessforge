using System.Text.Json;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.ControlApi.Services;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

public sealed class AgentEvaluationStore(MetadataDbContext db)
{
    public Task<List<EvaluationModelEntry>> ListModelsAsync(Guid workspaceId, CancellationToken ct) =>
        db.EvaluationModels.AsNoTracking().Where(x => x.WorkspaceId == workspaceId).OrderBy(x => x.ModelId).ToListAsync(ct);

    public async Task<EvaluationModelEntry?> RegisterModelAsync(EvaluationModelEntry model, CancellationToken ct)
    {
        var exists = await db.EvaluationModels.AnyAsync(x => x.WorkspaceId == model.WorkspaceId && x.ModelId == model.ModelId, ct);
        if (exists) return null;
        db.EvaluationModels.Add(model);
        await db.SaveChangesAsync(ct);
        return model;
    }

    public Task<List<BenchmarkScenario>> ListScenariosAsync(Guid workspaceId, CancellationToken ct) =>
        db.BenchmarkScenarios.AsNoTracking().Where(x => x.WorkspaceId == workspaceId).OrderBy(x => x.Code).ToListAsync(ct);

    public async Task<BenchmarkScenario> CreateScenarioAsync(BenchmarkScenario scenario, CancellationToken ct)
    {
        db.BenchmarkScenarios.Add(scenario);
        await db.SaveChangesAsync(ct);
        return scenario;
    }

    public Task<List<EvaluationRun>> ListRunsAsync(Guid workspaceId, CancellationToken ct) =>
        db.EvaluationRuns.AsNoTracking().Where(x => x.WorkspaceId == workspaceId).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);

    public Task<BenchmarkScenario?> GetScenarioAsync(Guid workspaceId, Guid scenarioId, CancellationToken ct) =>
        db.BenchmarkScenarios.AsNoTracking().SingleOrDefaultAsync(x => x.Id == scenarioId && x.WorkspaceId == workspaceId, ct);

    public Task<EvaluationModelEntry?> GetModelAsync(Guid workspaceId, string modelId, CancellationToken ct) =>
        db.EvaluationModels.AsNoTracking().SingleOrDefaultAsync(x => x.ModelId == modelId && x.WorkspaceId == workspaceId, ct);

    public async Task<EvaluationRun> RecordRunAsync(
        Guid workspaceId, BenchmarkScenario scenario, EvaluationModelEntry model,
        string skillMode, IReadOnlyList<string>? loadedSkills, string worktreeId,
        EvaluationDimensionScores scores, bool explicitCriticalFailure,
        int promptTokens, int completionTokens, string tokenSource,
        long durationMs, int retryCount, int regressionCount, string? evidenceJson, CancellationToken ct)
    {
        var summary = EvaluationScoring.Compute(scores, explicitCriticalFailure);
        var cost = Math.Round((promptTokens / 1000m) * model.InputCostPer1K + (completionTokens / 1000m) * model.OutputCostPer1K, 6);
        var run = new EvaluationRun
        {
            WorkspaceId = workspaceId,
            ScenarioId = scenario.Id,
            ModelId = model.ModelId,
            SkillMode = skillMode,
            LoadedSkillsJson = JsonSerializer.Serialize(loadedSkills ?? []),
            WorktreeId = worktreeId.Trim(),
            Status = "Completed",
            DimensionScoresJson = JsonSerializer.Serialize(summary.DimensionBreakdown),
            WeightedScore = summary.WeightedScore,
            Accepted = summary.Accepted,
            CriticalFailure = summary.CriticalFailure,
            PromptTokens = promptTokens,
            CompletionTokens = completionTokens,
            TokenSource = tokenSource,
            EstimatedCostUsd = cost,
            DurationMs = durationMs,
            RetryCount = retryCount,
            RegressionCount = regressionCount,
            EvidenceJson = string.IsNullOrWhiteSpace(evidenceJson) ? "{}" : evidenceJson,
            CompletedAt = DateTimeOffset.UtcNow,
        };
        db.EvaluationRuns.Add(run);
        db.AgentExecutionEvents.Add(new AgentExecutionEvent
        {
            WorkspaceId = workspaceId,
            AgentKey = model.ModelId,
            TaskId = run.Id.ToString("D"),
            WorkflowKind = "Evaluation",
            EventType = summary.Accepted ? "Eval.Accepted" : "Eval.Rejected",
            Summary = $"Evaluated {model.ModelId} on {scenario.Code} ({skillMode}): score={summary.WeightedScore}, accepted={summary.Accepted}",
            DurationMs = durationMs,
        });
        await db.SaveChangesAsync(ct);
        return run;
    }
}
