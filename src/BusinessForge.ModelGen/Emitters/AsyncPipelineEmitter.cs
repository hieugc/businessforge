using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Emits an awaited C# handler from a validated execution graph.</summary>
public static class AsyncPipelineEmitter
{
    private static readonly Regex IdentifierPattern = new(
        @"^[A-Za-z_][A-Za-z0-9_]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Keep the existing entry point for callers; stage planning is shared with direct execution.
    public static IReadOnlyList<AsyncPipelineStage> Partition(
        IReadOnlyList<AsyncPipelineNode> graph,
        int maxDegree = 4) => AsyncPipelinePlanner.Partition(graph, maxDegree);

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
