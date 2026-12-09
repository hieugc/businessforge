using System.Text.RegularExpressions;

// Plan once with the same dependency rules for emitted handlers and direct execution.
internal static class AsyncPipelinePlanner
{
    private static readonly Regex NodeIdPattern = new(
        @"^[A-Za-z][A-Za-z0-9_.-]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    internal static IReadOnlyList<AsyncPipelineStage> Partition(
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
}
