using System.Text.Json;

internal sealed record BusinessFlow(string Id, string Version,
    IReadOnlyList<FlowInput> Inputs, IReadOnlyList<FlowNode> Nodes, IReadOnlyList<FlowEdge> Edges);
internal sealed record FlowInput(string Id, string Type);
internal sealed record FlowCallable(string Id, string Version, string Kind,
    IReadOnlyList<CallableParameterDescriptor> Input, IReadOnlyList<CallableParameterDescriptor> Output);
internal sealed record FlowNode(string Id, string Operator, string? Input, FlowCallable? Callable);
internal sealed record FlowEdge(string Id, string From, string To, string Branch, string? Value);
internal sealed record FlowTraceStep(string NodeId, string Operator, string? EdgeId);
internal sealed record FlowSimulation(string FlowId, string Status, IReadOnlyList<FlowTraceStep> Trace);

internal static class FlowSimulator
{
    internal static FlowSimulation Run(BusinessFlow flow, JsonElement inputs, int maxSteps,
        CancellationToken cancellationToken = default)
    {
        if (maxSteps is < 1 or > 256 || inputs.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Flow simulation requires an inputs object and 1–256 maxSteps.");
        var supplied = inputs.EnumerateObject().ToArray();
        if (supplied.Length != flow.Inputs.Count || supplied.Select(input => input.Name).Distinct().Count() != supplied.Length)
            throw new InvalidOperationException("Fixture inputs must match the Flow input contract.");
        foreach (var input in flow.Inputs)
        {
            if (!inputs.TryGetProperty(input.Id, out var value) ||
                (input.Type == "bool" && value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) ||
                (input.Type == "string" && value.ValueKind != JsonValueKind.String))
                throw new InvalidOperationException($"Missing or invalid fixture input: {input.Id}");
        }
        var nodes = flow.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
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
                trace.Add(new(current.Id, current.Operator, null));
                return new(flow.Id, "CallableNotExecuted", trace);
            }
            var edges = outgoing[current.Id];
            var edge = current.Operator switch
            {
                "if" => edges.Single(e => e.Branch == (inputs.GetProperty(current.Input!).GetBoolean() ? "true" : "false")),
                "switch" => edges.FirstOrDefault(e => e.Branch == "case" &&
                    e.Value == inputs.GetProperty(current.Input!).GetString()) ?? edges.Single(e => e.Branch == "default"),
                _ => edges.Single()
            };
            trace.Add(new(current.Id, current.Operator, edge.Id));
            current = nodes[edge.To];
        }
        return new(flow.Id, "StepLimitReached", trace);
    }
}
