using BusinessForge.ModelGen.Execution;
using BusinessForge.ModelGen.IR;

namespace BusinessForge.ControlApi.Tests.Execution;

public sealed class GenerationPublishGateSafetyTests
{
    [Theory]
    [InlineData((int)GateOutcome.NotRun)]
    [InlineData((int)GateOutcome.Failed)]
    public async Task Required_test_gate_blocks_publication(int outcome)
    {
        var plan = Plan();
        var gate = new GenerationPublishGate();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => gate.CollectAsync(
            plan, new GenerationStaging("not-inspected"), Build(), Architecture(plan), (GateOutcome)outcome, default));
        Assert.Contains("Required tests", error.Message);
    }

    [Fact]
    public async Task Missing_build_target_evidence_cannot_publish()
    {
        var plan = Plan();
        var gate = new GenerationPublishGate();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => gate.CollectAsync(
            plan, new GenerationStaging("not-inspected"), Build(withTarget: false), Architecture(plan),
            GateOutcome.Passed, default));
        Assert.Contains("Release build gate", error.Message);
    }

    [Fact]
    public async Task Staged_directory_symlinks_are_rejected_before_traversing()
    {
        if (OperatingSystem.IsWindows()) return; // Windows CI may lack privilege to create links.
        var sandbox = Directory.CreateTempSubdirectory("bf-ar05-stage-");
        try
        {
            var staged = sandbox.CreateSubdirectory("stage");
            var external = sandbox.CreateSubdirectory("external");
            Directory.CreateSymbolicLink(Path.Combine(staged.FullName, "linked"), external.FullName);
            var plan = Plan();
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => new GenerationPublishGate().CollectAsync(
                plan, new GenerationStaging(staged.FullName), Build(), Architecture(plan), GateOutcome.Passed, default));
            Assert.Contains("Symbolic link", error.Message);
        }
        finally { sandbox.Delete(recursive: true); }
    }

    private static GenerationPlanPreview Plan() => new(
        new GenerationPlan("1.0", "crm", "1.0", new string('a', 64), "clean-architecture", "1.0.0",
            new string('b', 64), [], [], [], [], [], []), "{}", new string('c', 64));

    private static ReleaseBuildEvidence Build(bool withTarget = true) => new(GateOutcome.Passed,
        withTarget ? new Dictionary<string, GateOutcome> { ["backend"] = GateOutcome.Passed } :
        new Dictionary<string, GateOutcome>(), []);

    private static ArchitectureEvidence Architecture(GenerationPlanPreview plan) =>
        new(GateOutcome.Passed, plan.Digest, ["App.Application"], ["release-build-passed"], []);
}
