using Xunit;

public sealed class AsyncPipelineEmitterTests
{
    private static AsyncPipelineNode Read(string id, string context, params string[] dependencies) =>
        new(id, AsyncPipelineOperationKind.Read, dependencies, context);

    private static AsyncPipelineNode Write(string id, params string[] dependencies) =>
        new(id, AsyncPipelineOperationKind.Write, dependencies);

    [Fact]
    public void Independent_reads_with_distinct_db_contexts_share_a_bounded_parallel_stage()
    {
        var graph = new[]
        {
            Read("crm-leads", "leads-context"),
            Read("crm-contacts", "contacts-context"),
            Write("save-assignment", "crm-leads", "crm-contacts")
        };

        var stages = AsyncPipelineEmitter.Partition(graph, maxDegree: 2);

        Assert.Equal(2, stages.Count);
        Assert.Equal("parallel", stages[0].Mode);
        Assert.Equal(2, stages[0].MaxDegree);
        Assert.Equal(new[] { "crm-contacts", "crm-leads" }, stages[0].NodeIds);
        Assert.Equal("sequential", stages[1].Mode);
        Assert.Equal(new[] { "save-assignment" }, stages[1].NodeIds);
    }

    [Fact]
    public void Reads_that_share_a_db_context_are_never_scheduled_in_parallel()
    {
        var graph = new[]
        {
            Read("read-a", "shared-context"),
            Read("read-b", "shared-context")
        };

        var stages = AsyncPipelineEmitter.Partition(graph);

        Assert.Equal(2, stages.Count);
        Assert.All(stages, stage => Assert.Equal("sequential", stage.Mode));
    }

    [Fact]
    public void Emitted_handler_awaits_all_reads_before_write_and_maps_results_by_node_id()
    {
        var graph = new[]
        {
            Read("read-b", "context-b"),
            Read("read-a", "context-a"),
            Write("save", "read-a", "read-b")
        };

        var code = AsyncPipelineEmitter.EmitAwaitedHandler("AssignLead", graph);

        Assert.Contains("Task.WhenAll(stage0Tasks)", code);
        Assert.Contains("results[\"read-a\"] = stage0Results[0];", code);
        Assert.Contains("results[\"read-b\"] = stage0Results[1];", code);
        Assert.Contains("results[\"save\"] = await _executor.ExecuteAsync", code);
        Assert.True(
            code.IndexOf("Task.WhenAll(stage0Tasks)") <
            code.IndexOf("results[\"save\"] = await"));
        Assert.Contains("cancellationToken", code);
    }

    [Fact]
    public void Missing_dependencies_and_cycles_fail_closed()
    {
        Assert.Throws<InvalidOperationException>(() =>
            AsyncPipelineEmitter.Partition(new[] { Read("orphan", "ctx", "missing") }));

        Assert.Throws<InvalidOperationException>(() =>
            AsyncPipelineEmitter.Partition(new[]
            {
                Read("a", "ctx-a", "b"),
                Read("b", "ctx-b", "a")
            }));
    }

