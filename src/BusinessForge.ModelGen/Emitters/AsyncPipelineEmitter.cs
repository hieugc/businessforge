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
    /// field named _executor. Generated handlers use the same scheduler as direct execution.
    /// </summary>
    public static string EmitAwaitedHandler(
        string handlerName,
        IReadOnlyList<AsyncPipelineNode> graph,
        int maxDegree = 4)
    {
        if (string.IsNullOrWhiteSpace(handlerName) || !IdentifierPattern.IsMatch(handlerName))
            throw new ArgumentException("Handler name must be a valid C# identifier.", nameof(handlerName));

        Partition(graph, maxDegree);
        var builder = new StringBuilder();
        builder.AppendLine(
            $"public global::System.Threading.Tasks.Task<global::System.Collections.Generic.IReadOnlyDictionary<string, object?>> {handlerName}Async(global::System.Threading.CancellationToken cancellationToken)");
        builder.AppendLine("{");
        builder.AppendLine("    var nodes = new global::AsyncPipelineNode[]");
        builder.AppendLine("    {");
        foreach (var node in graph.OrderBy(node => node.Id, StringComparer.Ordinal))
        {
            var dependencies = string.Join(", ", node.DependsOn.Order(StringComparer.Ordinal)
                .Select(id => JsonSerializer.Serialize(id)));
            builder.AppendLine(
                $"        new({JsonSerializer.Serialize(node.Id)}, global::AsyncPipelineOperationKind.{node.Kind}, new string[] {{ {dependencies} }}, {JsonSerializer.Serialize(node.DbContextKey)}),");
        }
        builder.AppendLine("    };");
        builder.AppendLine($"    return global::AsyncPipelineExecutor.ExecuteAsync(nodes, _executor, {maxDegree}, cancellationToken);");
        builder.AppendLine("}");
        return builder.ToString();
    }
}
