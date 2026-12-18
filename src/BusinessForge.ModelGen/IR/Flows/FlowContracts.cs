using System.Text.Json.Serialization;

internal sealed record BusinessFlow(string Id, string Version,
    IReadOnlyList<FlowInput> Inputs, IReadOnlyList<FlowNode> Nodes, IReadOnlyList<FlowEdge> Edges,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LegacyFlowSource? LegacySource = null);
internal sealed record LegacyFlowSource(string FeatureId, string Version, string Scope);
internal sealed record FlowInput(string Id, string Type);
internal sealed record FlowCallable(string Id, string Version, string Kind,
    IReadOnlyList<CallableParameterDescriptor> Input, IReadOnlyList<CallableParameterDescriptor> Output);
internal sealed record FlowBinding(string Input, string Port,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Node);
internal sealed record FlowNode(string Id, string Operator, string? Input, FlowCallable? Callable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<FlowBinding>? Bindings,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InputNode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? LegacyStep = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? JoinNodeId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? RetryCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? RetryDelayMs = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TimeoutMs = null);
internal sealed record FlowEdge(string Id, string From, string To, string Branch, string? Value);
