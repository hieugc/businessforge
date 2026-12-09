namespace BusinessForge.ModelGen.Execution.AsyncPipeline;

public sealed partial class CompiledAsyncFlow
{
    public string EmitAwaitedHandler(string handlerName) =>
        AsyncPipelineEmitter.EmitAwaitedHandler(handlerName, _nodes, _maxDegree);

    internal string SerializePlan() => System.Text.Json.JsonSerializer.Serialize(new
    {
        Flow = _flow,
        Nodes = _nodes,
        Calls = _calls.OrderBy(item => item.Key, StringComparer.Ordinal)
            .ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal),
        MaxDegree = _maxDegree,
        MaxResultBytes = _maxResultBytes
    });
}
