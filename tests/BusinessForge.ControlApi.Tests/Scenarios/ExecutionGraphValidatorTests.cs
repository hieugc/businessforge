using BusinessForge.ModelGen.Execution.Contracts;
using BusinessForge.ModelGen.Execution.Graph;

namespace BusinessForge.ControlApi.Tests.Scenarios;

public sealed class ExecutionGraphValidatorTests
{
    private const string Version = "1.0.0";
    private static readonly CallableParameterDescriptor Name = new("name", "Name", "string", true, false);
    private static readonly CallableDescriptor Read = new("Get.Name", "method", Version, [], [Name],
        true, "read", "workspace", "custom", "GetName", "definition");
    private static readonly CallableDescriptor Write = new("Store.Name", "method", Version, [Name], [],
        true, "write", "workspace", "custom", "StoreName", "definition");
    private readonly IExecutionGraphValidator _validator = new ExecutionGraphValidator(
        FeatureMethodRegistry.Build([], [Read, Write]));

    [Fact]
    public void Typed_dependency_and_effect_plan_is_stable_across_input_order()
    {
        var flow = new BusinessFlow("case", "1.0", [],
            [Node("entry", "start"), Call("reader", Read), Call("writer", Write, [new("name", "name", "reader")]), Node("end", "end")],
            [Edge("z", "writer", "end"), Edge("x", "entry", "reader"), Edge("y", "reader", "writer")]);
        var first = _validator.Validate(flow);
        var second = _validator.Validate(flow with { Nodes = flow.Nodes.Reverse().ToArray(), Edges = flow.Edges.Reverse().ToArray() });
        Assert.Empty(first.Diagnostics);
        Assert.Empty(second.Diagnostics);
        var graph = Assert.IsType<ValidatedGraph>(first.Graph);
        Assert.Equal(new[] { "entry", "reader", "writer", "end" }, graph.OrderedNodeIds);
        Assert.Equal(graph.OrderedNodeIds, second.Graph!.OrderedNodeIds);
        Assert.Equal(new[] { "reader" }, graph.DependenciesByNode["writer"]);
        Assert.Collection(graph.InputPorts, input =>
        {
            Assert.Equal("writer", input.NodeId);
            Assert.Equal("reader", input.ProducerNodeId);
            Assert.Equal("string", input.TypeRef);
        });
        Assert.Empty(graph.WriteSetsByNode["reader"]);
        Assert.Equal("*", Assert.Single(graph.WriteSetsByNode["writer"]));
    }

    [Fact]
    public void Branch_bypass_and_full_cycle_have_typed_diagnostics()
    {
        var nodes = new[] { Node("entry", "start"), new FlowNode("condition", "if", "allowed", null, null, null),
            Call("reader", Read), Call("writer", Write, [new("name", "name", "reader")]), Node("end", "end") };
        var flow = new BusinessFlow("case", "1.0", [new FlowInput("allowed", "bool")], nodes,
            [Edge("a", "entry", "condition"), Edge("b", "condition", "reader", "true"),
             Edge("c", "condition", "writer", "false"), Edge("d", "reader", "writer"), Edge("e", "writer", "end")]);
        var bypass = Assert.Single(_validator.Validate(flow).Diagnostics);
        Assert.Equal("FLOW_PORT_NOT_DOMINATED", bypass.Code);
        Assert.Equal("writer", bypass.RefId);

        var cycleFlow = flow with { Edges = flow.Edges.Take(4).Append(Edge("e", "writer", "reader")).ToArray() };
        var cycle = Assert.Single(_validator.Validate(cycleFlow).Diagnostics);
        Assert.Equal("FLOW_DEPENDENCY_CYCLE", cycle.Code);
        Assert.Contains("reader -> writer -> reader", cycle.Detail);

        var missing = flow with { Edges = flow.Edges.Take(4).Append(Edge("e", "writer", "missing")).ToArray() };
        Assert.Equal("FLOW_DANGLING_EDGE", Assert.Single(_validator.Validate(missing).Diagnostics).Code);
    }

    private static FlowNode Node(string id, string op) => new(id, op, null, null, null, null);
    private static FlowNode Call(string id, CallableDescriptor call, IReadOnlyList<FlowBinding>? bindings = null) =>
        new(id, "executeMethod", null, new(call.Id, call.Version, call.Kind, call.Input, call.Output), bindings, null);
    private static FlowEdge Edge(string id, string from, string to, string branch = "next") => new(id, from, to, branch, null);
}
