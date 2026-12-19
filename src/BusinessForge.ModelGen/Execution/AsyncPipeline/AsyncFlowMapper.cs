using BusinessForge.ModelGen.Execution.Contracts;

namespace BusinessForge.ModelGen.Execution.AsyncPipeline;

internal sealed class AsyncFlowMapper(FeatureMethodRegistry registry) : IAsyncFlowMapper
{
    public AsyncFlowMappingResult Map(ValidatedGraph graph, PipelineLimits limits)
    {
        if (limits.MaxDegree < 1 || limits.MaxNodes < 1 || limits.MaxResultBytes < 1 ||
            graph.OrderedNodeIds.Count > limits.MaxNodes)
            return Reject("FLOW_RUNTIME_LIMIT", graph.Flow.Id, "Flow exceeds the runtime limits.");
        if (graph.Flow.LegacySource is not null)
            return Reject("UNSUPPORTED_NODE", graph.Flow.Id, "Legacy preview flows cannot run.");

        var flowNodes = graph.Flow.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var predecessors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var pipeline = new List<AsyncPipelineNode>();

        foreach (var id in graph.OrderedNodeIds)
        {
            var node = flowNodes[id];
            var dependencies = graph.DependenciesByNode[id].SelectMany(parent => predecessors[parent]);
            if (node.Operator is "start" or "end" or "parallel" or "join")
            {
                predecessors.Add(id, dependencies.Distinct(StringComparer.Ordinal).ToArray());
                continue;
            }
            if (node.Operator is "while" or "doWhile")
            {
                pipeline.Add(new(
                    id,
                    AsyncPipelineOperationKind.Read,
                    dependencies.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
                    id + ":loop",
                    Math.Clamp(node.RetryCount ?? 0, 0, 5),
                    Math.Clamp(node.RetryDelayMs ?? 0, 0, 5000),
                    Math.Clamp(node.TimeoutMs ?? 0, 0, 300_000)));
                predecessors.Add(id, [id]);
                continue;
            }

            if (node.Operator is not ("executeFeature" or "executeMethod") || node.Callable is not { } call)
                return Reject("UNSUPPORTED_NODE", id, $"No runtime mapping for {node.Operator}.");
            if (call.Input.Any(port => port.Required && !(node.Bindings ?? []).Any(binding => binding.Input == port.Id)))
                return Reject("FLOW_RUNTIME_INPUT_UNBOUND", id, "A required callable input has no binding.");

            var descriptor = registry.Descriptors.Single(item => item.Id == call.Id && item.Version == call.Version);
            var kind = descriptor.SideEffect switch
            {
                "pure" or "read" => AsyncPipelineOperationKind.Read,
                "write" => AsyncPipelineOperationKind.Write,
                "external" => AsyncPipelineOperationKind.ExternalCall,
                "background" => AsyncPipelineOperationKind.BackgroundJob,
                _ => throw new InvalidOperationException("Unknown callable effect: " + descriptor.SideEffect)
            };
            // Flow 1.1 has no resource identity. Ambient reads must share a context key.
            var contextKey = descriptor.SideEffect switch { "pure" => id + ":pure", "read" => "ambient", _ => null };
            var dataDependencies = (node.Bindings ?? []).Select(binding => binding.Node).OfType<string>();
            pipeline.Add(new(
                id,
                kind,
                dependencies.Concat(dataDependencies).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
                contextKey,
                Math.Clamp(node.RetryCount ?? 0, 0, 5),
                Math.Clamp(node.RetryDelayMs ?? 0, 0, 5000),
                Math.Clamp(node.TimeoutMs ?? 0, 0, 300_000)));
            predecessors.Add(id, [id]);
        }

        return new(pipeline.AsReadOnly(), []);
    }

    private static AsyncFlowMappingResult Reject(string code, string id, string detail) =>
        new(null, [new CompilerDiagnostic(code, id, null, detail)]);
}
