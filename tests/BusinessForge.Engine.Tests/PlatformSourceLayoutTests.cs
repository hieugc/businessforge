using System.Text.Json;
using BusinessForge.Engine.Generation;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed partial class ArchitectureAndContractTests
{
    [Fact]
    public void PlatformScaffold_RequiredFoldersAndEntrypointsExist()
    {
        using var policy = ReadScaffoldPolicy();
        foreach (var group in policy.RootElement.GetProperty("directories").EnumerateObject())
            foreach (var dir in group.Value.EnumerateArray())
                Directory.Exists(Path.Combine(RepoRoot, group.Name, dir.GetString()!))
                    .Should().BeTrue($"the required folder {group.Name}/{dir.GetString()} must exist");

        foreach (var entry in policy.RootElement.GetProperty("activeEntryPoints").EnumerateArray())
            File.Exists(Path.Combine(RepoRoot, entry.GetString()!))
                .Should().BeTrue($"the entry {entry.GetString()} must exist");

        foreach (var file in policy.RootElement.GetProperty("featureFiles").EnumerateArray())
            File.Exists(Path.Combine(RepoRoot, file.GetString()!))
                .Should().BeTrue($"the feature file {file.GetString()} must exist");
    }

    [Fact]
    public void PlatformReleaseReferences_MatchReviewedProjectEdges()
    {
        using var policy = ReadScaffoldPolicy();
        var expected = policy.RootElement.GetProperty("projectReferences");
        var projects = Directory.EnumerateDirectories(Path.Combine(RepoRoot, "src"))
            .SelectMany(dir => Directory.EnumerateFiles(dir, "*.csproj"))
            .ToDictionary(file => Path.GetFileNameWithoutExtension(file)!, StringComparer.Ordinal);
        projects.Keys.Should().BeEquivalentTo(expected.EnumerateObject().Select(p => p.Name));

        // Evaluate the real Release graph, including conditional MSBuild imports.
        var runner = new BoundedProcessRunner();
        foreach (var entry in expected.EnumerateObject())
        {
            var result = runner.Run("dotnet",
                ["msbuild", projects[entry.Name], "-getItem:ProjectReference", "-p:Configuration=Release", "-nologo"],
                RepoRoot, RepoRoot, timeoutSeconds: 45);
            result.ExitCode.Should().Be(0, $"MSBuild must evaluate {entry.Name}: {result.Stderr} {result.Stdout}");
            using var evaluated = JsonDocument.Parse(result.Stdout);
            var items = evaluated.RootElement.GetProperty("Items").GetProperty("ProjectReference").EnumerateArray().ToArray();
            var analyzerReferences = items.Where(item =>
                item.TryGetProperty("ReferenceOutputAssembly", out var referenceOutput) &&
                referenceOutput.GetString() == "false" &&
                item.TryGetProperty("OutputItemType", out var outputType) && outputType.GetString() == "Analyzer").ToList();
            var expectedAnalyzers = entry.Name == "BusinessForge.ControlApi"
                ? new[] { Path.Combine(RepoRoot, "tools/BusinessForge.ArchitectureAnalyzer/BusinessForge.ArchitectureAnalyzer.csproj") }
                : Array.Empty<string>();
            analyzerReferences.Select(item => item.GetProperty("FullPath").GetString())
                .Should().BeEquivalentTo(expectedAnalyzers, "analyzer-only edges must be reviewed too");
            var references = items.Except(analyzerReferences)
                .Select(item => Path.GetFullPath(item.GetProperty("FullPath").GetString()!));
            var allowed = entry.Value.EnumerateArray().Select(item => projects[item.GetString()!]);
            references.Should().BeEquivalentTo(allowed, $"{entry.Name} must follow the reviewed Release project references");
        }
    }

    private static JsonDocument ReadScaffoldPolicy() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "docs/architecture/rules/scaffold.json")));
}
