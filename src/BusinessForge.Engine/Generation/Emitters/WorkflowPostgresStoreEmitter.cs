using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Attaches generated workflow state storage to the planned EF DbContext source.
/// Replaces scripts/workflow_postgres_store_emitter.py.
/// </summary>
public static class WorkflowPostgresStoreEmitter
{
    public static string AppendWorkflowStores(JsonObject efPreview, string repoRoot)
    {
        var source = efPreview["source"]!.GetValue<string>();
        var shapes = (efPreview["workflowStores"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        if (shapes.Count == 0)
            return source;

        var projectId = efPreview["projectId"]!.GetValue<string>();
        var prefix = char.ToUpperInvariant(projectId[0]) + projectId[1..];
        var template = File.ReadAllText(Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/backend/WorkflowPostgresStore.cs.txt"));

        var idx = source.IndexOf("#nullable enable\n", StringComparison.Ordinal);
        if (idx >= 0)
        {
            source = source.Remove(idx, "#nullable enable\n".Length)
                .Insert(idx, "#nullable enable\nusing System;\nusing System.Collections.Generic;\nusing System.Threading;\nusing System.Threading.Tasks;\n");
        }

        var stores = new List<string>();
        foreach (var shape in shapes)
        {
            var name = RuntimeTypes.Pascal(shape["name"]!.GetValue<string>());
            var workflow = "App.Domain.Workflows." + name;
            var state = RuntimeTypes.Identifier(shape["state"]!.GetValue<string>());
            var guarded = shape["guarded"]?.GetValue<bool>() == true;
            var guardParameter = guarded
                ? $",\n    IReadOnlyDictionary<string, App.Domain.Workflows.I{name}Guard> guards"
                : "";
            var evaluate = guarded
                ? $"await {workflow}.TryFireAsync(before, trigger, guards, ct)"
                : $"{workflow}.TryFire(before, trigger)";

            var vars = new Dictionary<string, string>
            {
                ["name"] = name,
                ["prefix"] = prefix,
                ["status"] = prefix + RuntimeTypes.Identifier(shape["statusType"]!.GetValue<string>()),
                ["context"] = prefix + "DbContext",
                ["entity"] = prefix + RuntimeTypes.Identifier(shape["entity"]!.GetValue<string>()),
                ["key"] = RuntimeTypes.Identifier(shape["key"]!.GetValue<string>()),
                ["state"] = state,
                ["guard_parameter"] = guardParameter,
                ["evaluate"] = evaluate,
                ["version_literal"] = RuntimeTypes.Literal(shape["versionProperty"]!.GetValue<string>()),
                ["workflow_literal"] = RuntimeTypes.Literal(shape["workflowId"]!.GetValue<string>())
            };

            var rendered = template;
            foreach (var (k, v) in vars)
                rendered = rendered.Replace("${" + k + "}", v, StringComparison.Ordinal).Replace("$" + k, v, StringComparison.Ordinal);
            stores.Add(rendered);
        }

        return source + string.Concat(stores);
    }
}
