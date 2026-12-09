using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Maps canonical Business IR workflows to Stateless without a second state machine.
/// Replaces scripts/stateless_workflow_emitter.py.
/// </summary>
public static class StatelessWorkflowEmitter
{
    public const string StatelessVersion = "5.21.0";

    public sealed record WorkflowEmissionResult(
        List<string> Sources,
        List<JsonObject> Workflows,
        List<JsonObject> Unsupported);

    public static WorkflowEmissionResult EmitWorkflowCode(JsonObject ir, string repoRoot)
    {
        var prefix = RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>());
        var templatePath = Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/backend/StatelessWorkflow.cs.txt");
        var guardTemplatePath = Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/backend/StatelessWorkflowGuards.cs.txt");
        var template = File.ReadAllText(templatePath);
        var guardTemplate = File.ReadAllText(guardTemplatePath);

        var sources = new List<string>();
        var workflows = new List<JsonObject>();
        var unsupported = new List<JsonObject>();
        var classNames = new HashSet<string>(StringComparer.Ordinal);

        var irWorkflows = (ir["workflows"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .OrderBy(w => w["id"]!.GetValue<string>(), StringComparer.Ordinal);

        foreach (var workflow in irWorkflows)
        {
            var workflowId = workflow["id"]!.GetValue<string>();
            var name = RuntimeTypes.Pascal(workflow["name"]!.GetValue<string>());
            if (!classNames.Add(name))
                throw new InvalidOperationException($"Duplicate workflow class name: {name}");

            var transitions = (workflow["transitions"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            var guarded = transitions.Any(t => t["guardIds"] is JsonArray g && g.Count > 0);
            if (guarded)
                unsupported.Add(new JsonObject { ["workflowId"] = workflowId, ["reason"] = "WORKFLOW_GUARD_REGISTRY_NOT_WIRED" });

            var status = prefix + RuntimeTypes.Identifier(workflow["statusType"]!.GetValue<string>());
            var states = (workflow["states"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .OrderBy(s => s["id"]!.GetValue<string>(), StringComparer.Ordinal)
                .ToList();
            var stateNames = states.Select(s => s["id"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
            var initial = workflow["initialStateId"]?.GetValue<string>();
            if (states.Count == 0 || initial is null || !stateNames.Contains(initial))
            {
                unsupported.Add(new JsonObject { ["workflowId"] = workflowId, ["reason"] = "INVALID_WORKFLOW_STATES" });
                continue;
            }

            var terminalChecks = states
                .Where(s => s["terminal"]?.GetValue<bool>() == true)
                .Select(s =>
                {
                    var sid = RuntimeTypes.Identifier(s["id"]!.GetValue<string>());
                    var errCode = s["terminalErrorCode"]?.GetValue<string>() ?? "WORKFLOW_TERMINAL";
                    return $"        if (currentState == {status}.{sid}) return new(false, currentState, {RuntimeTypes.Literal(errCode)});";
                })
                .ToList();

            var configuration = new List<string>();
            var guardPlans = new List<string>();
            foreach (var item in transitions.OrderBy(t => t["id"]!.GetValue<string>(), StringComparer.Ordinal))
            {
                var origin = item["fromStateId"]!.GetValue<string>();
                var destination = item["toStateId"]!.GetValue<string>();
                if (!stateNames.Contains(origin) || !stateNames.Contains(destination))
                    throw new InvalidOperationException($"Workflow transition references unknown state: {workflowId}");

                var trigger = RuntimeTypes.Literal(item["triggerId"]!.GetValue<string>());
                var guards = (item["guardIds"] as JsonArray)?.Select(g => g!.GetValue<string>()).ToList();
                string operation;
                if (guards is { Count: > 0 })
                {
                    var transitionLit = RuntimeTypes.Literal(item["id"]!.GetValue<string>());
                    var labelsLit = RuntimeTypes.Literal(string.Join(", ", guards));
                    var guardArgs = $"() => approvedTransition == {transitionLit}, {labelsLit}";
                    operation = origin == destination
                        ? $"PermitReentryIf({trigger}, {guardArgs})"
                        : $"PermitIf({trigger}, {status}.{RuntimeTypes.Identifier(destination)}, {guardArgs})";
                    var idsJoined = string.Join(", ", guards.Select(RuntimeTypes.Literal));
                    var rejection = RuntimeTypes.Literal(item["errorCode"]?.GetValue<string>() ?? "WORKFLOW_GUARD_REJECTED");
                    guardPlans.Add($"        ({status}.{RuntimeTypes.Identifier(origin)}, {trigger}) => new({transitionLit}, [{idsJoined}], {rejection}),");
                }
                else
                {
                    operation = origin == destination
                        ? $"PermitReentry({trigger})"
                        : $"Permit({trigger}, {status}.{RuntimeTypes.Identifier(destination)})";
                }
                configuration.Add($"        machine.Configure({status}.{RuntimeTypes.Identifier(origin)}).{operation};");
            }

            var terminalSource = string.Join("\n", terminalChecks);
            var guardInterface = guarded
                ? $"public interface I{name}Guard\n{{\n    ValueTask<bool> AllowsAsync({status} state, string triggerId, CancellationToken cancellationToken);\n}}\n"
                : "";
            var syncGuard = guarded
                ? "        if (RequiredGuards(currentState, triggerId) is not null)\n            return new(false, currentState, \"WORKFLOW_GUARD_REQUIRED\");"
                : "";
            var guardMethods = guarded
                ? Substitute(guardTemplate, new Dictionary<string, string>
                {
                    ["name"] = name,
                    ["status"] = status,
                    ["terminal_checks"] = terminalSource,
                    ["guard_plans"] = string.Join("\n", guardPlans)
                }).TrimEnd()
                : "";

            var stateConfigs = string.Join("\n", states.Select(s =>
                $"        machine.Configure({status}.{RuntimeTypes.Identifier(s["id"]!.GetValue<string>())});"));

            sources.Add(Substitute(template, new Dictionary<string, string>
            {
                ["name"] = name,
                ["status"] = status,
                ["initial"] = RuntimeTypes.Identifier(initial),
                ["terminal_checks"] = terminalSource,
                ["guard_interface"] = guardInterface,
                ["sync_guard"] = syncGuard,
                ["guard_methods"] = guardMethods,
                ["states"] = stateConfigs,
                ["transitions"] = string.Join("\n", configuration)
            }));

            workflows.Add(new JsonObject
            {
                ["id"] = workflowId,
                ["name"] = name,
                ["className"] = name,
                ["entityId"] = workflow["entityId"]!.GetValue<string>(),
                ["stateField"] = workflow["stateField"]!.GetValue<string>(),
                ["transitionCount"] = transitions.Count
            });
        }

        return new WorkflowEmissionResult(sources, workflows, unsupported);
    }

    private static string Substitute(string template, Dictionary<string, string> vars)
    {
        var result = template;
        foreach (var (key, val) in vars)
            result = result.Replace("${" + key + "}", val, StringComparison.Ordinal).Replace("$" + key, val, StringComparison.Ordinal);
        return result;
    }
}
