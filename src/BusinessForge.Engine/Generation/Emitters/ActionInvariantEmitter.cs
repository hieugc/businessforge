using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Generates typed, fail-closed guards for explicitly scoped asynchronous rules.
/// Replaces scripts/action_invariant_emitter.py.
/// </summary>
public static class ActionInvariantEmitter
{
    public sealed record InvariantPolicyResult(
        List<JsonObject> InvariantRules,
        List<string> UnsupportedInvariantRuleIds,
        bool InvariantGateRequired);

    public static InvariantPolicyResult ActionInvariantPolicy(JsonObject ir, JsonObject feature, IReadOnlyList<JsonObject> properties)
    {
        var types = properties.ToDictionary(
            p => p["name"]!.GetValue<string>(),
            p => p["type"]!.GetValue<string>().TrimEnd('?'),
            StringComparer.Ordinal);

        var required = new List<JsonObject>();
        var unsupported = new List<string>();
        var featureId = feature["id"]!.GetValue<string>();

        var scoped = (ir["rules"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .Where(r => r["featureId"]?.GetValue<string>() == featureId)
            .OrderBy(r => r["id"]!.GetValue<string>(), StringComparer.Ordinal)
            .ToList();

        foreach (var rule in scoped)
        {
            var ruleId = rule["id"]!.GetValue<string>();
            var field = rule["fieldName"]?.GetValue<string>();
            var target = rule["validatorTarget"]?.GetValue<string>();
            var isAsync = rule["isAsync"]?.GetValue<bool>() == true;
            var fixtureId = rule["fixtureId"]?.GetValue<string>();
            var fieldType = rule["fieldType"]?.GetValue<string>() ?? "";

            if (string.IsNullOrEmpty(field) || target != "customAsync" || !isAsync || string.IsNullOrEmpty(fixtureId)
                || !types.TryGetValue(RuntimeTypes.Pascal(field), out var propType)
                || propType != RuntimeTypes.CSharpType(fieldType, ir))
            {
                unsupported.Add(ruleId);
                continue;
            }

            required.Add(new JsonObject
            {
                ["id"] = ruleId,
                ["field"] = field,
                ["code"] = rule["errorCode"]!.GetValue<string>(),
                ["message"] = rule["message"]!.GetValue<string>()
            });
        }

        var steps = (feature["steps"] as JsonArray)?.Select(s => s?.GetValue<string>()).ToList() ?? [];
        var gateRequired = scoped.Count > 0 || steps.Contains("validate", StringComparer.Ordinal);
        return new InvariantPolicyResult(required, unsupported, gateRequired);
    }

    public static List<string> EmitInvariantGate(IReadOnlyList<JsonObject> actions, string repoRoot)
    {
        var templatePath = Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/backend/BusinessActionInvariantGate.cs.txt");
        var lines = new List<string>
        {
            File.ReadAllText(templatePath).TrimEnd(),
            "",
            "internal static class BusinessActionPolicies",
            "{",
            "    public static BusinessActionPolicy Get(string featureId) => featureId switch",
            "    {"
        };

        foreach (var action in actions)
        {
            var rules = (action["invariantRules"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .Select(r => $"new({RuntimeTypes.Literal(r["id"]!.GetValue<string>())}, {RuntimeTypes.Literal(r["field"]!.GetValue<string>())}, {RuntimeTypes.Literal(r["code"]!.GetValue<string>())}, {RuntimeTypes.Literal(r["message"]!.GetValue<string>())})")
                .ToList();
            var unsupported = (action["unsupportedInvariantRuleIds"] as JsonArray ?? [])
                .Select(u => RuntimeTypes.Literal(u!.GetValue<string>()))
                .ToList();
            var required = action["invariantGateRequired"]?.GetValue<bool>() == true ? "true" : "false";
            var fid = RuntimeTypes.Literal(action["featureId"]!.GetValue<string>());
            lines.Add($"        {fid} => new({required}, [{string.Join(", ", rules)}], [{string.Join(", ", unsupported)}]),");
        }

        lines.Add("        _ => throw new InvalidOperationException($\"Unknown action policy: {featureId}.\"),");
        lines.Add("    };");
        lines.Add("}");
        lines.Add("");
        return lines;
    }
}