    [Fact]
    public void Invalid_concurrency_and_handler_identifiers_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AsyncPipelineEmitter.Partition(new[] { Read("a", "ctx-a") }, maxDegree: 0));

        Assert.Throws<ArgumentException>(() =>
            AsyncPipelineEmitter.EmitAwaitedHandler("Assign Lead", new[] { Read("a", "ctx-a") }));
    }

    [Fact]
    public async Task Runtime_overlaps_independent_reads_and_waits_for_both_before_write()
    {
        var graph = new[]
        {
            Read("read-a", "context-a"),
            Read("read-b", "context-b"),
            Write("save", "read-a", "read-b")
        };
        var bothReadsStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseReads = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        var finished = 0;
        var saveCalls = 0;
        var executor = new DelegateExecutor(async (id, dependencies, cancellationToken) =>
        {
            if (id.StartsWith("read-"))
            {
                if (Interlocked.Increment(ref started) == 2)
                    bothReadsStarted.TrySetResult(true);
                await releaseReads.Task.WaitAsync(cancellationToken);
                Interlocked.Increment(ref finished);
                return id;
            }

            Interlocked.Increment(ref saveCalls);
            Assert.Equal(2, Volatile.Read(ref finished));
            Assert.Equal("read-a", dependencies["read-a"]);
            Assert.Equal("read-b", dependencies["read-b"]);
            return "saved";
        });

        var execution = AsyncPipelineExecutor.ExecuteAsync(graph, executor, maxDegree: 2);
        await bothReadsStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(0, Volatile.Read(ref saveCalls));
        releaseReads.TrySetResult(true);

        var result = await execution;

        Assert.Equal(1, saveCalls);
        Assert.Equal("saved", result["save"]);
    }

    [Fact]
    public async Task Cancelling_parallel_reads_prevents_dependent_write_from_running()
    {
        var graph = new[]
        {
            Read("read-a", "context-a"),
            Read("read-b", "context-b"),
            Write("save", "read-a", "read-b")
        };
        var bothReadsStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        var saveCalls = 0;
        var executor = new DelegateExecutor(async (id, dependencies, cancellationToken) =>
        {
            if (id.StartsWith("read-"))
            {
                if (Interlocked.Increment(ref started) == 2)
                    bothReadsStarted.TrySetResult(true);
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            Interlocked.Increment(ref saveCalls);
            return "unexpected";
        });
        using var cancellation = new CancellationTokenSource();

        var execution = AsyncPipelineExecutor.ExecuteAsync(graph, executor, maxDegree: 2, cancellationToken: cancellation.Token);
        await bothReadsStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);
        Assert.Equal(0, Volatile.Read(ref saveCalls));
    }

    [Fact]
    public async Task Failed_parallel_read_cancels_sibling_and_prevents_dependent_write()
    {
        var graph = new[]
        {
            Read("read-fail", "context-a"),
            Read("read-wait", "context-b"),
            Write("save", "read-fail", "read-wait")
        };
        var siblingCancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var saveCalls = 0;
        var executor = new DelegateExecutor(async (id, dependencies, cancellationToken) =>
        {
            if (id == "read-fail")
                throw new InvalidOperationException("read failed");

            if (id == "read-wait")
            {
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    siblingCancelled.TrySetResult(true);
                    throw;
                }
            }

            Interlocked.Increment(ref saveCalls);
            return "unexpected";
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AsyncPipelineExecutor.ExecuteAsync(graph, executor, maxDegree: 2));

        Assert.True(siblingCancelled.Task.IsCompleted);
        Assert.Equal(0, Volatile.Read(ref saveCalls));
    }

    [Fact]
    public async Task Runtime_maps_parallel_results_by_node_id_when_completion_order_is_reversed()
    {
        var graph = new[]
        {
            Read("read-a", "context-a"),
            Read("read-b", "context-b"),
            Write("save", "read-a", "read-b")
        };
        var executor = new DelegateExecutor(async (id, dependencies, cancellationToken) =>
        {
            if (id == "read-a")
                await Task.Delay(40, cancellationToken);
            else if (id == "read-b")
                await Task.Delay(5, cancellationToken);
            else
            {
                Assert.Equal("A", dependencies["read-a"]);
                Assert.Equal("B", dependencies["read-b"]);
                return "saved";
            }

            return id == "read-a" ? "A" : "B";
        });

        var result = await AsyncPipelineExecutor.ExecuteAsync(graph, executor, maxDegree: 2);

        Assert.Equal("A", result["read-a"]);
        Assert.Equal("B", result["read-b"]);
        Assert.Equal("saved", result["save"]);
    }

    private sealed class DelegateExecutor(
        Func<string, IReadOnlyDictionary<string, object?>, CancellationToken, Task<object?>> execute)
        : IAsyncExecutionNodeExecutor
    {
        public Task<object?> ExecuteAsync(
            string nodeId,
            IReadOnlyDictionary<string, object?> dependencyResults,
            CancellationToken cancellationToken) =>
            execute(nodeId, dependencyResults, cancellationToken);
    }

    [Fact]
    public void Read_nodes_require_an_explicit_db_context_identity()
    {
        var graph = new[]
        {
            new AsyncPipelineNode("read", AsyncPipelineOperationKind.Read, Array.Empty<string>(), null)
        };

        Assert.Throws<InvalidOperationException>(() => AsyncPipelineEmitter.Partition(graph));
    }
}
