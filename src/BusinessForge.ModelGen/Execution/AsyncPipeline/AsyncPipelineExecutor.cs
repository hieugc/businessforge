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
        var stages = AsyncPipelinePlanner.Partition(graph, maxDegree);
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

        var maxAttempts = 1 + Math.Clamp(node.RetryCount, 0, 5);
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var attemptCts = node.TimeoutMs > 0
                ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
                : null;
            if (attemptCts is not null)
                attemptCts.CancelAfter(TimeSpan.FromMilliseconds(node.TimeoutMs));
            var effectiveToken = attemptCts?.Token ?? cancellationToken;
            try
            {
                var execution = executor.ExecuteAsync(node.Id, dependencies, effectiveToken)
                    ?? throw new InvalidOperationException("Execution adapter returned a null task for node " + node.Id);
                return await execution.ConfigureAwait(false);
            }
            catch (Exception) when (attempt < maxAttempts && !cancellationToken.IsCancellationRequested)
            {
                if (node.RetryDelayMs > 0)
                    await Task.Delay(Math.Min(node.RetryDelayMs, 5000), cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
