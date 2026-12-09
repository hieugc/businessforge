using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BusinessForge.Engine.Quality;
using BusinessForge.Engine.Registry;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class QualityAndRegistryTests
{
    [Fact]
    public void SourceSizeChecker_CountsCSharpCommentsAndStringsAccurately()
    {
        var source = """
            // comment
            /* multi
               line */
            public class Demo
            {
                public string A => "// not a comment";
            }
            """;
        var count = SourceSizeChecker.CountLines("Demo.cs", Encoding.UTF8.GetBytes(source));
        count.Should().Be(4);
    }

    [Fact]
    public void ScopePlanner_ClassifiesDocsQualityAndStudioSlicesDeterministically()
    {
        ScopePlanner.ClassifyLocal(["docs/README.md", "tasks/tasks.json"]).Mode.Should().Be("docs");
        ScopePlanner.ClassifyLocal([".githooks/pre-push"]).Mode.Should().Be("quality");
        ScopePlanner.ClassifyLocal(["src/BusinessForge.Studio/src/features/generation/Api.ts"]).Mode.Should().Be("studio");
        ScopePlanner.ClassifyLocal(["src/BusinessForge.ControlApi/Program.cs"]).Mode.Should().Be("full");
        ScopePlanner.ClassifyStudio(["src/BusinessForge.Studio/tests/workbench/model-draft.test.mjs"])
            .Features.Should().Equal("studio-model");
        ScopePlanner.ClassifyStudio(["src/BusinessForge.Studio/tests/generation/generation-api.test.mjs"])
            .Features.Should().Equal("studio-generation");
        ScopePlanner.ClassifyStudio(["src/BusinessForge.Studio/tests/shared-ui/shared-ui.test.mjs"])
            .Mode.Should().Be("full");
    }

    [Fact]
    public void ModelRegistryCli_AddsEntitiesFieldsEnumsAndValueTypes()
    {
        var manifest = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["project"] = "demo",
            ["types"] = new JsonArray(),
            ["entities"] = new JsonArray()
        };

        ModelRegistryCli.AddEntity(manifest, "Order");
        ModelRegistryCli.AddEnum(manifest, "OrderStatus", ["Draft", "Submitted"], "enum");
        ModelRegistryCli.AddValueType(manifest, "OrderCode", "string");
        ModelRegistryCli.AddField(manifest, "Order", "Total", "decimal", required: true, precision: 18, scale: 2);
        ModelRegistryCli.AddField(manifest, "Order", "Status", "OrderStatus", required: true);

        var fields = manifest["entities"]![0]!["fields"]!.AsArray();
        fields.Should().HaveCount(3);
    }

    [Fact]
    public void SourceSizeChecker_RejectsFileExceedingLimitWhenNotInLegacy()
    {
        using var policyDoc = JsonDocument.Parse("""{"exceptions":{},"legacy":{},"generated":[]}""");
        var lines = string.Join('\n', Enumerable.Range(1, 405).Select(i => $"var x{i} = {i};"));
        var failures = SourceSizeChecker.Validate(
            policyDoc.RootElement,
            new Dictionary<string, byte[]> { ["src/TooBig.cs"] = Encoding.UTF8.GetBytes(lines) });
        failures.Should().ContainSingle().Which.Should().Contain("405 code lines exceed 400");
    }
}
