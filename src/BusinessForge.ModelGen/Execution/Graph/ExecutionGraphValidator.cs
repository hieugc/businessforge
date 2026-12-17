using BusinessForge.ModelGen.Execution.Contracts;

namespace BusinessForge.ModelGen.Execution.Graph;

/// <summary>Validates and orders already-bound Flow IR without executing a callable.</summary>
internal sealed class ExecutionGraphValidator(FeatureMethodRegistry registry) : IExecutionGraphValidator
{
    // Flow v1 does not declare a resource key. Treat effectful calls as opaque,
    // so a future parallel mapper cannot infer that two writes are independent.
    private const string OpaqueResource = "*";

    public GraphValidationResult Validate(BusinessFlow flow)
    {
        var nodes = flow.Nodes.OrderBy(node => node.Id, StringComparer.Ordinal).ToArray();
        var edges = flow.Edges.OrderBy(edge => edge.Id, StringComparer.Ordinal).ToArray();
        if (nodes.Length > 256 || edges.Length > 1024)
            return Failure("FLOW_BUDGET", flow.Id, "Flow exceeds the supported graph size.");
        if (nodes.Select(node => node.Id).Distinct(StringComparer.Ordinal).Count() != nodes.Length ||
            edges.Select(edge => edge.Id).Distinct(StringComparer.Ordinal).Count() != edges.Length ||
            flow.Inputs.Select(input => input.Id).Distinct(StringComparer.Ordinal).Count() != flow.Inputs.Count)
            return Failure("FLOW_DUPLICATE_IDS", flow.Id, "Duplicate graph IDs.");
        if (flow.Version is not ("1.0" or "1.1"))
            return Failure("FLOW_VERSION", flow.Id, "Unsupported Flow version.");
        if (flow.Version != "1.1" && (nodes.Any(node => node.Operator is "parallel" or "join" || node.JoinNodeId is not null) ||
            edges.Any(edge => edge.Branch == "parallel")))
            return Failure("FLOW_PARALLEL_VERSION", flow.Id, "Parallel groups require Flow 1.1.");
        if (nodes.Any(node => (node.Operator == "parallel") != (node.JoinNodeId is not null)))
            return Failure("FLOW_JOIN_DECLARATION", flow.Id, "Each parallel node must name its join; other nodes must not.");
        var nodeIndex = nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var inputs = flow.Inputs.ToDictionary(input => input.Id, StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            if (!nodeIndex.ContainsKey(edge.From) || !nodeIndex.ContainsKey(edge.To))
                return Failure("FLOW_DANGLING_EDGE", edge.Id, $"Edge {edge.Id} references a missing node.");
            if ((edge.Branch == "case") != (edge.Value is not null))
                return Failure("FLOW_BRANCH_VALUE", edge.Id, $"Edge {edge.Id} needs a value only for branch case.");
        }
        var starts = nodes.Where(n => n.Operator == "start").ToArray();
        if (starts.Length != 1 || !nodes.Any(n => n.Operator == "end"))
            return Failure("FLOW_TERMINALS", flow.Id, "Exactly one Start and at least one End are required.");
        if (edges.Any(edge => edge.To == starts[0].Id))
            return Failure("FLOW_START_INCOMING", starts[0].Id, "Start cannot have incoming edges.");
        var outgoing = edges.ToLookup(edge => edge.From, StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            var routes = outgoing[node.Id].ToArray();
            var labels = routes.Select(e => e.Branch).OrderBy(value => value, StringComparer.Ordinal);
            var valid = node.Operator switch
            {
                "end" => routes.Length == 0,
                "parallel" => routes.Length >= 2 && routes.All(edge => edge.Branch == "parallel") &&
                    routes.Select(edge => edge.To).Distinct(StringComparer.Ordinal).Count() == routes.Length,
                "if" => labels.SequenceEqual(new[] { "false", "true" }),
                "while" or "doWhile" => labels.SequenceEqual(new[] { "body", "exit" }),
                "switch" => routes.Count(e => e.Branch == "default") == 1 && routes.Length > 1 &&
                    routes.Count(e => e.Branch == "case") == routes.Length - 1 &&
                    routes.Where(e => e.Branch == "case").Select(e => e.Value).Distinct().Count() == routes.Length - 1,
                _ => labels.SequenceEqual(new[] { "next" })
            };
            if (!valid) return Failure("FLOW_BRANCHES", node.Id, $"Invalid outgoing branches for node {node.Id} ({node.Operator}).");
        }

        var cycle = CyclePath(starts[0].Id, nodes, outgoing);
        if (cycle is not null)
            return Failure("FLOW_DEPENDENCY_CYCLE", cycle[0], $"Dependency cycle: {string.Join(" -> ", cycle)}.");
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>();
        pending.Push(starts[0].Id);
        while (pending.TryPop(out var id))
            if (reached.Add(id))
                foreach (var edge in outgoing[id]) pending.Push(edge.To);
        var missing = nodes.FirstOrDefault(node => !reached.Contains(node.Id));
        if (missing is not null)
            return Failure("FLOW_UNREACHABLE", missing.Id, $"Flow contains unreachable nodes, including {missing.Id}.");

        var ports = new List<ResolvedGraphPort>();
        var invalid = BindPorts(starts[0].Id, nodes, nodeIndex, inputs, outgoing, ports);
        if (invalid is not null)
            return invalid;
        var dependencies = nodes.ToDictionary(node => node.Id,
            node => (IReadOnlyList<string>)edges.Where(edge => edge.To == node.Id).Select(edge => edge.From)
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        var effects = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        var accesses = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (node.Callable is { } call)
            {
                var descriptor = registry.Descriptors.SingleOrDefault(item => item.Id == call.Id &&
                    item.Version == call.Version && item.Kind == call.Kind);
                if (descriptor is null)
                    return Failure("FLOW_UNKNOWN_CALLABLE", node.Id, $"Unknown callable {call.Id}@{call.Version}.");
                if (descriptor.SideEffect != "pure") accesses.Add(node.Id);
                if (descriptor.SideEffect is not ("pure" or "read")) set.Add(OpaqueResource);
            }
            effects.Add(node.Id, set);
        }
        var parallel = ParallelFlowValidation.Check(nodes, nodeIndex, outgoing, dependencies, effects, accesses);
        if (parallel is not null)
            return new(null, [parallel]);
        return new(new ValidatedGraph(flow, Order(dependencies, outgoing), dependencies, ports, effects), []);
    }

