using System.Text.Json;
using BusinessForge.ModelGen.Execution.Contracts;

namespace BusinessForge.ModelGen.Compilation;

public sealed record ManifestScenario(
    string CaseId, string FeatureId, string Profile, string? WorkflowId, IReadOnlyList<string> RuleIds,
    JsonElement Given, JsonElement Input, JsonElement Expected, IReadOnlyList<string> FixtureRefs);
public sealed record ManifestScenarioStep(string RefId, JsonElement Expected, JsonElement? Actual, bool Passed, string? Reason);
public sealed record ManifestScenarioResult(string CaseId, string Status, IReadOnlyList<ManifestScenarioStep> Trace, string? Reason);

/// <summary>Adapts trusted saved revision bytes to the existing fixture-only simulator.</summary>
public static class ManifestScenarioPreview
{
    public static async Task<string?> ValidateAsync(
        string projectId, string manifest, ManifestScenario scenario, CancellationToken cancellationToken)
    {
        var analysis = await ManifestRevisionValidation.AnalyzeAsync(projectId, manifest, cancellationToken);
        return analysis.ExecutableSnapshot is { } snapshot
            ? CheckSelection(snapshot, scenario)
            : "CASE_REVISION_UNEXECUTABLE";
    }

    public static async Task<ManifestScenarioResult> RunAsync(
        string projectId, string manifest, string irDigest, ManifestScenario scenario,
        IReadOnlyDictionary<string, JsonElement> fixtures, CancellationToken cancellationToken)
    {
        ManifestScenarioResult Unsupported(string code) => new(scenario.CaseId, "unsupported", [], code);
        var analysis = await ManifestRevisionValidation.AnalyzeAsync(projectId, manifest, cancellationToken);
        if (analysis.ExecutableSnapshot is not { } snapshot || snapshot.Digest != irDigest)
            return Unsupported("CASE_IR_CHANGED");
        if (CheckSelection(snapshot, scenario) is { } validationError)
            return Unsupported(validationError);

        WorkflowScenario? workflow = null;
        if (scenario.WorkflowId is not null)
        {
            if (!scenario.FixtureRefs.ToHashSet(StringComparer.Ordinal).SetEquals(fixtures.Keys))
                return Unsupported("FIXTURE_REFERENCE_MISMATCH");
            var expected = scenario.Expected;
            expected.TryGetProperty("errorCode", out var error);
            var guards = new List<WorkflowGuardFixture>();
            foreach (var (id, fixture) in fixtures.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                if (fixture.ValueKind != JsonValueKind.Object || fixture.EnumerateObject().Count() != 2 ||
                    !fixture.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.String ||
                    !fixture.TryGetProperty("allowed", out var allowed) ||
                    allowed.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    return Unsupported("INVALID_GUARD_FIXTURE");
                guards.Add(new(id, version.GetString()!, allowed.GetBoolean()));
            }
            workflow = new(scenario.CaseId, irDigest, scenario.WorkflowId, scenario.FeatureId, scenario.Given.GetString()!,
                scenario.Input, new(expected.GetProperty("state").GetString()!, error.ValueKind == JsonValueKind.String ? error.GetString() : null), guards);
        }

        // Workflow fixtures have their own typed contract; rule fixtures use the stable reference map.
        cancellationToken.ThrowIfCancellationRequested();
        var ruleCase = new RuleAcceptanceCase(scenario.CaseId, scenario.FeatureId, irDigest, scenario.RuleIds,
            scenario.Given, scenario.Input, scenario.Expected, workflow is null ? scenario.FixtureRefs : [],
            scenario.Profile, workflow);
        IReadOnlyDictionary<string, JsonElement> rules = workflow is null ? fixtures : new Dictionary<string, JsonElement>();
        IRuleSimulator simulator = new RuleSimulator();
        var result = simulator.Run(ruleCase, snapshot, new RuleFixtureSet(rules));
        return new(result.CaseId, result.Status.ToString().ToLowerInvariant(),
            result.Trace.Select(item => new ManifestScenarioStep(item.RefId, item.Expected, item.Actual, item.Passed, item.Reason)).ToArray(),
            result.Diagnostics.FirstOrDefault()?.Code);
    }

    private static string? CheckSelection(BusinessIrSnapshot snapshot, ManifestScenario scenario)
    {
        if (scenario.Profile != "fixture-only" || scenario.RuleIds is not { Count: <= 256 } ||
            scenario.FixtureRefs is not { Count: <= 256 } || scenario.Input.ValueKind != JsonValueKind.Object ||
            scenario.Expected.ValueKind != JsonValueKind.Object)
            return "INVALID_CASE_SHAPE";
        var feature = snapshot.Ir.Features.SingleOrDefault(item => item.Id == scenario.FeatureId);
        if (feature?.EntityId is null)
            return "UNKNOWN_FEATURE";
        if (scenario.WorkflowId is { } workflowId)
        {
            var workflow = snapshot.Ir.Workflows.SingleOrDefault(item => item.Id == workflowId && item.EntityId == feature.EntityId);
            if (workflow is null || scenario.RuleIds.Count != 0 || scenario.Given.ValueKind != JsonValueKind.String ||
                !scenario.Expected.TryGetProperty("state", out var state) || state.ValueKind != JsonValueKind.String ||
                !scenario.Expected.TryGetProperty("errorCode", out var error) ||
                error.ValueKind is not (JsonValueKind.Null or JsonValueKind.String) ||
                scenario.Expected.EnumerateObject().Count() != 2 ||
                !workflow.States.Any(item => item.Id == scenario.Given.GetString()) ||
                !workflow.States.Any(item => item.Id == state.GetString()))
                return "INVALID_WORKFLOW_CASE";
            var guards = workflow.Transitions.Where(item => item.TriggerId == feature.Id)
                .SelectMany(item => item.GuardIds).ToHashSet(StringComparer.Ordinal);
            return scenario.FixtureRefs.All(guards.Contains) ? null : "UNKNOWN_WORKFLOW_GUARD";
        }
        if (scenario.Given.ValueKind != JsonValueKind.Object || scenario.RuleIds.Count == 0 ||
            scenario.Expected.EnumerateObject().Count() != scenario.RuleIds.Count)
            return "INVALID_RULE_CASE";
        var fixtureRefs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in scenario.RuleIds)
        {
            var rule = snapshot.Ir.Rules.SingleOrDefault(item => item.Id == id && item.EntityId == feature.EntityId &&
                (item.FeatureId is null || item.FeatureId == feature.Id));
            if (rule?.FieldId is null)
                return "UNKNOWN_OR_OUT_OF_SCOPE_RULE";
            if (!scenario.Input.TryGetProperty(rule.FieldId, out _) && !scenario.Given.TryGetProperty(rule.FieldId, out _))
                return "MISSING_RULE_FIELD";
            if (!scenario.Expected.TryGetProperty(id, out var expected) ||
                expected.ValueKind is not (JsonValueKind.Null or JsonValueKind.String))
                return "INVALID_RULE_EXPECTATION";
            if (rule.FixtureId is { } fixture)
                fixtureRefs.Add(fixture);
        }
        return fixtureRefs.SetEquals(scenario.FixtureRefs) ? null : "FIXTURE_REFERENCE_MISMATCH";
    }
}
