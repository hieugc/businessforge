using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Operations that are safe to classify when partitioning an awaited business pipeline.</summary>
public enum AsyncPipelineOperationKind
{
    Read,
    Write,
    ExternalCall,
    BackgroundJob,
    Validation
}

/// <summary>
/// A validated execution node. Read nodes must identify the DbContext instance they use;
/// two operations over the same DbContext are never emitted into one parallel stage.
/// </summary>
public sealed record AsyncPipelineNode(
    string Id,
    AsyncPipelineOperationKind Kind,
    IReadOnlyList<string> DependsOn,
    string? DbContextKey = null);

/// <summary>A topologically ordered stage in an awaited pipeline.</summary>
public sealed record AsyncPipelineStage(
    int Index,
    string Mode,
    int MaxDegree,
    IReadOnlyList<string> NodeIds,
    IReadOnlyList<string> OutputSlots);

/// <summary>
/// Runtime boundary used by the generated handler. Implementations resolve typed callables
/// from the feature/method registry and must pass the supplied cancellation token downstream.
/// </summary>
public interface IAsyncExecutionNodeExecutor
{
    Task<object?> ExecuteAsync(
        string nodeId,
        IReadOnlyDictionary<string, object?> dependencyResults,
        CancellationToken cancellationToken);
}

/// <summary>
/// Partitions validated execution nodes into sequential stages and safe parallel read stages,
/// then emits an awaited C# handler. Writes, external calls, background jobs and validators
/// are emitted sequentially. Read nodes can share a parallel stage only when they have no
/// unfinished dependencies and use distinct DbContext identities.
/// </summary>
public static class AsyncPipelineEmitter
{
    private static readonly Regex NodeIdPattern = new(
        @"^[A-Za-z][A-Za-z0-9_.-]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex IdentifierPattern = new(
        @"^[A-Za-z_][A-Za-z0-9_]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IReadOnlyList<AsyncPipelineStage> Partition(
        IReadOnlyList<AsyncPipelineNode> graph,
        int maxDegree = 4)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (maxDegree < 1)
            throw new ArgumentOutOfRangeException(nameof(maxDegree), "Maximum degree must be positive.");

        var byId = new Dictionary<string, AsyncPipelineNode>(StringComparer.Ordinal);
        foreach (var node in graph)
        {
            if (node is null)
                throw new InvalidOperationException("Execution graph cannot contain null nodes.");
            if (string.IsNullOrWhiteSpace(node.Id) || !NodeIdPattern.IsMatch(node.Id))
                throw new InvalidOperationException("Invalid execution node ID: " + node.Id);
            if (!Enum.IsDefined(node.Kind))
                throw new InvalidOperationException("Unsupported operation kind for node: " + node.Id);
            if (node.DependsOn is null)
                throw new InvalidOperationException("Node dependencies cannot be null: " + node.Id);
            if (node.DependsOn.Distinct(StringComparer.Ordinal).Count() != node.DependsOn.Count)
                throw new InvalidOperationException("Duplicate dependency for node: " + node.Id);
            if (node.Kind == AsyncPipelineOperationKind.Read && string.IsNullOrWhiteSpace(node.DbContextKey))
                throw new InvalidOperationException("Read node requires an explicit DbContext identity: " + node.Id);
            if (!byId.TryAdd(node.Id, node))
                throw new InvalidOperationException("Duplicate execution node ID: " + node.Id);
        }

        foreach (var node in byId.Values)
        {
            foreach (var dependency in node.DependsOn)
            {
                if (!byId.ContainsKey(dependency))
                    throw new InvalidOperationException(
                        "Missing dependency " + dependency + " for node " + node.Id);
            }
        }

        var pending = byId.Keys.ToHashSet(StringComparer.Ordinal);
        var completed = new HashSet<string>(StringComparer.Ordinal);
        var stages = new List<AsyncPipelineStage>();

