using System.Text.Json;
using System.Text.Json.Nodes;
using BusinessForge.Engine.Generation;
using BusinessForge.Engine.Registry;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed partial class ArchitectureAndContractTests
{
    private static string RepoRoot => TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());

    [Fact]
    public void Solution_ContainsAllPlatformProjectsAndGlobalSdkIsPinned()
    {
        var slnx = File.ReadAllText(Path.Combine(RepoRoot, "BusinessForge.slnx"));
        foreach (var proj in new[]
        {
            "BusinessForge.Domain.csproj",
            "BusinessForge.Application.csproj",
            "BusinessForge.Infrastructure.csproj",
            "BusinessForge.GeneratedModels.csproj",
            "BusinessForge.ModelGen.csproj",
            "BusinessForge.ControlApi.csproj",
            "BusinessForge.Engine.csproj"
        })
        {
            slnx.Should().Contain(proj);
        }

        using var globalDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "global.json")));
        var sdk = globalDoc.RootElement.GetProperty("sdk").GetProperty("version").GetString();
        var lockText = File.ReadAllText(Path.Combine(RepoRoot, "business/architecture/toolchain.lock")).Trim();
        lockText.Should().StartWith($"dotnet-sdk:{sdk};");
    }

    [Fact]
    public void ModelGenEntryPoint_DoesNotEmbedJsonDocumentParsingDirectly()
    {
        var entry = File.ReadAllText(Path.Combine(RepoRoot, "src/BusinessForge.ModelGen/Program.cs"));
        entry.Should().NotContain("JsonDocument");
    }

    [Fact]
    public void TaskRegistry_AllTasksAreDoneWithValidContracts()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "tasks/tasks.json")));
        var tasks = doc.RootElement.GetProperty("tasks").EnumerateArray().ToList();
        tasks.Should().NotBeEmpty();
        foreach (var t in tasks)
        {
            t.GetProperty("status").GetString().Should().Be("DONE");
            t.GetProperty("implementation").GetProperty("contract").GetString().Should().NotBeNullOrWhiteSpace();
        }
    }

    [Theory]
    [InlineData("crm")]
    [InlineData("inventory")]
    [InlineData("hrm")]
    public void ReferenceManifests_PassModelGenValidationPlanIrEfAndInspection(string project)
    {
        var runner = new BoundedProcessRunner();
        var modelGenProj = Path.Combine(RepoRoot, "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj");
        var schema = Path.Combine(RepoRoot, "business/schema/project-manifest-v1.schema.json");
        var profile = Path.Combine(RepoRoot, "business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json");

        var tmp = Directory.CreateTempSubdirectory("bf-contract-");
        try
        {
            var inputDir = Path.Combine(tmp.FullName, "input");
            Directory.CreateDirectory(inputDir);
            File.Copy(Path.Combine(RepoRoot, $"business/projects/{project}.json"), Path.Combine(inputDir, $"{project}.json"));

            var planRes = runner.Run("dotnet", [
                "run", "--no-build", "--configuration", "Release", "--project", modelGenProj, "--",
                "--schema", schema, "--input", inputDir, "--validate-only", "true", "--plan-preview", profile
            ], RepoRoot, RepoRoot);
            planRes.ExitCode.Should().Be(0, planRes.Stderr);
            var planArr = JsonNode.Parse(planRes.Stdout)!.AsArray();
            planArr[0]!["plan"]!["projectId"]!.GetValue<string>().Should().Be(project);

            var irRes = runner.Run("dotnet", [
                "run", "--no-build", "--configuration", "Release", "--project", modelGenProj, "--",
                "--schema", schema, "--input", inputDir, "--validate-only", "true", "--ir-preview", "true"
            ], RepoRoot, RepoRoot);
            irRes.ExitCode.Should().Be(0, irRes.Stderr);
            JsonNode.Parse(irRes.Stdout)!.AsArray()[0]!["ir"]!["projectId"]!.GetValue<string>().Should().Be(project);

            var efRes = runner.Run("dotnet", [
                "run", "--no-build", "--configuration", "Release", "--project", modelGenProj, "--",
                "--schema", schema, "--input", inputDir, "--validate-only", "true", "--ef-preview", "true"
            ], RepoRoot, RepoRoot);
            efRes.ExitCode.Should().Be(0, efRes.Stderr);
            JsonNode.Parse(efRes.Stdout)!.AsArray()[0]!["source"]!.GetValue<string>().Should().Contain("DbContext");
        }
        finally { tmp.Delete(recursive: true); }
    }
}
