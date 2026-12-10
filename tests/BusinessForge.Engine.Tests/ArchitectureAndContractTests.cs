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
    public void TaskRegistry_UsesValidContractsAndAcyclicDependencies()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "tasks/tasks.json")));
        var tasks = doc.RootElement.GetProperty("tasks").EnumerateArray().ToList();
        tasks.Should().NotBeEmpty();
        string[] statuses = ["TODO", "IN_PROGRESS", "BLOCKED", "DONE"];
        doc.RootElement.GetProperty("statusCodes").EnumerateArray().Select(v => v.GetString())
            .Should().BeEquivalentTo(statuses);
        var ids = tasks.Select(task => task.GetProperty("id").GetString()!).ToArray();
        ids.Should().OnlyHaveUniqueItems();
        var graph = tasks.ToDictionary(task => task.GetProperty("id").GetString()!, task =>
            (Status: task.GetProperty("status").GetString(),
                Dependencies: task.GetProperty("depends_on").EnumerateArray().Select(id => id.GetString()!).ToArray(),
                Contract: task.GetProperty("implementation").GetProperty("contract").GetString()), StringComparer.Ordinal);
        foreach (var (id, entry) in graph)
        {
            id.Should().NotBeNullOrWhiteSpace();
            entry.Status.Should().BeOneOf(statuses);
            entry.Contract.Should().NotBeNullOrWhiteSpace();
            var file = entry.Contract!.Split('#', 2)[0];
            var path = Path.GetFullPath(file, RepoRoot);
            var relative = Path.GetRelativePath(RepoRoot, path);
            Assert.False(Path.IsPathRooted(file) || relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
            Assert.True(File.Exists(path), $"Task {id} refers to missing contract {file}.");
            entry.Dependencies.Should().OnlyHaveUniqueItems();
            foreach (var dependency in entry.Dependencies)
            {
                Assert.True(graph.ContainsKey(dependency), $"Task {id} depends on unknown task {dependency}.");
                if (entry.Status == "DONE")
                    graph[dependency].Status.Should().Be("DONE", "completed task {0} depends on {1}", id, dependency);
            }
        }

        var pending = ids.ToHashSet(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (pending.Count > 0)
        {
            var next = pending.Where(id => graph[id].Dependencies.All(visited.Contains)).ToArray();
            Assert.True(next.Length > 0, $"Task dependency cycle among {string.Join(", ", pending)}.");
            pending.ExceptWith(next);
            visited.UnionWith(next);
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
