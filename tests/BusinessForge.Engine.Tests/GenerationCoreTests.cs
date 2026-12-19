using System.Text.Json.Nodes;
using BusinessForge.Engine.Generation;
using BusinessForge.Engine.Generation.Emitters;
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

    [Fact]
    public void ValidatedCreateEmitter_SupportsNonCustomerEntityWithUniqueAndDateTimeFields()
    {
        var ir = new JsonObject
        {
            ["projectId"] = "procurement",
            ["entities"] = new JsonArray
            {
                new JsonObject
                {
                    ["name"] = "Supplier",
                    ["primaryKey"] = "Id",
                    ["fields"] = new JsonArray
                    {
                        new JsonObject { ["name"] = "Id", ["type"] = "uuid", ["required"] = true },
                        new JsonObject { ["name"] = "Code", ["type"] = "string", ["required"] = true, ["unique"] = true },
                        new JsonObject { ["name"] = "RegisteredAt", ["type"] = "datetime", ["required"] = true }
                    }
                }
            },
            ["features"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "SUP.SUPPLIERS.CREATE",
                    ["name"] = "CreateSupplier",
                    ["entityId"] = "Supplier",
                    ["kind"] = "crud",
                    ["implementation"] = "generated",
                    ["sideEffect"] = "write",
                    ["scope"] = "workspace",
                    ["steps"] = new JsonArray("authorize", "validate", "create"),
                    ["input"] = new JsonArray
                    {
                        new JsonObject { ["name"] = "code", ["typeRef"] = "string", ["required"] = true },
                        new JsonObject { ["name"] = "registeredAt", ["typeRef"] = "datetime", ["required"] = true }
                    },
                    ["output"] = new JsonArray(new JsonObject { ["typeRef"] = "Supplier", ["required"] = true }),
                    ["api"] = new JsonObject { ["method"] = "POST", ["path"] = "/api/suppliers", ["operationId"] = "supplier_create" }
                }
            },
            ["rules"] = new JsonArray
            {
                new JsonObject { ["id"] = "Supplier_Code_REQUIRED", ["entityId"] = "Supplier", ["fieldName"] = "Code", ["fieldType"] = "string", ["kind"] = "required" },
                new JsonObject { ["id"] = "Supplier_Code_UNIQUE", ["entityId"] = "Supplier", ["fieldName"] = "Code", ["fieldType"] = "string", ["kind"] = "unique", ["validatorTarget"] = "databaseUnique", ["constraintName"] = "UX_Supplier_Code", ["errorCode"] = "Supplier_Code_DUPLICATE", ["message"] = "Code must be unique" },
                new JsonObject { ["id"] = "Supplier_RegisteredAt_REQUIRED", ["entityId"] = "Supplier", ["fieldName"] = "RegisteredAt", ["fieldType"] = "datetime", ["kind"] = "required" }
            },
            ["permissions"] = new JsonArray
            {
                new JsonObject
                {
                    ["roleId"] = "Editor",
                    ["grants"] = new JsonArray
                    {
                        new JsonObject { ["featureId"] = "SUP.SUPPLIERS.CREATE", ["action"] = "Create", ["scopeKind"] = "workspace" }
                    }
                }
            }
        };

        var queries = new List<JsonObject>
        {
            new()
            {
                ["entity"] = "Supplier",
                ["path"] = "/api/suppliers",
                ["operationId"] = "supplier_list",
                ["workspaceRoles"] = new JsonArray("Editor")
            }
        };

        var creates = ValidatedCreateEmitter.CompileCreates(ir, queries, []);
        creates.Should().HaveCount(1);
        var requests = string.Join("\n", ValidatedCreateEmitter.EmitCreateRequests(creates));
        requests.Should().Contain("string? Code").And.Contain("DateTimeOffset? RegisteredAt");
        var lines = string.Join("\n", ValidatedCreateEmitter.EmitCreateLines(ir, creates));
        lines.Should().Contain("ToUniversalTime()").And.Contain("UX_Supplier_Code");
    }
}
