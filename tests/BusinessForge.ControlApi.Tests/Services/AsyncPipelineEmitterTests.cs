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

        Assert.Contains("Task.WhenAll(stage0Tasks)", code, StringComparison.Ordinal);
        Assert.Contains("results[\"read-a\"] = stage0Results[0];", code, StringComparison.Ordinal);
        Assert.Contains("results[\"read-b\"] = stage0Results[1];", code, StringComparison.Ordinal);
        Assert.Contains("results[\"save\"] = await _executor.ExecuteAsync", code, StringComparison.Ordinal);
        Assert.True(
            code.IndexOf("Task.WhenAll(stage0Tasks)", StringComparison.Ordinal) <
            code.IndexOf("results[\"save\"] = await", StringComparison.Ordinal));
        Assert.Contains("cancellationToken", code, StringComparison.Ordinal);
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
    public void Read_nodes_require_an_explicit_db_context_identity()
    {
        var graph = new[]
        {
            new AsyncPipelineNode("read", AsyncPipelineOperationKind.Read, Array.Empty<string>(), null)
        };

        Assert.Throws<InvalidOperationException>(() => AsyncPipelineEmitter.Partition(graph));
    }
}
