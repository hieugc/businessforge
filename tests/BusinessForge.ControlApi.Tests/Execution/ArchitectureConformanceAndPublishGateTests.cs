using BusinessForge.ModelGen.Execution;
using BusinessForge.ModelGen.IR;
using FluentAssertions;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Execution;

public sealed class ArchitectureConformanceAndPublishGateTests
{
    private static GenerationPlanPreview CreatePlanPreview()
    {
        var plan = new GenerationPlan(
            "1.0", "crm", "1.0", new string('a', 64), "clean-architecture", "1.0.0", new string('b', 64),
            [], [], [], [], [], []);
        return new GenerationPlanPreview(plan, "{}", new string('c', 64));
    }

    [Fact]
    public async Task ValidateAsync_FlagsForbiddenAppWebToAppDomainReferenceWithLocation()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-ar04-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(tempRoot, "src", "App.Domain"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "src", "App.Web"));
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(tempRoot, "src", "App.Domain", "App.Domain.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
            await File.WriteAllTextAsync(
                Path.Combine(tempRoot, "src", "App.Web", "App.Web.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk.Web\">\n  <ItemGroup>\n    <ProjectReference Include=\"..\\App.Domain\\App.Domain.csproj\" />\n  </ItemGroup>\n</Project>");

            var validator = new ArchitectureConformanceValidator();
            var build = new ReleaseBuildEvidence(GateOutcome.Passed, new Dictionary<string, GateOutcome> { ["App.Web"] = GateOutcome.Passed }, []);
            var evidence = await validator.ValidateAsync(CreatePlanPreview(), new GenerationStaging(tempRoot), build, CancellationToken.None);

            evidence.Outcome.Should().Be(GateOutcome.Failed);
            evidence.Violations.Should().ContainSingle();
            evidence.Violations[0].Diagnostic.Code.Should().Be("FORBIDDEN_PROJECT_REFERENCE");
            evidence.Violations[0].RelativePath.Should().Be("src/App.Web/App.Web.csproj");
            evidence.Violations[0].Line.Should().Be(3);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task CollectAsync_BlocksOnFailedConformanceOrTestsAndCollectsVerifiedOutputsWhenPassed()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-ar05-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(tempRoot, "src", "App.Domain"));
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(tempRoot, "src", "App.Domain", "App.Domain.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

            var plan = CreatePlanPreview();
            var stage = new GenerationStaging(tempRoot);
            var build = new ReleaseBuildEvidence(GateOutcome.Passed, new Dictionary<string, GateOutcome> { ["App.Domain"] = GateOutcome.Passed }, []);
            var validator = new ArchitectureConformanceValidator();
            var evidence = await validator.ValidateAsync(plan, stage, build, CancellationToken.None);
            evidence.Outcome.Should().Be(GateOutcome.Passed);

            var gate = new GenerationPublishGate();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                gate.CollectAsync(plan, stage, build, evidence, GateOutcome.NotRun, CancellationToken.None));

            var collected = await gate.CollectAsync(plan, stage, build, evidence, GateOutcome.Passed, CancellationToken.None);
            collected.Should().ContainSingle(o => o.RelativePath == "src/App.Domain/App.Domain.csproj" && o.Sha256.Length == 64);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}
