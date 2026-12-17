using System.Text.Json;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.ControlApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace BusinessForge.ControlApi.Endpoints;

internal static class AgentEvaluationEndpoints
{
    internal sealed record RegisterModelRequest(string ModelId, string Provider, string DisplayName, string Tier, decimal InputCostPer1K, decimal OutputCostPer1K, int MaxContextTokens);
    internal sealed record CreateScenarioRequest(string Code, string Title, string Description, string InputRequirement, string ApprovedSpecRef, IReadOnlyList<string>? ExpectedChecks);
    internal sealed record ExecuteEvaluationRunRequest(
        Guid ScenarioId,
        string ModelId,
        string SkillMode,
        IReadOnlyList<string>? LoadedSkills,
        string WorktreeId,
        EvaluationDimensionScores Scores,
        bool ExplicitCriticalFailure,
        int PromptTokens,
        int CompletionTokens,
        string TokenSource,
        long DurationMs,
        int RetryCount,
        int RegressionCount,
        string? EvidenceJson);
    internal sealed record ExecuteLiveRunRequest(
        Guid ScenarioId,
        string ModelId,
        string SkillMode,
        IReadOnlyList<string>? LoadedSkills,
        string WorktreeId,
        int MaxOutputTokens = 512);

    internal static void MapAgentEvaluationEndpoints(this WebApplication app)
    {
        app.MapGet("/api/evaluation/models", async (
            [FromServices] AgentEvaluationStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.ListModelsAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/evaluation/models", async (
            RegisterModelRequest req,
            [FromServices] AgentEvaluationStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.ModelId) || string.IsNullOrWhiteSpace(req.Provider))
                return Results.BadRequest(new { error = "ModelId and Provider are required." });
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var created = await store.RegisterModelAsync(new EvaluationModelEntry
            {
                WorkspaceId = ws,
                ModelId = req.ModelId.Trim(),
                Provider = req.Provider.Trim(),
                DisplayName = string.IsNullOrWhiteSpace(req.DisplayName) ? req.ModelId.Trim() : req.DisplayName.Trim(),
                Tier = string.IsNullOrWhiteSpace(req.Tier) ? "Standard" : req.Tier.Trim(),
                InputCostPer1K = req.InputCostPer1K,
                OutputCostPer1K = req.OutputCostPer1K,
                MaxContextTokens = req.MaxContextTokens > 0 ? req.MaxContextTokens : 128000,
            }, ct);
            if (created is null) return Results.Conflict(new { error = "Model already registered." });
            return Results.Created($"/api/evaluation/models/{created.Id:D}", created);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/evaluation/scenarios", async (
            [FromServices] AgentEvaluationStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.ListScenariosAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/evaluation/scenarios", async (
            CreateScenarioRequest req,
            [FromServices] AgentEvaluationStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Title))
                return Results.BadRequest(new { error = "Code and Title are required." });
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var scenario = await store.CreateScenarioAsync(new BenchmarkScenario
            {
                WorkspaceId = ws,
                Code = req.Code.Trim(),
                Title = req.Title.Trim(),
                Description = req.Description?.Trim() ?? "",
                InputRequirement = req.InputRequirement?.Trim() ?? "",
                ApprovedSpecRef = req.ApprovedSpecRef?.Trim() ?? "",
                ExpectedChecksJson = JsonSerializer.Serialize(req.ExpectedChecks ?? []),
            }, ct);
            return Results.Created($"/api/evaluation/scenarios/{scenario.Id:D}", scenario);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/evaluation/runs", async (
            [FromServices] AgentEvaluationStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            return Results.Ok(await store.ListRunsAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/evaluation/runs", async (
            ExecuteEvaluationRunRequest req,
            [FromServices] AgentEvaluationStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var scenario = await store.GetScenarioAsync(ws, req.ScenarioId, ct);
            if (scenario is null) return Results.NotFound(new { error = "Benchmark scenario not found." });
            var model = await store.GetModelAsync(ws, req.ModelId, ct);
            if (model is null) return Results.NotFound(new { error = "Evaluation model not registered." });
            if (req.SkillMode is not ("None" or "SingleRelevant" or "MultipleRelevant"))
                return Results.BadRequest(new { error = "SkillMode must be None, SingleRelevant, or MultipleRelevant." });
            if (req.TokenSource is not ("ProviderReported" or "Estimated"))
                return Results.BadRequest(new { error = "TokenSource must be ProviderReported or Estimated." });
            if (string.IsNullOrWhiteSpace(req.WorktreeId))
                return Results.BadRequest(new { error = "Isolated WorktreeId is required for fair benchmarking." });

            var run = await store.RecordRunAsync(
                ws, scenario, model, req.SkillMode, req.LoadedSkills, req.WorktreeId,
                req.Scores, req.ExplicitCriticalFailure, req.PromptTokens, req.CompletionTokens,
                req.TokenSource, req.DurationMs, req.RetryCount, req.RegressionCount, req.EvidenceJson, ct);
            return Results.Created($"/api/evaluation/runs/{run.Id:D}", run);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapPost("/api/evaluation/runs/execute-live", async (
            ExecuteLiveRunRequest req,
            [FromServices] AgentEvaluationStore store,
            [FromServices] LiveBenchmarkRunner runner,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var scenario = await store.GetScenarioAsync(ws, req.ScenarioId, ct);
            if (scenario is null) return Results.NotFound(new { error = "Benchmark scenario not found." });
            var model = await store.GetModelAsync(ws, req.ModelId, ct);
            if (model is null) return Results.NotFound(new { error = "Evaluation model not registered." });
            if (req.SkillMode is not ("None" or "SingleRelevant" or "MultipleRelevant"))
                return Results.BadRequest(new { error = "SkillMode must be None, SingleRelevant, or MultipleRelevant." });
            if (string.IsNullOrWhiteSpace(req.WorktreeId))
                return Results.BadRequest(new { error = "Isolated WorktreeId is required for fair benchmarking." });

            var (completion, scores, evidenceJson) = await runner.ExecuteAsync(
                scenario, model, req.SkillMode, req.LoadedSkills, req.MaxOutputTokens, ct);
            if (!completion.Succeeded || scores is null)
            {
                var statusCode = completion.ErrorCode == "MissingCredentials" ? 422 : 503;
                return Results.Json(new
                {
                    code = completion.ErrorCode ?? "ProviderUnavailable",
                    error = completion.ErrorMessage ?? "Live LLM execution failed.",
                    provider = model.Provider,
                    modelId = model.ModelId,
                }, statusCode: statusCode);
            }

            var run = await store.RecordRunAsync(
                ws, scenario, model, req.SkillMode, req.LoadedSkills, req.WorktreeId,
                scores, explicitCriticalFailure: false, completion.PromptTokens, completion.CompletionTokens,
                completion.TokenSource, completion.DurationMs, retryCount: 0, regressionCount: 0, evidenceJson, ct);
            return Results.Created($"/api/evaluation/runs/{run.Id:D}", run);
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/evaluation/comparison", async (
            [FromServices] AgentEvaluationStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var runs = await store.ListRunsAsync(ws, ct);
            var grouped = runs.GroupBy(r => r.ModelId).Select(g =>
            {
                var acceptedRuns = g.Where(r => r.Accepted).ToList();
                var totalTokens = g.Sum(r => r.PromptTokens + r.CompletionTokens);
                var totalCost = g.Sum(r => r.EstimatedCostUsd);
                return new
                {
                    modelId = g.Key,
                    totalRuns = g.Count(),
                    acceptedRuns = acceptedRuns.Count,
                    passRate = g.Count() == 0 ? 0.0 : Math.Round((double)acceptedRuns.Count / g.Count() * 100.0, 2),
                    avgWeightedScore = Math.Round(g.Average(r => r.WeightedScore), 2),
                    tokensPerAcceptedTask = acceptedRuns.Count == 0 ? 0 : (int)Math.Round(acceptedRuns.Average(r => r.PromptTokens + r.CompletionTokens)),
                    costPerAcceptedTaskUsd = acceptedRuns.Count == 0 ? 0m : Math.Round(acceptedRuns.Average(r => r.EstimatedCostUsd), 6),
                    totalTokens,
                    totalCostUsd = Math.Round(totalCost, 6),
                    avgDurationMs = Math.Round(g.Average(r => r.DurationMs), 1),
                    retryRate = Math.Round(g.Average(r => r.RetryCount), 2),
                    regressionRate = Math.Round(g.Average(r => r.RegressionCount), 2),
                    criticalFailures = g.Count(r => r.CriticalFailure),
                };
            }).OrderByDescending(x => x.avgWeightedScore).ToList();
            return Results.Ok(grouped);
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapGet("/api/evaluation/skills", async (
            [FromServices] AgentEvaluationStore store,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var runs = await store.ListRunsAsync(ws, ct);
            var bySkillMode = runs.GroupBy(r => r.SkillMode).Select(g => new
            {
                skillMode = g.Key,
                runCount = g.Count(),
                passRate = Math.Round((double)g.Count(r => r.Accepted) / g.Count() * 100.0, 2),
                avgWeightedScore = Math.Round(g.Average(r => r.WeightedScore), 2),
                avgTokens = (int)Math.Round(g.Average(r => r.PromptTokens + r.CompletionTokens)),
                avgDurationMs = Math.Round(g.Average(r => r.DurationMs), 1),
            }).ToList();
            return Results.Ok(bySkillMode);
        }).RequireAuthorization(PolicyClaims.RequireViewer);
    }
}
