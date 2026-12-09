using System.Text.Json;

internal sealed record InspectionNode(string Id, string Kind, string Label, string StableId);
internal sealed record InspectionEdge(string From, string To, string Kind, string Evidence);
internal sealed record ScenarioPreview(string RuleId, int? ExampleIndex, JsonElement? Given,
    bool? ExpectedValid, bool? ActualValid, string Status, string? Reason);
internal sealed record BusinessInspectionPreview(string ProjectId, string RevisionDigest, bool Partial,
    IReadOnlyList<InspectionNode> Nodes, IReadOnlyList<InspectionEdge> Edges,
    IReadOnlyList<ScenarioPreview> Scenarios);

/// <summary>Declared business graph and limited offline example checks, not runtime traces or compiled-code indexes.</summary>
internal static class BusinessInspectionEmitter
{
    internal static BusinessInspectionPreview Emit(BusinessIrSnapshot snapshot)
    {
        var ir = snapshot.Ir;
        var nodes = new List<InspectionNode>();
        var edges = new List<InspectionEdge>();
        string Node(string kind, string id, string label)
        {
            var key = $"{ir.ProjectId}:{kind}:{Uri.EscapeDataString(id)}";
            nodes.Add(new InspectionNode(key, kind, label, id));
            return key;
        }
        void Edge(string from, string to, string kind) => edges.Add(new InspectionEdge(from, to, kind, "declared"));

        var types = ir.Types.ToDictionary(t => t.Name, t => Node("type", t.Id, t.Name), StringComparer.Ordinal);
        var entities = ir.Entities.ToDictionary(e => e.Name, e => Node("entity", e.StableId, e.Name), StringComparer.Ordinal);
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entity in ir.Entities)
        {
            foreach (var field in entity.Fields)
            {
                var id = Node("field", field.StableId, field.Name);
                fields.Add(field.StableId, id);
                Edge(entities[entity.Name], id, "field");
                if (types.TryGetValue(field.Type, out var type))
                    Edge(id, type, "type");
            }
        }
        foreach (var relation in ir.Relationships)
        {
            var id = Node("relationship", relation.StableId, relation.Name);
            Edge(entities[relation.From], id, relation.Cardinality);
            Edge(id, entities[relation.To], "target");
        }
        var features = ir.Features.ToDictionary(f => f.Id, f => Node("feature", f.Id, f.Name), StringComparer.Ordinal);
        foreach (var feature in ir.Features)
        {
            var id = features[feature.Id];
            if (feature.EntityId is not null)
                Edge(id, entities[feature.EntityId], "entity");
            string? previousStep = null;
            for (var i = 0; i < feature.Steps.Count; i++)
            {
                var step = Node("step", $"{feature.Id}:{i}", feature.Steps[i]);
                Edge(id, step, "step");
                if (previousStep is not null)
                    Edge(previousStep, step, "next");
                previousStep = step;
            }
        }
        foreach (var rule in ir.Rules)
        {
            var id = Node("rule", rule.Id, rule.Message);
            Edge(entities[rule.EntityId], id, "validation");
            if (rule.FeatureId is not null)
                Edge(features[rule.FeatureId], id, "validation");
            if (rule.FieldId is not null && fields.TryGetValue(rule.FieldId, out var field))
                Edge(id, field, "field");
        }
        foreach (var workflow in ir.Workflows)
        {
            var id = Node("workflow", workflow.Id, workflow.Name);
            Edge(id, entities[workflow.EntityId], "entity");
            var states = workflow.States.ToDictionary(s => s.Id,
                s => Node("state", $"{Uri.EscapeDataString(workflow.Id)}:{Uri.EscapeDataString(s.Id)}", s.Id),
                StringComparer.Ordinal);
            foreach (var state in states.Values)
                Edge(id, state, "state");
            foreach (var transition in workflow.Transitions)
            {
                var step = Node("transition",
                    $"{Uri.EscapeDataString(workflow.Id)}:{Uri.EscapeDataString(transition.Id)}", transition.TriggerName);
                Edge(states[transition.FromStateId], step, "transition");
                Edge(step, states[transition.ToStateId], "target");
                Edge(step, features[transition.TriggerId], "trigger");
                foreach (var guard in transition.GuardIds)
                    Edge(step, features[guard], "guard");
            }
        }
        foreach (var matrix in ir.Permissions)
        {
            var role = Node("role", matrix.RoleId, matrix.RoleId);
            foreach (var grant in matrix.Grants)
                Edge(role, features[grant.FeatureId], $"grant:{grant.Action}:{grant.ScopeKind}");
        }
        return new BusinessInspectionPreview(ir.ProjectId, snapshot.Digest, true,
            nodes.OrderBy(n => n.Id, StringComparer.Ordinal).ToArray(),
            edges.Distinct().OrderBy(e => e.From, StringComparer.Ordinal).ThenBy(e => e.To, StringComparer.Ordinal)
                .ThenBy(e => e.Kind, StringComparer.Ordinal).ToArray(),
            ir.Rules.SelectMany(SimulateExamples).ToArray());
    }

    private static IEnumerable<ScenarioPreview> SimulateExamples(RuleContract rule)
    {
        if (rule.Examples.Count == 0 && rule.RequiresFixture)
            yield return new ScenarioPreview(rule.Id, null, null, null, null, "Unsupported", "External fixture required");
        for (var index = 0; index < rule.Examples.Count; index++)
        {
            var example = rule.Examples[index];
            if (rule.RequiresFixture || rule.Kind is not ("minimum" or "maximum") ||
                rule.Operand is not JsonElement operand || operand.ValueKind != JsonValueKind.Number ||
                example.Given.ValueKind != JsonValueKind.Number ||
                !operand.TryGetDecimal(out var limit) || !example.Given.TryGetDecimal(out var value))
            {
                yield return new ScenarioPreview(rule.Id, index, example.Given, example.ExpectedValid, null,
                    "Unsupported", "Only numeric min/max examples without external dependencies are supported");
                continue;
            }
            var actual = rule.Kind == "minimum" ? value >= limit : value <= limit;
            yield return new ScenarioPreview(rule.Id, index, example.Given, example.ExpectedValid, actual,
                actual == example.ExpectedValid ? "Passed" : "Failed", null);
        }
    }
}
