using System.Text.Json;

internal sealed record FlowTraceStep(string NodeId, string Operator, string? EdgeId);
internal sealed record FlowSimulation(string FlowId, string Status, IReadOnlyList<FlowTraceStep> Trace);

internal static class FlowSimulator
{
    internal static FlowSimulation Run(BusinessFlow flow, JsonElement inputs, int maxSteps,
        CancellationToken cancellationToken = default, JsonElement callableFixtures = default)
    {
        if (maxSteps is < 1 or > 256 || inputs.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Flow simulation requires an inputs object and 1–256 maxSteps.");
        var supplied = ReadObject(inputs, "Flow inputs");
        if (supplied.Count != flow.Inputs.Count)
            throw new InvalidOperationException("Fixture inputs must match the Flow input contract.");
        foreach (var input in flow.Inputs)
        {
            if (!supplied.TryGetValue(input.Id, out var value) || FlowScalarValue.Matches(value, input.Type) != true)
                throw new InvalidOperationException($"Missing or invalid fixture input: {input.Id}");
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (flow.LegacySource is not null)
            return new(flow.Id, "LegacyFlowPreviewOnly", []);
        var nodes = flow.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var fixtures = callableFixtures.ValueKind == JsonValueKind.Undefined
            ? new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            : ReadObject(callableFixtures, "Callable fixtures");
        foreach (var nodeId in fixtures.Keys)
            if (!nodes.TryGetValue(nodeId, out var node) || (node.Callable is null && node.Operator is not ("while" or "doWhile")))
                throw new InvalidOperationException($"Unknown callable fixture node: {nodeId}.");
        var results = new Dictionary<string, Dictionary<string, JsonElement>>(StringComparer.Ordinal);
        var outgoing = flow.Edges.ToLookup(edge => edge.From, StringComparer.Ordinal);
        var trace = new List<FlowTraceStep>();
        var current = flow.Nodes.Single(node => node.Operator == "start");
        while (trace.Count < maxSteps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (current.Operator == "parallel")
            {
                var joinId = current.JoinNodeId ?? throw new InvalidOperationException($"Parallel node {current.Id} requires joinNodeId.");
                foreach (var branchEdge in outgoing[current.Id])
                {
                    trace.Add(new(current.Id, current.Operator, branchEdge.Id));
                    var branchNode = nodes[branchEdge.To];
                    while (branchNode.Id != joinId && trace.Count < maxSteps)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        ExecuteCallableIfPresent(branchNode, supplied, fixtures, results, trace);
                        var nextEdge = SelectNextEdge(branchNode, outgoing[branchNode.Id], supplied, results);
                        trace.Add(new(branchNode.Id, branchNode.Operator, nextEdge.Id));
                        branchNode = nodes[nextEdge.To];
                    }
                }
                current = nodes[joinId];
                continue;
            }
            if (current.Operator is "while" or "doWhile")
            {
                var edgesForLoop = outgoing[current.Id];
                var bodyEdge = edgesForLoop.Single(e => e.Branch == "body");
                var exitEdge = edgesForLoop.Single(e => e.Branch == "exit");
                bool EvalLoopCond(int iter)
                {
                    if (fixtures.TryGetValue(current.Id, out var loopSeq) && loopSeq.ValueKind == JsonValueKind.Array)
                    {
                        var arr = loopSeq.EnumerateArray().ToArray();
                        return iter < arr.Length && arr[iter].GetBoolean();
                    }
                    return (current.InputNode is null ? supplied[current.Input!] : results[current.InputNode][current.Input!]).GetBoolean();
                }
                var hasDynamicCond = fixtures.ContainsKey(current.Id) || current.InputNode is not null;
                var cond = EvalLoopCond(0);
                var runBody = current.Operator == "doWhile" || cond;
                var iterations = 0;
                while (runBody && trace.Count < maxSteps && iterations < 16)
                {
                    iterations++;
                    trace.Add(new(current.Id, current.Operator, bodyEdge.Id));
                    var bodyNode = nodes[bodyEdge.To];
                    while (bodyNode.Id != current.Id && bodyNode.Operator != "end" && trace.Count < maxSteps)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (bodyNode.Callable is not null && fixtures.ContainsKey(bodyNode.Id))
                            ExecuteCallableIfPresent(bodyNode, supplied, fixtures, results, trace);
                        var innerNext = outgoing[bodyNode.Id].FirstOrDefault();
                        if (innerNext is null) break;
                        trace.Add(new(bodyNode.Id, bodyNode.Operator, innerNext.Id));
                        if (innerNext.To == bodyNode.Id || nodes[innerNext.To].Operator == "end") break;
                        bodyNode = nodes[innerNext.To];
                    }
                    runBody = hasDynamicCond ? EvalLoopCond(iterations) : (cond && iterations < 1);
                }
                trace.Add(new(current.Id, current.Operator, exitEdge.Id));
                current = nodes[exitEdge.To];
                continue;
            }
            if (current.Operator == "end")
            {
                trace.Add(new(current.Id, current.Operator, null));
                return new(flow.Id, "Completed", trace);
            }
            if (current.Callable is not null)
            {
                if (!fixtures.TryGetValue(current.Id, out var fixture))
                {
                    trace.Add(new(current.Id, current.Operator, null));
                    return new(flow.Id, "CallableNotExecuted", trace);
                }
                var actualInputs = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (var binding in current.Bindings ?? [])
                {
                    if (binding.Node is null)
                        actualInputs.Add(binding.Input, supplied[binding.Port]);
                    else if (results[binding.Node].TryGetValue(binding.Port, out var item))
                        actualInputs.Add(binding.Input, item);
                }
                RequirePorts(actualInputs, current.Callable.Input, $"Bound inputs for node {current.Id}");
                var fixtureParts = ReadObject(fixture, $"Callable fixture {current.Id}");
                if (fixtureParts.Count != 2 || !fixtureParts.TryGetValue("inputs", out var given) ||
                    !fixtureParts.TryGetValue("outputs", out var output))
                    throw new InvalidOperationException($"Callable fixture {current.Id} requires inputs and outputs.");
                var expected = ReadObject(given, $"Fixture inputs for node {current.Id}");
                if (expected.Count != actualInputs.Count || actualInputs.Any(pair =>
                    !expected.TryGetValue(pair.Key, out var value) || !JsonElement.DeepEquals(pair.Value, value)))
                    throw new InvalidOperationException($"Callable fixture input mismatch for node {current.Id}.");
                var returned = ReadObject(output, $"Fixture outputs for node {current.Id}");
                RequirePorts(returned, current.Callable.Output, $"Fixture outputs for node {current.Id}");
                results.Add(current.Id, returned);
            }
            var edges = outgoing[current.Id];
            JsonElement Selector() => current.InputNode is null
                ? supplied[current.Input!] : results[current.InputNode][current.Input!];
            var edge = current.Operator switch
            {
                "if" => edges.Single(e => e.Branch == (Selector().GetBoolean() ? "true" : "false")),
                "switch" => edges.FirstOrDefault(e => e.Branch == "case" &&
                    e.Value == Selector().GetString()) ?? edges.Single(e => e.Branch == "default"),
                _ => edges.Single()
            };
            trace.Add(new(current.Id, current.Operator, edge.Id));
            current = nodes[edge.To];
        }
        return new(flow.Id, "StepLimitReached", trace);
    }

