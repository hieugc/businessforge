using System.Collections.ObjectModel;
using System.Text;
using System.Text.Json;

namespace BusinessForge.ModelGen.Execution.AsyncPipeline;

/// <summary>Resolve an exact callable in the already-authorized invocation scope.</summary>
public interface IAsyncFlowCallableResolver
{
    AsyncFlowCallable? Resolve(CallableDescriptor callable);
}

public delegate Task<IReadOnlyDictionary<string, JsonElement>> AsyncFlowCallable(
    IReadOnlyDictionary<string, JsonElement> inputs, CancellationToken cancellationToken);

public sealed partial class CompiledAsyncFlow
{
    private readonly BusinessFlow _flow;
    private readonly IReadOnlyList<AsyncPipelineNode> _nodes;
    private readonly IReadOnlyDictionary<string, CallableDescriptor> _calls;
    private readonly int _maxDegree;
    private readonly int _maxResultBytes;

    internal CompiledAsyncFlow(string irDigest, BusinessFlow flow, IReadOnlyList<AsyncPipelineNode> nodes,
        IReadOnlyDictionary<string, CallableDescriptor> calls, int maxDegree, int maxResultBytes)
    {
        IrDigest = irDigest;
        _flow = flow;
        _nodes = nodes;
        _calls = calls;
        _maxDegree = maxDegree;
        _maxResultBytes = maxResultBytes;
    }

    public string Id => _flow.Id;
    public string Version => _flow.Version;
    public string IrDigest { get; }

    public async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, JsonElement>>> ExecuteAsync(
        IAsyncFlowCallableResolver resolver, IReadOnlyDictionary<string, JsonElement> inputs,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var supplied = inputs.ToDictionary(port => port.Key, port => port.Value.Clone(), StringComparer.Ordinal);
        if (supplied.Count != _flow.Inputs.Count || _flow.Inputs.Any(input =>
            !supplied.TryGetValue(input.Id, out var value) || FlowScalarValue.Matches(value, input.Type) != true))
            throw new InvalidOperationException("Supplied inputs do not match the Flow input contract.");

        // Bind the entire plan before any handler can write. The resolver owns the scope and typed adapters.
        var bindings = _flow.Nodes.Where(node => _calls.ContainsKey(node.Id)).ToDictionary(node => node.Id, node =>
            new BoundNode(node, resolver.Resolve(_calls[node.Id]) ??
                throw new InvalidOperationException($"No runtime callable for {node.Callable!.Id}@{node.Callable.Version}.")),
            StringComparer.Ordinal);
        var results = await AsyncPipelineExecutor.ExecuteAsync(_nodes,
            new BoundExecutor(bindings, supplied, _maxResultBytes), _maxDegree, cancellationToken).ConfigureAwait(false);
        return new ReadOnlyDictionary<string, IReadOnlyDictionary<string, JsonElement>>(results.ToDictionary(
            result => result.Key, result => (IReadOnlyDictionary<string, JsonElement>)result.Value!, StringComparer.Ordinal));
    }

    private sealed record BoundNode(FlowNode Definition, AsyncFlowCallable Invoke);

    private sealed class BoundExecutor(IReadOnlyDictionary<string, BoundNode> nodes,
        IReadOnlyDictionary<string, JsonElement> inputs, int maxResultBytes) : IAsyncExecutionNodeExecutor
    {
        private long _resultBytes;

        public async Task<object?> ExecuteAsync(string nodeId, IReadOnlyDictionary<string, object?> dependencyResults,
            CancellationToken cancellationToken)
        {
            var (node, invoke) = nodes[nodeId];
            var arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var binding in node.Bindings ?? [])
            {
                var source = binding.Node is null ? inputs :
                    (IReadOnlyDictionary<string, JsonElement>)dependencyResults[binding.Node]!;
                if (source.TryGetValue(binding.Port, out var value)) arguments.Add(binding.Input, value);
            }

            var returned = await invoke(new ReadOnlyDictionary<string, JsonElement>(arguments), cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var output = returned.ToDictionary(port => port.Key, port => port.Value, StringComparer.Ordinal);
            var expected = node.Callable!.Output;
            if (output.Keys.Any(key => !expected.Any(port => port.Id == key)) || expected.Any(port =>
                !output.TryGetValue(port.Id, out var value) ? port.Required : !MatchesOutput(port, value)))
                throw new InvalidOperationException($"Runtime callable returned invalid output ports for node {nodeId}.");

            foreach (var (key, value) in output)
            {
                var bytes = (long)Encoding.UTF8.GetByteCount(key) + Encoding.UTF8.GetByteCount(value.GetRawText());
                if (Interlocked.Add(ref _resultBytes, bytes) > maxResultBytes)
                    throw new InvalidOperationException($"Flow result budget exceeded at node {nodeId}.");
            }
            return new ReadOnlyDictionary<string, JsonElement>(output.ToDictionary(
                port => port.Key, port => port.Value.Clone(), StringComparer.Ordinal));
        }

        private static bool MatchesOutput(CallableParameterDescriptor port, JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Undefined => false,
            JsonValueKind.Null => !port.Required,
            _ when port.Collection => value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(item =>
                item.ValueKind != JsonValueKind.Null && FlowScalarValue.Matches(item, port.TypeRef) != false),
            _ => FlowScalarValue.Matches(value, port.TypeRef) != false
        };
    }
}
