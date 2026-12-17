using System.Text.Json;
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
}
