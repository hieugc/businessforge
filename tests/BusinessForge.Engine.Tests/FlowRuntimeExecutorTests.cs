using BusinessForge.ModelGen.Execution;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class FlowRuntimeExecutorTests
{
    [Fact]
    public void Simulate_EvaluatesIfExpression_AndStopsInfiniteWhileAtMaxIterations()
    {
        var executor = new FlowRuntimeExecutor();

        var ifGraph = new FlowGraphInput(
            [
                new FlowNodeInput("s", "Start", "Start", null),
                new FlowNodeInput("if1", "If", "Check", "TongTien > 10000000"),
                new FlowNodeInput("e1", "End", "High", null),
                new FlowNodeInput("e2", "End", "Low", null),
            ],
            [
                new FlowEdgeInput("c1", "s", "if1", null),
                new FlowEdgeInput("c2", "if1", "e1", "true"),
                new FlowEdgeInput("c3", "if1", "e2", "false"),
            ]);

        var high = executor.Simulate(ifGraph, new Dictionary<string, object?> { ["TongTien"] = 15000000 });
        Assert.Equal("Completed", high.Status);
        Assert.Equal("true", high.BranchTaken);
        Assert.Equal(["s", "if1", "e1"], high.Trace);

        var loopGraph = new FlowGraphInput(
            [
                new FlowNodeInput("s", "Start", "Start", null),
                new FlowNodeInput("w1", "While", "Loop", "keepRunning"),
                new FlowNodeInput("e1", "End", "Done", null),
            ],
            [
                new FlowEdgeInput("c1", "s", "w1", null),
                new FlowEdgeInput("c2", "w1", "w1", "true"),
                new FlowEdgeInput("c3", "w1", "e1", "false"),
            ]);

        var loopResult = executor.Simulate(
            loopGraph,
            new Dictionary<string, object?> { ["keepRunning"] = true },
            maxIterations: 5);
        Assert.Equal("Failed", loopResult.Status);
        Assert.Equal("LOOP_LIMIT_EXCEEDED", loopResult.ErrorCode);

        var unsupportedGraph = new FlowGraphInput(
            [
                new FlowNodeInput("s", "Start", "Start", null),
                new FlowNodeInput("u1", "ParallelGateway", "Fork", null),
                new FlowNodeInput("e1", "End", "Done", null),
            ],
            [
                new FlowEdgeInput("c1", "s", "u1", null),
                new FlowEdgeInput("c2", "u1", "e1", null),
            ]);
        var blocked = executor.Simulate(unsupportedGraph, new Dictionary<string, object?>());
        Assert.Equal("Blocked", blocked.Status);
        Assert.Equal("UNSUPPORTED_OPERATOR", blocked.ErrorCode);
    }
}