        while (pending.Count > 0)
        {
            var ready = pending
                .Select(id => byId[id])
                .Where(node => node.DependsOn.All(completed.Contains))
                .OrderBy(node => node.Id, StringComparer.Ordinal)
                .ToArray();

            if (ready.Length == 0)
            {
                var cyclic = pending.OrderBy(id => id, StringComparer.Ordinal);
                throw new InvalidOperationException(
                    "Execution graph contains a dependency cycle: " + string.Join(", ", cyclic));
            }

            // One read per DbContext may be selected. EF Core DbContext is not thread-safe,
            // so separate read nodes sharing a context are deliberately serialized.
            var parallelReads = ready
                .Where(node => node.Kind == AsyncPipelineOperationKind.Read)
                .GroupBy(node => node.DbContextKey!, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(node => node.Id, StringComparer.Ordinal)
                .Take(maxDegree)
                .ToArray();

            AsyncPipelineNode[] selected;
            var mode = "sequential";
            if (parallelReads.Length >= 2)
            {
                selected = parallelReads;
                mode = "parallel";
            }
            else
            {
                selected = [ready[0]];
            }

            stages.Add(new AsyncPipelineStage(
                stages.Count,
                mode,
                mode == "parallel" ? maxDegree : 1,
                selected.Select(node => node.Id).ToArray(),
                selected.Select(node => node.Id).ToArray()));

            foreach (var node in selected)
            {
                pending.Remove(node.Id);
                completed.Add(node.Id);
            }
        }

        return stages.AsReadOnly();
    }

    /// <summary>
    /// Emits a method body that requires a private readonly IAsyncExecutionNodeExecutor
    /// field named _executor. Task.WhenAll returns results in input-task order, so each
    /// result is mapped to its stable node ID rather than completion order.
    /// </summary>
    public static string EmitAwaitedHandler(
        string handlerName,
        IReadOnlyList<AsyncPipelineNode> graph,
        int maxDegree = 4)
    {
        if (string.IsNullOrWhiteSpace(handlerName) || !IdentifierPattern.IsMatch(handlerName))
            throw new ArgumentException("Handler name must be a valid C# identifier.", nameof(handlerName));

        var stages = Partition(graph, maxDegree);
        var nodes = graph.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var builder = new StringBuilder();

        builder.AppendLine(
            $"public async global::System.Threading.Tasks.Task<global::System.Collections.Generic.IReadOnlyDictionary<string, object?>> {handlerName}Async(global::System.Threading.CancellationToken cancellationToken)");
        builder.AppendLine("{");
        builder.AppendLine("    var results = new global::System.Collections.Generic.Dictionary<string, object?>(global::System.StringComparer.Ordinal);");

        foreach (var stage in stages)
        {
            builder.AppendLine("    cancellationToken.ThrowIfCancellationRequested();");
            if (stage.Mode == "parallel")
            {
                var taskName = $"stage{stage.Index}Tasks";
                var resultName = $"stage{stage.Index}Results";
                builder.AppendLine($"    var {taskName} = new global::System.Threading.Tasks.Task<object?>[]");
                builder.AppendLine("    {");
                foreach (var nodeId in stage.NodeIds)
                {
                    var node = nodes[nodeId];
                    builder.AppendLine(
                        $"        _executor.ExecuteAsync({JsonSerializer.Serialize(node.Id)}, {EmitDependencySnapshot(node)}, cancellationToken),");
                }
                builder.AppendLine("    };");
                builder.AppendLine(
                    $"    var {resultName} = await global::System.Threading.Tasks.Task.WhenAll({taskName}).ConfigureAwait(false);");

                for (var index = 0; index < stage.NodeIds.Count; index++)
                {
                    var nodeId = stage.NodeIds[index];
                    builder.AppendLine(
                        $"    results[{JsonSerializer.Serialize(nodeId)}] = {resultName}[{index}];");
                }
            }
            else
            {
                var node = nodes[stage.NodeIds[0]];
                builder.AppendLine(
                    $"    results[{JsonSerializer.Serialize(node.Id)}] = await _executor.ExecuteAsync({JsonSerializer.Serialize(node.Id)}, {EmitDependencySnapshot(node)}, cancellationToken).ConfigureAwait(false);");
            }
        }

        builder.AppendLine("    return results;");
        builder.AppendLine("}");
        return builder.ToString();
    }

