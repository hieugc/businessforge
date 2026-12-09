using BusinessForge.ModelGen.Compilation;
using BusinessForge.ModelGen.Execution.Contracts;
using BusinessForge.ModelGen.Execution.Graph;

namespace BusinessForge.ModelGen.Execution.AsyncPipeline;

public static class AsyncFlowCompiler
{
    /// <summary>Compiles an explicit Flow from the same validated snapshots used by model generation.</summary>
    public static async Task<CompiledAsyncFlow> CompileAsync(string manifestDirectory, string schemaPath,
        string projectId, string flowId, int maxDegree = 4, int maxNodes = 256, int maxResultBytes = 1_048_576)
    {
        var batch = await new ManifestCompiler().CompileAsync(manifestDirectory, schemaPath).ConfigureAwait(false);
        var snapshot = batch.Snapshots.SingleOrDefault(item => item.Ir.ProjectId == projectId)
            ?? throw new InvalidOperationException($"Unknown project: {projectId}.");
        return Compile(snapshot, flowId, new(maxDegree, maxNodes, maxResultBytes));
    }

    internal static CompiledAsyncFlow Compile(BusinessIrSnapshot snapshot, string flowId, PipelineLimits limits)
    {
        var flow = snapshot.Ir.BusinessFlows?.SingleOrDefault(item => item.Id == flowId)
            ?? throw new InvalidOperationException($"Unknown Flow: {snapshot.Ir.ProjectId}/{flowId}.");
        var registry = FeatureMethodRegistry.Build(snapshot.Ir.Callables.Where(call => call.Kind == "feature"),
            snapshot.Ir.Callables.Where(call => call.Kind == "method"));
        var validation = new ExecutionGraphValidator(registry).Validate(flow);
        if (validation.Graph is null)
            throw Diagnostics(validation.Diagnostics);
        var mapped = new AsyncFlowMapper(registry).Map(validation.Graph, limits);
        if (mapped.Nodes is null)
            throw Diagnostics(mapped.Diagnostics);

        var calls = flow.Nodes.Where(node => node.Callable is not null).ToDictionary(node => node.Id, node =>
            registry.Descriptors.Single(item => item.Id == node.Callable!.Id && item.Version == node.Callable.Version),
            StringComparer.Ordinal);
        return new(snapshot.Digest, flow, mapped.Nodes, calls, limits.MaxDegree, limits.MaxResultBytes);
    }

    private static InvalidOperationException Diagnostics(IEnumerable<CompilerDiagnostic> diagnostics) => new(
        string.Join("; ", diagnostics.Select(item => $"{item.Code} ({item.RefId}): {item.Detail}")));
}
