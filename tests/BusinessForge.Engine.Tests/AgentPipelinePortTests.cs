using BusinessForge.Engine.Quality;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class AgentPipelinePortTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bf-agent-port-");
    private string Root => directory.FullName;
    private AgentPipelineCli Cli => new(Root);
    private AgentPipelineState State => new(Root);

    public AgentPipelinePortTests()
    {
        Write("tasks/tasks.json", """{"tasks":[{"id":"TEST-001","title":"Fixture"}]}""");
        Write("README.md", "# Fixture");
        Write("docs/contracts/README.md", "# Contracts");
        foreach (var name in new[] { "task-contract", "reuse-decision", "test-spec" })
            Write($"config/agent-pipeline/templates/{name}.md", "# {{TASK_ID}}\n[TODO]");
        Git("init", "-q");
        Git("add", "README.md", "docs", "tasks", "config");
        Git("-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit", "-qm", "fixture");
    }

    [Fact]
    public void ReinitializationPreservesEditedContent()
    {
        var path = Cli.Initialize("TEST-001", "docs", "codex", null);
        Write($"{path}/test-spec.md", "Keep this decision.");
        Cli.Initialize("TEST-001", "docs", "codex", null);
        File.ReadAllText(Path.Combine(Root, path, "test-spec.md")).Should().Be("Keep this decision.");
    }

    [Fact]
    public void ClaimsRejectOtherOwnerAndOverlappingPaths()
    {
        Cli.Initialize("TEST-001", "docs", "codex", null);
        Cli.Initialize("TEST-002", "docs", "antigravity", "Second fixture");
        Assert.Throws<InvalidOperationException>(() => State.SetClaim("TEST-001", "antigravity", "claim", []));
        State.SetClaim("TEST-001", "codex", "claim", []);
        State.SetClaim("TEST-001", "codex", "reserve-paths", ["docs/contracts"]);
        State.SetClaim("TEST-002", "antigravity", "claim", []);
        Assert.Throws<InvalidOperationException>(() =>
            State.SetClaim("TEST-002", "antigravity", "reserve-paths", ["docs/contracts/README.md"]));
        State.SetClaim("TEST-001", "codex", "release", []);
        State.SetClaim("TEST-002", "antigravity", "reserve-paths", ["docs/contracts/README.md"]);
    }

    [Fact]
    public void PreparedTaskPassesAndChangingSpecInvalidatesRealReceipt()
    {
        var path = Cli.Initialize("TEST-001", "docs", "codex", null);
        Cli.Validate("TEST-001", readyOnly: true).Status.Should().Be("BLOCKED");
        Write($"{path}/task-contract.md", "Status: APPROVED\n");
        Write($"{path}/reuse-decision.md", "Decision: REUSE\n");
        Write($"{path}/test-spec.md", "Check relative links.");
        Cli.Discover("TEST-001", "Fixture");
        State.SetClaim("TEST-001", "codex", "claim", []);
        State.SetClaim("TEST-001", "codex", "reserve-paths", ["docs/contracts/README.md"]);
        Cli.Validate("TEST-001", readyOnly: true).Status.Should().Be("READY_FOR_IMPLEMENTATION");
        Cli.RunCheck("TEST-001", "codex", "docs-links").Should().Be(0);
        var accepted = Cli.Validate("TEST-001");
        accepted.Status.Should().Be("LOCAL_CHECKS_PASS");
        accepted.ReleaseEligible.Should().BeFalse();

        Write($"{path}/test-spec.md", "Changed after check.");
        Cli.Validate("TEST-001").Errors.Should().Contain(e => e.Contains("stale local check"));
        Assert.Throws<ArgumentException>(() =>
            Cli.Execute(["run", "--task", "TEST-001", "--agent", "codex", "--check", "bash"]));
    }

    [Fact]
    public void PathPolicyRejectsSymlinkAliasIntoPrevious()
    {
        if (OperatingSystem.IsWindows()) return;
        Directory.CreateDirectory(Path.Combine(Root, "old"));
        Directory.CreateSymbolicLink(Path.Combine(Root, "alias"), Path.Combine(Root, "old"));
        Assert.Throws<InvalidOperationException>(() =>
            BusinessForge.Engine.Generation.GenerationPathPolicy.RequireNewTreeOutsidePrevious(
                Path.Combine(Root, "alias/new"), Path.Combine(Root, "old")));
        BusinessForge.Engine.Generation.GenerationPathPolicy.RequireNewTreeOutsidePrevious(
            Path.Combine(Root, "new"), Path.Combine(Root, "old"));
    }

    private void Write(string relative, string data)
    {
        var path = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, data);
    }

    private void Git(params string[] args)
    {
        var result = LocalToolProcess.Run("git", args, Root);
        result.ExitCode.Should().Be(0, result.Stderr);
    }

    public void Dispose() => directory.Delete(recursive: true);
}