    private static void ExecuteCallableIfPresent(
        FlowNode current,
        IReadOnlyDictionary<string, JsonElement> supplied,
        IReadOnlyDictionary<string, JsonElement> fixtures,
        Dictionary<string, Dictionary<string, JsonElement>> results,
        List<FlowTraceStep> trace)
    {
        if (current.Callable is null || !fixtures.TryGetValue(current.Id, out var fixture)) return;
        var actualInputs = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var binding in current.Bindings ?? [])
        {
            if (binding.Node is null)
                actualInputs.Add(binding.Input, supplied[binding.Port]);
            else if (results[binding.Node].TryGetValue(binding.Port, out var item))
                actualInputs.Add(binding.Input, item);
        }
        RequirePorts(actualInputs, current.Callable.Input, $"Bound inputs for node {current.Id}");
        var fixtureParts = ReadObject(fixture, $"Callable fixture {current.Id}");
        if (fixtureParts.Count != 2 || !fixtureParts.TryGetValue("inputs", out var given) ||
            !fixtureParts.TryGetValue("outputs", out var output))
            throw new InvalidOperationException($"Callable fixture {current.Id} requires inputs and outputs.");
        var expected = ReadObject(given, $"Fixture inputs for node {current.Id}");
        if (expected.Count != actualInputs.Count || actualInputs.Any(pair =>
            !expected.TryGetValue(pair.Key, out var value) || !JsonElement.DeepEquals(pair.Value, value)))
            throw new InvalidOperationException($"Callable fixture input mismatch for node {current.Id}.");
        var returned = ReadObject(output, $"Fixture outputs for node {current.Id}");
        RequirePorts(returned, current.Callable.Output, $"Fixture outputs for node {current.Id}");
        results[current.Id] = returned;
    }

    private static FlowEdge SelectNextEdge(
        FlowNode current,
        IEnumerable<FlowEdge> edges,
        IReadOnlyDictionary<string, JsonElement> supplied,
        Dictionary<string, Dictionary<string, JsonElement>> results)
    {
        JsonElement Selector() => current.InputNode is null
            ? supplied[current.Input!] : results[current.InputNode][current.Input!];
        return current.Operator switch
        {
            "if" => edges.Single(e => e.Branch == (Selector().GetBoolean() ? "true" : "false")),
            "switch" => edges.FirstOrDefault(e => e.Branch == "case" &&
                e.Value == Selector().GetString()) ?? edges.Single(e => e.Branch == "default"),
            _ => edges.Single()
        };
    }

    private static Dictionary<string, JsonElement> ReadObject(JsonElement element, string context)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException($"{context} must be an object.");
        var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var value in element.EnumerateObject())
            if (!result.TryAdd(value.Name, value.Value))
                throw new InvalidOperationException($"{context} contains a duplicate key: {value.Name}.");
        return result;
    }

    private static void RequirePorts(Dictionary<string, JsonElement> values,
        IReadOnlyList<CallableParameterDescriptor> ports, string context)
    {
        if (values.Keys.Any(key => !ports.Any(port => port.Id == key)))
            throw new InvalidOperationException($"{context} contain unknown ports.");
        foreach (var port in ports)
        {
            if (!values.TryGetValue(port.Id, out var value))
            {
                if (port.Required) throw new InvalidOperationException($"{context} missing required port {port.Id}.");
            }
            else if (!(value.ValueKind == JsonValueKind.Null && !port.Required) &&
                !(port.Collection ? value.ValueKind == JsonValueKind.Array &&
                    value.EnumerateArray().All(item => FlowScalarValue.Matches(item, port.TypeRef) == true)
                    : FlowScalarValue.Matches(value, port.TypeRef) == true))
                throw new InvalidOperationException($"{context} contain an invalid or unsupported value for port {port.Id}.");
        }
    }
}
