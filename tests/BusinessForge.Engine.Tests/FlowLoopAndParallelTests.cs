using System.Text.Json;
using BusinessForge.ModelGen.Execution.AsyncPipeline;
using BusinessForge.ModelGen.Execution.Contracts;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class FlowLoopAndParallelTests
{
    [Fact]
    public void FlowSimulator_Executes_Parallel_Join_And_While_DoWhile_Operators()
    {
        var manifest = JsonDocument.Parse("""
        {
          "businessFlows": [
            {
              "id": "FLOW.PARALLEL.01",
              "version": "1.1",
              "inputs": [],
              "nodes": [
                { "id": "start", "operator": "start" },
                { "id": "par", "operator": "parallel", "join": "join" },
                { "id": "b1", "operator": "noop" },
                { "id": "b2", "operator": "noop" },
                { "id": "join", "operator": "join" },
                { "id": "end", "operator": "end" }
              ],
              "edges": [
                { "id": "e1", "from": "start", "to": "par", "branch": "next" },
                { "id": "e2", "from": "par", "to": "b1", "branch": "parallel" },
                { "id": "e3", "from": "par", "to": "b2", "branch": "parallel" },
                { "id": "e4", "from": "b1", "to": "join", "branch": "next" },
                { "id": "e5", "from": "b2", "to": "join", "branch": "next" },
                { "id": "e6", "from": "join", "to": "end", "branch": "next" }
              ]
            },
            {
              "id": "FLOW.DOWHILE.01",
              "version": "1.0",
              "inputs": [{ "id": "flag", "type": "bool" }],
              "nodes": [
                { "id": "start", "operator": "start" },
                { "id": "loop", "operator": "doWhile", "input": "flag" },
                { "id": "step", "operator": "noop" },
                { "id": "end", "operator": "end" }
              ],
              "edges": [
                { "id": "l1", "from": "start", "to": "loop", "branch": "next" },
                { "id": "l2", "from": "loop", "to": "step", "branch": "body" },
                { "id": "l3", "from": "step", "to": "end", "branch": "next" },
                { "id": "l4", "from": "loop", "to": "end", "branch": "exit" }
              ]
            }
          ]
        }
        """).RootElement;

        var registry = FeatureMethodRegistry.Build([], []);
        var flows = FlowContractBinder.Bind(manifest, registry);
        Assert.NotNull(flows);
        Assert.Equal(2, flows.Count);

        var parSim = FlowSimulator.Run(flows[1], JsonDocument.Parse("{}").RootElement, 32);
        Assert.Equal("Completed", parSim.Status);
        Assert.Contains(parSim.Trace, t => t.NodeId == "b1");
        Assert.Contains(parSim.Trace, t => t.NodeId == "b2");
        Assert.Contains(parSim.Trace, t => t.NodeId == "join");

        var doWhileSim = FlowSimulator.Run(flows[0], JsonDocument.Parse("{\"flag\":false}").RootElement, 32);
        Assert.Equal("Completed", doWhileSim.Status);
        Assert.Contains(doWhileSim.Trace, t => t.NodeId == "loop" && t.Operator == "doWhile");
        Assert.Contains(doWhileSim.Trace, t => t.NodeId == "step");
    }

    private sealed class StubNodeExecutor(Func<string, CancellationToken, Task<object?>> fn) : IAsyncExecutionNodeExecutor
    {
        public Task<object?> ExecuteAsync(string nodeId, IReadOnlyDictionary<string, object?> dependencyResults, CancellationToken cancellationToken)
            => fn(nodeId, cancellationToken);
    }

    [Fact]
    public async Task AsyncPipelineExecutor_Retries_Transient_Failure_And_Enforces_Timeout()
    {
        var attempts = 0;
        var retryGraph = new[]
        {
            new AsyncPipelineNode("n1", AsyncPipelineOperationKind.Read, [], "ambient", RetryCount: 2, RetryDelayMs: 5, TimeoutMs: 1000)
        };
        var results = await AsyncPipelineExecutor.ExecuteAsync(
            retryGraph,
            new StubNodeExecutor((_, _) =>
            {
                attempts++;
                if (attempts < 3) throw new InvalidOperationException("transient");
                return Task.FromResult<object?>("ok");
            }));
        Assert.Equal(3, attempts);
        Assert.Equal("ok", results["n1"]);

        var timeoutGraph = new[]
        {
            new AsyncPipelineNode("slow", AsyncPipelineOperationKind.Read, [], "ambient", RetryCount: 0, RetryDelayMs: 0, TimeoutMs: 25)
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AsyncPipelineExecutor.ExecuteAsync(
                timeoutGraph,
                new StubNodeExecutor(async (_, ct) =>
                {
                    await Task.Delay(500, ct);
                    return "never";
                })));

        // Multi-iteration while loop: 0 iterations (false), 3 iterations ([true, true, true, false])
        var whileManifest = JsonDocument.Parse("""
        {
          "businessFlows": [
            {
              "id": "FLOW.WHILE.MULTI",
              "version": "1.0",
              "inputs": [{ "id": "flag", "type": "bool" }],
              "nodes": [
                { "id": "start", "operator": "start" },
                { "id": "wloop", "operator": "while", "input": "flag" },
                { "id": "step", "operator": "noop" },
                { "id": "end", "operator": "end" }
              ],
              "edges": [
                { "id": "w1", "from": "start", "to": "wloop", "branch": "next" },
                { "id": "w2", "from": "wloop", "to": "step", "branch": "body" },
                { "id": "w3", "from": "step", "to": "end", "branch": "next" },
                { "id": "w4", "from": "wloop", "to": "end", "branch": "exit" }
              ]
            }
          ]
        }
        """).RootElement;
        var wFlows = FlowContractBinder.Bind(whileManifest, FeatureMethodRegistry.Build([], []));
        var zeroIter = FlowSimulator.Run(wFlows[0], JsonDocument.Parse("{\"flag\":false}").RootElement, 32);
        Assert.Equal("Completed", zeroIter.Status);
        Assert.DoesNotContain(zeroIter.Trace, t => t.NodeId == "step");

        var multiIter = FlowSimulator.Run(
            wFlows[0],
            JsonDocument.Parse("{\"flag\":true}").RootElement,
            64,
            default,
            JsonDocument.Parse("{\"wloop\":[true,true,true,false]}").RootElement);
        Assert.Equal("Completed", multiIter.Status);
        Assert.Equal(3, multiIter.Trace.Count(t => t.NodeId == "step"));
    }
}
