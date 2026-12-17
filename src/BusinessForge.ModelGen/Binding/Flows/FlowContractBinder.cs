using System.Text.Json;
using BusinessForge.ModelGen.Execution.Contracts;
using BusinessForge.ModelGen.Execution.Graph;

internal static class FlowContractBinder
{
    internal static IReadOnlyList<BusinessFlow>? Bind(JsonElement manifest, FeatureMethodRegistry registry)
    {
        if (!manifest.TryGetProperty("businessFlows", out var source) || source.GetArrayLength() == 0)
            return null;
        IExecutionGraphValidator validator = new ExecutionGraphValidator(registry);
        var result = new List<BusinessFlow>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var definition in source.EnumerateArray())
        {
            var id = Read(definition, "id");
            if (!ids.Add(id)) throw Error(id, "Duplicate Flow id.");
            var version = Read(definition, "version");
            var usesLegacy = definition.TryGetProperty("legacyFeature", out var sourceFeature);
            if (usesLegacy && version != "1.0") throw Error(id, "Legacy preview requires Flow 1.0.");
            var normalized = usesLegacy
                ? LegacyFlowNormalizer.Normalize(manifest, definition, sourceFeature, id, version, registry) : null;
            var inputs = normalized?.Inputs.ToArray() ?? definition.GetProperty("inputs").EnumerateArray()
                .Select(item => new FlowInput(Read(item, "id"), Read(item, "type")))
                .OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
            var inputIndex = Unique(inputs, item => item.Id, id, "input");
            var nodes = normalized?.Nodes.ToArray() ?? definition.GetProperty("nodes").EnumerateArray().Select(item =>
            {
                var nodeId = Read(item, "id");
                var op = Read(item, "operator");
                var input = Optional(item, "input");
                var inputNode = Optional(item, "inputNode");
                var hasCallable = item.TryGetProperty("callable", out var call);
                FlowCallable? target = null;
                if (op is "if" or "switch" or "while" or "doWhile")
                {
                    var required = op == "switch" ? "string" : "bool";
                    if (input is null || (inputNode is null &&
                        (!inputIndex.TryGetValue(input, out var selector) || selector.Type != required)))
                        throw Error(id, $"Node {nodeId} needs a {required} Flow input.");
                }
                else if (input is not null || inputNode is not null)
                    throw Error(id, $"Node {nodeId} does not accept an input selector.");
                if (op is "executeFeature" or "executeMethod")
                {
                    if (!hasCallable) throw Error(id, $"Node {nodeId} needs an exact callable id/version.");
                    var key = Read(call, "id");
                    var version = Read(call, "version");
                    var kind = op == "executeFeature" ? "feature" : "method";
                    var descriptor = registry.Descriptors.SingleOrDefault(d => d.Id == key && d.Version == version && d.Kind == kind)
                        ?? throw Error(id, $"Unknown {kind} callable {key}@{version} for node {nodeId}.");
                    target = new(key, version, kind, descriptor.Input, descriptor.Output);
                }
                else if (hasCallable)
                    throw Error(id, $"Node {nodeId} does not accept a callable.");
                FlowBinding[]? bindings = null;
                if (item.TryGetProperty("bindings", out var rawBindings))
                {
                    if (target is null) throw Error(id, $"Node {nodeId} does not accept callable bindings.");
                    bindings = rawBindings.EnumerateArray().Select(binding =>
                        new FlowBinding(Read(binding, "input"), Read(binding, "port"), Optional(binding, "node")))
                        .OrderBy(binding => binding.Input, StringComparer.Ordinal).ToArray();
                    var bindingIndex = Unique(bindings, binding => binding.Input, id, $"binding at {nodeId}");
                    if (bindingIndex.Keys.Any(key => !target.Input.Any(port => port.Id == key)) ||
                        target.Input.Any(port => port.Required && !bindingIndex.ContainsKey(port.Id)))
                        throw Error(id, $"Node {nodeId} has unknown bindings or missing required callable inputs.");
                }
                return new FlowNode(nodeId, op, input, target, bindings, inputNode, JoinNodeId: Optional(item, "join"));
            }).OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
            var edges = normalized?.Edges.ToArray() ?? definition.GetProperty("edges").EnumerateArray()
                .Select(item => new FlowEdge(Read(item, "id"), Read(item, "from"), Read(item, "to"),
                    Read(item, "branch"), Optional(item, "value")))
                .OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
            var flow = new BusinessFlow(id, version, inputs, nodes, edges, normalized?.LegacySource);
            var checkedGraph = validator.Validate(flow);
            if (checkedGraph.Graph is null)
                throw Error(id, checkedGraph.Diagnostics[0].Detail ?? checkedGraph.Diagnostics[0].Code);
            result.Add(flow);
        }
        return result.OrderBy(flow => flow.Id, StringComparer.Ordinal).ToArray();
    }

    private static Dictionary<string, T> Unique<T>(IEnumerable<T> items, Func<T, string> key, string id, string kind)
    {
        var index = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var item in items)
            if (!index.TryAdd(key(item), item)) throw Error(id, $"Duplicate {kind} id: {key(item)}");
        return index;
    }

    private static string Read(JsonElement item, string key) => item.GetProperty(key).GetString()!;
    private static string? Optional(JsonElement item, string key) =>
        item.TryGetProperty(key, out var property) ? property.GetString() : null;
    private static InvalidOperationException Error(string id, string message) => new($"Flow {id}: {message}");
}
