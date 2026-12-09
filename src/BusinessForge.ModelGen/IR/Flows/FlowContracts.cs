using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed record BusinessFlow(string Id, string Version,
    IReadOnlyList<FlowInput> Inputs, IReadOnlyList<FlowNode> Nodes, IReadOnlyList<FlowEdge> Edges);
internal sealed record FlowInput(string Id, string Type);
internal sealed record FlowCallable(string Id, string Version, string Kind,
    IReadOnlyList<CallableParameterDescriptor> Input, IReadOnlyList<CallableParameterDescriptor> Output);
internal sealed record FlowBinding(string Input, string Port,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Node);
internal sealed record FlowNode(string Id, string Operator, string? Input, FlowCallable? Callable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<FlowBinding>? Bindings,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InputNode);
internal sealed record FlowEdge(string Id, string From, string To, string Branch, string? Value);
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
            if (!supplied.TryGetValue(input.Id, out var value) || !Matches(value, input.Type))
                throw new InvalidOperationException($"Missing or invalid fixture input: {input.Id}");
        }
        var nodes = flow.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var fixtures = callableFixtures.ValueKind == JsonValueKind.Undefined
            ? new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            : ReadObject(callableFixtures, "Callable fixtures");
        foreach (var nodeId in fixtures.Keys)
            if (!nodes.TryGetValue(nodeId, out var node) || node.Callable is null)
                throw new InvalidOperationException($"Unknown callable fixture node: {nodeId}.");
        var results = new Dictionary<string, Dictionary<string, JsonElement>>(StringComparer.Ordinal);
        var outgoing = flow.Edges.ToLookup(edge => edge.From, StringComparer.Ordinal);
        var trace = new List<FlowTraceStep>();
        var current = flow.Nodes.Single(node => node.Operator == "start");
        while (trace.Count < maxSteps)
        {
            cancellationToken.ThrowIfCancellationRequested();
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
                    value.EnumerateArray().All(item => Matches(item, port.TypeRef))
                    : Matches(value, port.TypeRef)))
                throw new InvalidOperationException($"{context} contain an invalid or unsupported value for port {port.Id}.");
        }
    }

    private static bool Matches(JsonElement value, string type) => type switch
    {
        "bool" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "string" => value.ValueKind == JsonValueKind.String,
        "uuid" => value.ValueKind == JsonValueKind.String && value.TryGetGuid(out _),
        "int" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _),
        _ => false
    };

}
