using System.Text.Json.Nodes;
using BusinessForge.Engine.Generation;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class GenerationCoreTests
{
    [Fact]
    public void RuntimeTypes_MapsPrimitivesAndCustomTypesDeterministically()
    {
        var ir = new JsonObject
        {
            ["projectId"] = "crm",
            ["types"] = new JsonArray { new JsonObject { ["name"] = "LeadStatus" } },
            ["entities"] = new JsonArray { new JsonObject { ["name"] = "Lead" } }
        };

        RuntimeTypes.CSharpType("uuid", ir).Should().Be("Guid");
        RuntimeTypes.CSharpType("decimal", ir).Should().Be("decimal");
        RuntimeTypes.CSharpType("LeadStatus", ir).Should().Be("CrmLeadStatus");
        RuntimeTypes.CSharpType("Lead", ir).Should().Be("CrmLead");
        Assert.Throws<InvalidOperationException>(() => RuntimeTypes.CSharpType("Unknown", ir));
    }

    [Fact]
    public void ExecutionGraph_OrdersStepsDeterministicallyAndRejectsCycles()
    {
        var steps = new JsonArray
        {
            new JsonObject { ["id"] = "b", ["dependsOn"] = new JsonArray("a") },
            new JsonObject { ["id"] = "a", ["dependsOn"] = new JsonArray() }
        };
        ExecutionGraph.TopologicalOrder(steps).Select(s => s["id"]!.GetValue<string>()).Should().Equal("a", "b");

        var cyclic = new JsonArray
        {
            new JsonObject { ["id"] = "a", ["dependsOn"] = new JsonArray("b") },
            new JsonObject { ["id"] = "b", ["dependsOn"] = new JsonArray("a") }
        };
        Assert.Throws<InvalidOperationException>(() => ExecutionGraph.TopologicalOrder(cyclic));
    }

    [Fact]
    public void BoundedProcessRunner_RejectsDisallowedCommandsAndNulArgs()
    {
        var runner = new BoundedProcessRunner();
        var tmp = Path.GetTempPath();
        Assert.Throws<InvalidOperationException>(() => runner.Run("bash", ["-c", "echo hi"], tmp, tmp));
        Assert.Throws<InvalidOperationException>(() => runner.Run("dotnet", ["--info\0"], tmp, tmp));
    }
}
