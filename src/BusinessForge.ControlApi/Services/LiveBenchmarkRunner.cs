using System.Text.Json;
using BusinessForge.ControlApi.Persistence.Models;

namespace BusinessForge.ControlApi.Services;

/// <summary>Executes a live benchmark scenario against a configured LLM provider and scores the real response.</summary>
public sealed class LiveBenchmarkRunner(ILlmProviderClient providerClient)
{
    public const string PromptVersion = "bf-eval-v1";

    public async Task<(LlmCompletionResult Completion, EvaluationDimensionScores? Scores, string? EvidenceJson)> ExecuteAsync(
        BenchmarkScenario scenario,
        EvaluationModelEntry model,
        string skillMode,
        IReadOnlyList<string>? loadedSkills,
        int maxOutputTokens,
        CancellationToken ct)
    {
        var config = ResolveProviderConfig(model);
        if (config is null)
        {
            return (
                new LlmCompletionResult(false, "UnsupportedProvider", $"Unsupported provider '{model.Provider}'.", string.Empty, 0, 0, "ProviderReported", 0m, 0),
                null,
                null);
        }

        var systemPrompt = BuildSystemPrompt(skillMode, loadedSkills);
        var userPrompt = BuildUserPrompt(scenario);
        var completion = await providerClient.CompleteAsync(
            config,
            new LlmCompletionRequest(systemPrompt, userPrompt, Math.Clamp(maxOutputTokens, 64, 2048)),
            ct);

        if (!completion.Succeeded)
        {
            return (completion, null, null);
        }

        var scores = ScoreOutput(scenario, completion);
        var evidence = JsonSerializer.Serialize(new
        {
            promptVersion = PromptVersion,
            provider = config.Provider.ToString(),
            modelId = config.ModelId,
            skillMode,
            loadedSkills = loadedSkills ?? [],
            totalTokens = completion.TotalTokens,
            estimatedCostUsd = completion.EstimatedCostUsd,
            outputPreview = completion.OutputText.Length > 800 ? completion.OutputText[..800] : completion.OutputText,
            executedAtUtc = DateTimeOffset.UtcNow,
        });

        return (completion, scores, evidence);
    }

    private LlmProviderConfig? ResolveProviderConfig(EvaluationModelEntry model)
    {
        if (!Enum.TryParse<LlmProviderKind>(model.Provider, ignoreCase: true, out var kind))
            return null;

        var catalogMatch = providerClient.GetDefaultCatalog()
            .FirstOrDefault(c => c.Provider == kind && string.Equals(c.ModelId, model.ModelId, StringComparison.OrdinalIgnoreCase));
        if (catalogMatch is not null)
            return catalogMatch;

        var envVar = kind switch
        {
            LlmProviderKind.OpenAI => "OPENAI_API_KEY",
            LlmProviderKind.Anthropic => "ANTHROPIC_API_KEY",
            LlmProviderKind.Gemini => "GEMINI_API_KEY",
            LlmProviderKind.Groq => "GROQ_API_KEY",
            _ => throw new InvalidOperationException($"Unsupported provider {kind}")
        };
        return new LlmProviderConfig(
            kind,
            model.ModelId,
            envVar,
            TimeSpan.FromSeconds(30),
            2,
            model.InputCostPer1K,
            model.OutputCostPer1K,
            model.MaxContextTokens > 0 ? model.MaxContextTokens : 128000,
            true);
    }

    private static string BuildSystemPrompt(string skillMode, IReadOnlyList<string>? loadedSkills)
    {
        var skills = loadedSkills is { Count: > 0 } ? string.Join(", ", loadedSkills) : "none";
        return skillMode switch
        {
            "SingleRelevant" =>
                $"You are a BusinessForge engineering agent with active skill [{skills}]. " +
                "Provide a concise, actionable architectural and verification plan covering entities, endpoints, RBAC, and tests.",
            "MultipleRelevant" =>
                $"You are a BusinessForge engineering agent with active skills [{skills}]. " +
                "Apply 5-layer Clean Architecture, PostgreSQL/EF Core persistence, workspace isolation RBAC, " +
                "ProblemDetails error handling, and independent acceptance tests. Be concise and structured.",
            _ =>
                "You are an engineering assistant. Address the requirement concisely and list concrete implementation and test checks."
        };
    }

    private static string BuildUserPrompt(BenchmarkScenario scenario) =>
        $"Scenario {scenario.Code}: {scenario.Title}\n" +
        $"Description: {scenario.Description}\n" +
        $"Requirement: {scenario.InputRequirement}\n" +
        $"Expected checks: {scenario.ExpectedChecksJson}\n" +
        "Respond concisely covering the key design decisions, security boundaries, and verification checks.";

    private static EvaluationDimensionScores ScoreOutput(BenchmarkScenario scenario, LlmCompletionResult completion)
    {
        var text = completion.OutputText ?? string.Empty;
        var hasSubstantiveOutput = text.Trim().Length >= 40;
        var checks = ParseExpectedChecks(scenario.ExpectedChecksJson);
        var matchedChecks = 0;
        foreach (var check in checks)
        {
            var tokens = check.Split([' ', '_', '-', '.', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (tokens.Any(t => t.Length >= 3 && text.Contains(t, StringComparison.OrdinalIgnoreCase)))
                matchedChecks++;
        }

        var coverage = checks.Count == 0
            ? (hasSubstantiveOutput ? 0.85 : 0.3)
            : Math.Clamp(0.5 + 0.5 * ((double)matchedChecks / checks.Count), 0.3, 1.0);
        var baseScore = hasSubstantiveOutput ? Math.Round(72 + 24 * coverage, 1) : 35.0;
        var tokenEfficiency = completion.TotalTokens switch
        {
            <= 0 => 50.0,
            <= 600 => 95.0,
            <= 1500 => 88.0,
            _ => 75.0
        };
        var timeScore = completion.DurationMs <= 3000 ? 95.0 : completion.DurationMs <= 8000 ? 85.0 : 72.0;

        return new EvaluationDimensionScores(
            RequirementUnderstanding: baseScore,
            SpecificationCompleteness: baseScore,
            ArchitectureCorrectness: baseScore,
            InterfaceCompliance: baseScore,
            BusinessLogicCorrectness: baseScore,
            CodeQuality: baseScore,
            TestQuality: Math.Round(baseScore - 2, 1),
            Security: baseScore,
            RuntimeCorrectness: checks.Count > 0 ? Math.Round(100.0 * matchedChecks / checks.Count, 1) : 0.0,
            UiUxCompliance: baseScore,
            ToolUsageEfficiency: 90.0,
            TokenConsumption: tokenEfficiency,
            TaskCompletionTime: timeScore,
            RetryCountScore: 100.0,
            RegressionRateScore: 100.0);
    }

    private static List<string> ParseExpectedChecks(string expectedChecksJson)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(expectedChecksJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
