using System.Text.Json;
using BusinessForge.ModelGen.Execution.Contracts;

internal sealed class RuleSimulator : IRuleSimulator
{
    private static readonly JsonSerializerOptions CamelCase = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public RuleSimulationResult Run(RuleAcceptanceCase scenario, BusinessIrSnapshot snapshot, RuleFixtureSet fixtures)
    {
        RuleSimulationResult Unsupported(string code, string? refId = null) =>
            new(scenario.CaseId, RuleSimulationStatus.Unsupported, [],
                [new(code, refId ?? scenario.CaseId, null, null)]);

        if (scenario.IrDigest != snapshot.Digest)
            return Unsupported("IR_REVISION_MISMATCH");
        if (scenario.Profile != "fixture-only")
            return Unsupported("UNSUPPORTED_PROFILE");

        if (scenario.WorkflowPreview is { } preview)
        {
            if (scenario.RuleIds.Count != 0 || scenario.FixtureRefs.Count != 0 || fixtures.Values.Count != 0)
                return Unsupported("MIXED_WORKFLOW_RULE_CASE");
            if (preview.Id != scenario.CaseId || preview.FeatureId != scenario.FeatureId ||
                preview.IrDigest != scenario.IrDigest || !JsonElement.DeepEquals(preview.Input, scenario.Input) ||
                !JsonElement.DeepEquals(JsonSerializer.SerializeToElement(preview.GivenState), scenario.Given) ||
                !JsonElement.DeepEquals(JsonSerializer.SerializeToElement(preview.Expected, CamelCase), scenario.Expected))
                return Unsupported("WORKFLOW_CASE_MISMATCH");

            var workflow = WorkflowScenarioSimulator.Run(preview, snapshot);
            if (workflow.Actual is null)
                return Unsupported(workflow.Reason ?? "WORKFLOW_UNSUPPORTED", preview.WorkflowId);

            // The case asserts the final outcome only. Never invent expectations for individual guards.
            var passed = workflow.Status == "passed";
            var actual = JsonSerializer.SerializeToElement(workflow.Actual, CamelCase);
            return new(scenario.CaseId, passed ? RuleSimulationStatus.Passed : RuleSimulationStatus.Failed,
                [new(workflow.Trace[^1].Id, scenario.Expected, actual, passed, passed ? null : "OUTCOME_MISMATCH")], []);
        }

        var feature = snapshot.Ir.Features.SingleOrDefault(candidate => candidate.Id == scenario.FeatureId);
        if (feature?.EntityId is null)
            return Unsupported("UNKNOWN_FEATURE");
        if (!TryReadObject(scenario.Given, out var given) ||
            !TryReadObject(scenario.Input, out var input) ||
            !TryReadObject(scenario.Expected, out var expected) ||
            scenario.RuleIds.Count == 0 || scenario.RuleIds.Distinct(StringComparer.Ordinal).Count() != scenario.RuleIds.Count ||
            expected.Count != scenario.RuleIds.Count)
            return Unsupported("INVALID_RULE_CASE");
        var refs = scenario.FixtureRefs.ToHashSet(StringComparer.Ordinal);
        if (refs.Count != scenario.FixtureRefs.Count || !refs.SetEquals(fixtures.Values.Keys))
            return Unsupported("FIXTURE_REFERENCE_MISMATCH");

        // Explicitly selected field values only. Input overlays Given by stable field ID.
        var trace = new List<RuleSimulationStep>();
        var usedFixtures = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in scenario.RuleIds)
        {
            var rule = snapshot.Ir.Rules.SingleOrDefault(candidate => candidate.Id == id);
            if (rule?.FieldId is null || rule.EntityId != feature.EntityId ||
                (rule.FeatureId is not null && rule.FeatureId != feature.Id))
                return Unsupported("UNKNOWN_OR_OUT_OF_SCOPE_RULE", id);
            if (!expected.TryGetValue(id, out var expectation) ||
                expectation.ValueKind is not (JsonValueKind.Null or JsonValueKind.String) ||
                (expectation.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(expectation.GetString())))
                return Unsupported("INVALID_RULE_EXPECTATION", id);
            if (!input.TryGetValue(rule.FieldId, out var value) && !given.TryGetValue(rule.FieldId, out value))
                return Unsupported("MISSING_RULE_FIELD", rule.FieldId);

            bool valid;
            if (rule.Kind is "minimum" or "maximum")
            {
                if (rule.Operand is not { } operand || !TryNumber(rule.FieldType, value, out var number) ||
                    operand.ValueKind != JsonValueKind.Number || !operand.TryGetDecimal(out var bound))
                    return Unsupported("UNSUPPORTED_RULE_VALUE", id);
                valid = rule.Kind == "minimum" ? number >= bound : number <= bound;
            }
            else if (rule.Kind == "custom" && rule.FixtureId is { } fixtureRef)
            {
                if (!fixtures.Values.TryGetValue(fixtureRef, out var fixture))
                    return Unsupported("MISSING_RULE_FIXTURE", fixtureRef);
                if (!TryReadObject(fixture, out var fields) || fields.Count != 2 ||
                    !fields.TryGetValue("given", out var fixtureValue) || !JsonElement.DeepEquals(value, fixtureValue) ||
                    !fields.TryGetValue("valid", out var outcome) ||
                    outcome.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    return Unsupported("INVALID_RULE_FIXTURE", fixtureRef);
                valid = outcome.GetBoolean();
                usedFixtures.Add(fixtureRef);
            }
            else
                return Unsupported("UNSUPPORTED_RULE_KIND", id);

            var observed = JsonSerializer.SerializeToElement(valid ? null : rule.ErrorCode);
            var matched = JsonElement.DeepEquals(expectation, observed);
            trace.Add(new(id, expectation, observed, matched, matched ? null : "OUTCOME_MISMATCH"));
        }
        if (!refs.SetEquals(usedFixtures))
            return Unsupported("UNUSED_RULE_FIXTURE");
        return new(scenario.CaseId,
            trace.All(step => step.Passed) ? RuleSimulationStatus.Passed : RuleSimulationStatus.Failed, trace, []);
    }

    private static bool TryReadObject(JsonElement value, out Dictionary<string, JsonElement> properties)
    {
        properties = new(StringComparer.Ordinal);
        if (value.ValueKind != JsonValueKind.Object)
            return false;
        foreach (var property in value.EnumerateObject())
            if (!properties.TryAdd(property.Name, property.Value))
                return false;
        return true;
    }

    private static bool TryNumber(string? type, JsonElement value, out decimal number)
    {
        number = default;
        if (value.ValueKind != JsonValueKind.Number)
            return false;
        switch (type)
        {
            case "decimal":
                return value.TryGetDecimal(out number);
            case "long" when value.TryGetInt64(out var longValue):
                number = longValue;
                return true;
            case "int" when value.TryGetInt32(out var intValue):
                number = intValue;
                return true;
            case "short" when value.TryGetInt16(out var shortValue):
                number = shortValue;
                return true;
            case "byte" when value.TryGetByte(out var byteValue):
                number = byteValue;
                return true;
            default:
                return false; // Avoid approximating float/double or database/runtime-only rules.
        }
    }
}

internal sealed record RuleScenarioRequest(
    string Project, RuleAcceptanceCase Scenario, IReadOnlyDictionary<string, JsonElement> Fixtures);
