using System.Text.Json;

internal static class FlowContractBinder
{
    internal static IReadOnlyList<BusinessFlow>? Bind(JsonElement manifest, FeatureMethodRegistry registry)
    {
        if (!manifest.TryGetProperty("businessFlows", out var source) || source.GetArrayLength() == 0)
            return null;
        var result = new List<BusinessFlow>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var definition in source.EnumerateArray())
        {
            var id = Read(definition, "id");
            if (!ids.Add(id)) throw Error(id, "Duplicate Flow id.");
            var version = Read(definition, "version");
            var normalized = definition.TryGetProperty("legacyFeature", out var sourceFeature)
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
                if (op is "if" or "switch")
                {
                    var required = op == "if" ? "bool" : "string";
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
                return new FlowNode(nodeId, op, input, target, bindings, inputNode);
            }).OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
            var nodeIndex = Unique(nodes, item => item.Id, id, "node");
            var edges = normalized?.Edges.ToArray() ?? definition.GetProperty("edges").EnumerateArray()
                .Select(item => new FlowEdge(Read(item, "id"), Read(item, "from"), Read(item, "to"),
                    Read(item, "branch"), Optional(item, "value")))
                .OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
            Unique(edges, item => item.Id, id, "edge");
            foreach (var edge in edges)
            {
                if (!nodeIndex.ContainsKey(edge.From) || !nodeIndex.ContainsKey(edge.To))
                    throw Error(id, $"Edge {edge.Id} references a missing node.");
                if ((edge.Branch == "case") != (edge.Value is not null))
                    throw Error(id, $"Edge {edge.Id} needs a value only for branch case.");
            }
            var starts = nodes.Where(n => n.Operator == "start").ToArray();
            if (starts.Length != 1 || !nodes.Any(n => n.Operator == "end"))
                throw Error(id, "Exactly one Start and at least one End are required.");
            if (edges.Any(edge => edge.To == starts[0].Id))
                throw Error(id, "Start cannot have incoming edges.");
            var outgoing = edges.ToLookup(edge => edge.From, StringComparer.Ordinal);
            foreach (var node in nodes)
            {
                var routes = outgoing[node.Id].ToArray();
                var labels = routes.Select(e => e.Branch).OrderBy(value => value, StringComparer.Ordinal);
                var valid = node.Operator switch
                {
                    "end" => routes.Length == 0,
                    "if" => labels.SequenceEqual(new[] { "false", "true" }),
                    "switch" => routes.Count(e => e.Branch == "default") == 1 && routes.Length > 1 &&
                        routes.Count(e => e.Branch == "case") == routes.Length - 1 &&
                        routes.Where(e => e.Branch == "case").Select(e => e.Value).Distinct().Count() == routes.Length - 1,
                    _ => labels.SequenceEqual(new[] { "next" })
                };
                if (!valid) throw Error(id, $"Invalid outgoing branches for node {node.Id} ({node.Operator}).");
            }
            var active = new HashSet<string>(StringComparer.Ordinal);
            var path = new List<string>();
            var visited = new HashSet<string>(StringComparer.Ordinal);
            void Visit(string node)
            {
                if (active.Contains(node))
                    throw Error(id, $"Dependency cycle: {string.Join(" -> ", path.Skip(path.IndexOf(node)).Append(node))}.");
                if (!visited.Add(node)) return;
                active.Add(node);
                path.Add(node);
                foreach (var edge in outgoing[node]) Visit(edge.To);
                path.RemoveAt(path.Count - 1);
                active.Remove(node);
            }
            Visit(starts[0].Id);
            if (visited.Count != nodes.Length) throw Error(id, "Flow contains unreachable nodes.");
            ValidateBindings(id, starts[0].Id, nodes, nodeIndex, inputIndex, outgoing);
            result.Add(new(id, version, inputs, nodes, edges, normalized?.LegacySource));
        }
        return result.OrderBy(flow => flow.Id, StringComparer.Ordinal).ToArray();
    }

    private static void ValidateBindings(string id, string start, FlowNode[] nodes,
        Dictionary<string, FlowNode> nodeIndex, Dictionary<string, FlowInput> inputs,
        ILookup<string, FlowEdge> outgoing)
    {
        var bypass = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        bool Dominates(string producer, string consumer)
        {
            if (producer == consumer) return false;
            if (bypass.TryGetValue(producer, out var seen)) return !seen.Contains(consumer);
            seen = new(StringComparer.Ordinal);
            var pending = new Stack<string>();
            pending.Push(start);
            while (pending.TryPop(out var node))
            {
                if (node == producer || !seen.Add(node)) continue;
                foreach (var edge in outgoing[node]) pending.Push(edge.To);
            }
            bypass.Add(producer, seen);
            return !seen.Contains(consumer);
        }
        foreach (var node in nodes)
        {
            if (node.InputNode is { } producer)
            {
                var source = nodeIndex.GetValueOrDefault(producer)?.Callable?.Output
                    .SingleOrDefault(port => port.Id == node.Input);
                var required = node.Operator == "if" ? "bool" : "string";
                if (source is null || source.TypeRef != required || !source.Required || source.Collection ||
                    !Dominates(producer, node.Id))
                    throw Error(id, $"Node {node.Id} selector needs a required scalar {required} output on every path.");
            }
            foreach (var binding in node.Bindings ?? [])
            {
                var target = node.Callable!.Input.Single(port => port.Id == binding.Input);
                if (binding.Node is null)
                {
                    if (!inputs.TryGetValue(binding.Port, out var input) || input.Type != target.TypeRef || target.Collection)
                        throw Error(id, $"Node {node.Id} has incompatible Flow input binding for {target.Id}.");
                }
                else
                {
                    var source = nodeIndex.GetValueOrDefault(binding.Node)?.Callable?.Output
                        .SingleOrDefault(port => port.Id == binding.Port);
                    if (source is null || source.TypeRef != target.TypeRef || source.Collection != target.Collection ||
                        (target.Required && !source.Required) || !Dominates(binding.Node, node.Id))
                        throw Error(id, $"Node {node.Id} binding for {target.Id} needs a compatible output on every path.");
                }
            }
        }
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