    private static IReadOnlyList<string> Order(
        IReadOnlyDictionary<string, IReadOnlyList<string>> dependencies, ILookup<string, FlowEdge> outgoing)
    {
        var counts = dependencies.ToDictionary(item => item.Key, item => item.Value.Count, StringComparer.Ordinal);
        var ready = new SortedSet<string>(counts.Where(item => item.Value == 0).Select(item => item.Key), StringComparer.Ordinal);
        var order = new List<string>(counts.Count);
        while (ready.Count != 0)
        {
            var id = ready.Min!;
            ready.Remove(id);
            order.Add(id);
            foreach (var child in outgoing[id].Select(edge => edge.To).Distinct(StringComparer.Ordinal))
                if (--counts[child] == 0) ready.Add(child);
        }
        return order;
    }

    private static string[]? CyclePath(string start, FlowNode[] nodes, ILookup<string, FlowEdge> outgoing)
    {
        var active = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();
        string[]? Visit(string node)
        {
            if (active.Contains(node)) return path.Skip(path.IndexOf(node)).Append(node).ToArray();
            if (!visited.Add(node)) return null;
            active.Add(node);
            path.Add(node);
            foreach (var edge in outgoing[node])
                if (Visit(edge.To) is { } cycle) return cycle;
            path.RemoveAt(path.Count - 1);
            active.Remove(node);
            return null;
        }
        if (Visit(start) is { } entryCycle) return entryCycle;
        foreach (var node in nodes)
            if (Visit(node.Id) is { } cycle) return cycle;
        return null;
    }

    private static GraphValidationResult? BindPorts(string start, FlowNode[] nodes,
        Dictionary<string, FlowNode> nodeIndex, Dictionary<string, FlowInput> inputs,
        ILookup<string, FlowEdge> outgoing, List<ResolvedGraphPort> ports)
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
                    return Failure("FLOW_SELECTOR_NOT_DOMINATED", node.Id, $"Node {node.Id} selector needs a required scalar {required} output on every path.");
                ports.Add(new(node.Id, node.Input!, source.TypeRef, producer));
            }
            else if (node.Input is { } selector && inputs.TryGetValue(selector, out var supplied))
                ports.Add(new(node.Id, selector, supplied.Type, null));
            foreach (var binding in node.Bindings ?? [])
            {
                var target = node.Callable?.Input.SingleOrDefault(port => port.Id == binding.Input);
                if (target is null) return Failure("FLOW_UNKNOWN_INPUT", node.Id, $"Node {node.Id} has an unknown callable input.");
                if (binding.Node is null)
                {
                    if (!inputs.TryGetValue(binding.Port, out var input) || input.Type != target.TypeRef || target.Collection)
                        return Failure("FLOW_INCOMPATIBLE_INPUT", node.Id, $"Node {node.Id} has incompatible Flow input binding for {target.Id}.");
                }
                else
                {
                    var source = nodeIndex.GetValueOrDefault(binding.Node)?.Callable?.Output
                        .SingleOrDefault(port => port.Id == binding.Port);
                    if (source is null || source.TypeRef != target.TypeRef || source.Collection != target.Collection ||
                        (target.Required && !source.Required) || !Dominates(binding.Node, node.Id))
                        return Failure("FLOW_PORT_NOT_DOMINATED", node.Id, $"Node {node.Id} binding for {target.Id} needs a compatible output on every path.");
                }
                ports.Add(new(node.Id, target.Id, target.TypeRef, binding.Node));
            }
        }
        return null;
    }

    private static GraphValidationResult Failure(string code, string id, string message) =>
        new(null, [new CompilerDiagnostic(code, id, null, message)]);
}
