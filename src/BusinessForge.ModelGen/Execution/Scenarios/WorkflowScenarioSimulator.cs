using System.Text.Json;

internal sealed record WorkflowScenario(
    string Id,
    string IrDigest,
    string WorkflowId,
    string FeatureId,
    string GivenState,
    JsonElement Input,
    WorkflowScenarioOutcome Expected,
    IReadOnlyList<WorkflowGuardFixture> Fixtures);

internal sealed record WorkflowGuardFixture(string FeatureId, string Version, bool Allowed);
internal sealed record WorkflowScenarioOutcome(string State, string? ErrorCode);
internal sealed record WorkflowScenarioStep(string Id, bool Allowed, string State, string? ErrorCode);
internal sealed record WorkflowScenarioResult(
    string CaseId,
    string Status,
    WorkflowScenarioOutcome Expected,
    WorkflowScenarioOutcome? Actual,
    string? Reason,
    IReadOnlyList<WorkflowScenarioStep> Trace)
{
    public string Mode => "fixture-only-workflow-preview";
}

/// <summary>Evaluates one typed workflow transition against immutable in-memory inputs. No runtime actions are invoked.</summary>
internal static class WorkflowScenarioSimulator
{
    internal static WorkflowScenarioResult Run(WorkflowScenario scenario, BusinessIrSnapshot snapshot)
    {
        var trace = new List<WorkflowScenarioStep>();
        WorkflowScenarioResult Unsupported(string reason) =>
            new(scenario.Id, "unsupported", scenario.Expected, null, reason, trace.ToArray());

        WorkflowScenarioResult Observe(string id, string state, string? error)
        {
            trace.Add(new(id, error is null, state, error));
            var actual = new WorkflowScenarioOutcome(state, error);
            return new(scenario.Id, actual == scenario.Expected ? "passed" : "failed",
                scenario.Expected, actual, null, trace.ToArray());
        }

        if (scenario.IrDigest != snapshot.Digest)
            return Unsupported("IR_REVISION_MISMATCH");

        var workflow = snapshot.Ir.Workflows.SingleOrDefault(item => item.Id == scenario.WorkflowId);
        var feature = snapshot.Ir.Features.SingleOrDefault(item => item.Id == scenario.FeatureId);
        if (workflow is null || feature?.EntityId is null || feature.EntityId != workflow.EntityId)
            return Unsupported("UNKNOWN_WORKFLOW_OR_FEATURE");
        if (!workflow.States.Any(item => item.Id == scenario.GivenState) ||
            !workflow.States.Any(item => item.Id == scenario.Expected.State))
            return Unsupported("UNKNOWN_SCENARIO_STATE");
        if (!HasTypedInput(feature.Input, scenario.Input))
            return Unsupported("INVALID_OR_UNSUPPORTED_FEATURE_INPUT");

        var allowed = WorkflowBinder.AllowedTransitions(workflow, scenario.GivenState);
        if (allowed.ErrorCode is { } terminalCode)
            return scenario.Fixtures.Count == 0
                ? Observe(workflow.Id, scenario.GivenState, terminalCode)
                : Unsupported("UNUSED_GUARD_FIXTURE");

        var transition = allowed.Transitions.SingleOrDefault(item => item.TriggerId == feature.Id);
        if (transition is null)
        {
            // Custom commands may define behavior outside the declared workflow. Do not simulate them.
            if (!workflow.Transitions.Any(item => item.TriggerId == feature.Id))
                return Unsupported("UNMODELED_FEATURE_EXECUTION");
            return scenario.Fixtures.Count == 0
                ? Observe(workflow.Id, scenario.GivenState, "WORKFLOW_TRANSITION_INVALID")
                : Unsupported("UNUSED_GUARD_FIXTURE");
        }

        var fixtures = new Dictionary<string, WorkflowGuardFixture>(StringComparer.Ordinal);
        foreach (var fixture in scenario.Fixtures)
        {
            if (!transition.GuardIds.Contains(fixture.FeatureId, StringComparer.Ordinal))
                return Unsupported($"UNUSED_GUARD_FIXTURE:{fixture.FeatureId}");
            if (!fixtures.TryAdd(fixture.FeatureId, fixture))
                return Unsupported($"DUPLICATE_GUARD_FIXTURE:{fixture.FeatureId}");
        }

        // Validate the complete fixture set before evaluating any guard, even if an earlier guard would reject.
        foreach (var guardId in transition.GuardIds)
        {
            if (!fixtures.TryGetValue(guardId, out var fixture))
                return Unsupported($"MISSING_GUARD_FIXTURE:{guardId}");
            var guard = snapshot.Ir.Features.Single(item => item.Id == guardId);
            if (fixture.Version != guard.Version)
                return Unsupported($"GUARD_FIXTURE_VERSION_MISMATCH:{guardId}");
        }
        foreach (var guardId in transition.GuardIds)
        {
            var passes = fixtures[guardId].Allowed;
            var error = passes ? null : transition.ErrorCode ?? "WORKFLOW_GUARD_REJECTED";
            trace.Add(new(guardId, passes, scenario.GivenState, error));
            if (!passes)
                return Observe(transition.Id, scenario.GivenState, error);
        }
        return Observe(transition.Id, transition.ToStateId, null);
    }

    private static bool HasTypedInput(IReadOnlyList<FeatureParameter> parameters, JsonElement input)
    {
        if (input.ValueKind != JsonValueKind.Object)
            return false;
        var supplied = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in input.EnumerateObject())
            if (!supplied.TryAdd(property.Name, property.Value) || !parameters.Any(item => item.Id == property.Name))
                return false;

        foreach (var parameter in parameters)
        {
            if (!supplied.TryGetValue(parameter.Id, out var value))
            {
                if (parameter.Required)
                    return false;
                continue;
            }
            if (parameter.Collection)
            {
                if (value.ValueKind != JsonValueKind.Array ||
                    !value.EnumerateArray().All(item => Matches(parameter.TypeRef, item)))
                    return false;
            }
            else if (!Matches(parameter.TypeRef, value))
                return false;
        }
        return true;
    }

    private static bool Matches(string type, JsonElement value) => type switch
    {
        "bool" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "int" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _),
        "long" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        "decimal" => value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out _),
        "uuid" => value.ValueKind == JsonValueKind.String && value.TryGetGuid(out _),
        "string" => value.ValueKind == JsonValueKind.String,
        _ => false
    };
}