    private static string EmitDependencySnapshot(AsyncPipelineNode node)
    {
        var dependencies = node.DependsOn.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        if (dependencies.Length == 0)
            return "new global::System.Collections.Generic.Dictionary<string, object?>(global::System.StringComparer.Ordinal)";

        var entries = dependencies.Select(dependency =>
            $"[{JsonSerializer.Serialize(dependency)}] = results[{JsonSerializer.Serialize(dependency)}]");
        return "new global::System.Collections.Generic.Dictionary<string, object?>(global::System.StringComparer.Ordinal) { "
            + string.Join(", ", entries) + " }";
    }
}

/// <summary>
/// Executes the partitioned pipeline. Each stage is awaited before the next stage starts;
/// therefore a failed or cancelled read stage cannot fall through to a dependent write.
/// </summary>
public static class AsyncPipelineExecutor
{
    public static async Task<IReadOnlyDictionary<string, object?>> ExecuteAsync(
        IReadOnlyList<AsyncPipelineNode> graph,
        IAsyncExecutionNodeExecutor executor,
        int maxDegree = 4,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(executor);
        var stages = AsyncPipelineEmitter.Partition(graph, maxDegree);
        var nodes = graph.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var results = new Dictionary<string, object?>(StringComparer.Ordinal);

        foreach (var stage in stages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (stage.Mode == "parallel")
            {
                using var stageCancellation =
                    CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var tasks = stage.NodeIds
                    .Select(nodeId => InvokeNodeAsync(nodes[nodeId], executor, results, stageCancellation.Token))
                    .ToArray();
                var remaining = new HashSet<Task<object?>>(tasks);
                while (remaining.Count > 0)
                {
                    var finished = await Task.WhenAny(remaining).ConfigureAwait(false);
                    remaining.Remove(finished);
                    if (cancellationToken.IsCancellationRequested || finished.IsFaulted || finished.IsCanceled)
                    {
                        stageCancellation.Cancel();
                        try
                        {
                            await Task.WhenAll(tasks).ConfigureAwait(false);
                        }
                        catch (Exception)
                        {
                            // All stage tasks are observed before the original failure is rethrown.
                        }

                        cancellationToken.ThrowIfCancellationRequested();
                        await finished.ConfigureAwait(false);
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                var values = await Task.WhenAll(tasks).ConfigureAwait(false);

                // Task.WhenAll<TResult> preserves input order even when tasks complete out of order.
                for (var index = 0; index < stage.NodeIds.Count; index++)
                    results[stage.NodeIds[index]] = values[index];
            }
            else
            {
                var nodeId = stage.NodeIds[0];
                results[nodeId] = await InvokeNodeAsync(
                    nodes[nodeId], executor, results, cancellationToken).ConfigureAwait(false);
            }
        }

        return results;
    }

    private static async Task<object?> InvokeNodeAsync(
        AsyncPipelineNode node,
        IAsyncExecutionNodeExecutor executor,
        IReadOnlyDictionary<string, object?> completedResults,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var dependencies = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var dependency in node.DependsOn)
        {
            if (!completedResults.TryGetValue(dependency, out var result))
                throw new InvalidOperationException(
                    "Dependency result is unavailable for node " + node.Id + ": " + dependency);
            dependencies.Add(dependency, result);
        }

        var execution = executor.ExecuteAsync(node.Id, dependencies, cancellationToken)
            ?? throw new InvalidOperationException("Execution adapter returned a null task for node " + node.Id);
        return await execution.ConfigureAwait(false);
    }
}
