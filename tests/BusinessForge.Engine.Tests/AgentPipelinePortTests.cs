using System.Text.Json;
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

    [Fact]
    public void Triage_reviews_a_known_draft_without_creating_a_run()
    {
        Write("tasks/tasks.json", """{"tasks":[{"id":"TEST-001","title":"Completed","status":"DONE"}]}""");
        Write("config/agent-pipeline/tool-registry.json", """
            {"specReviews":[{"id":"TEST-UI","kind":"docs","directory":"docs/review"}]}
            """);
        foreach (var name in new[] { "task-contract", "reuse-decision", "test-spec" })
            Write($"docs/review/{name}.md", "# TEST-UI\nStatus: DRAFT");
        var next = PipelineTriage.Read(Root);
        next.Status.Should().Be("NEEDS_SPEC_REVIEW");
        next.Spec!.CheckedFiles.Should().Be(3);
        next.Spec.Errors.Should().BeEmpty();
        Directory.Exists(Path.Combine(Root, ".businessforge")).Should().BeFalse();

        Write("docs/review/frontend-spec.md", "# Irrelevant extra file");
        Write("docs/review/test-spec.md", "# TEST-UI\n[TODO]");
        PipelineTriage.Read(Root, "TEST-UI").Status.Should().Be("SPEC_STRUCTURE_BLOCKED");
        Assert.Throws<ArgumentException>(() => PipelineTriage.Read(Root, "UNLISTED"));
    }

    [Fact]
    public void Triage_surfaces_queue_without_claiming_the_task()
    {
        Write("tasks/tasks.json", """{"tasks":[{"id":"TEST-001","title":"Open","status":"TODO"}]}""");
        var next = PipelineTriage.Read(Root);
        next.Status.Should().Be("CHECK_TASK_APPROVAL");
        next.Next.Should().Contain("show TEST-001");
        next.Spec.Should().BeNull();
        Directory.Exists(Path.Combine(Root, ".businessforge")).Should().BeFalse();
    }

    [Fact]
    public void Discover_returns_a_bounded_number_of_paths_and_reports_omissions()
    {
        Cli.Initialize("TEST-001", "docs", "codex", null);
        for (var i = 0; i < 14; i++)
            Write($"docs/hit-{i}.md", "DistinctFixtureMatch");
        Git("add", "docs");

        using var narrow = JsonDocument.Parse(Cli.Discover("TEST-001", "DistinctFixtureMatch", 2));
        narrow.RootElement.GetProperty("paths").GetArrayLength().Should().Be(2);
        narrow.RootElement.GetProperty("matched").GetInt32().Should().Be(14);
        narrow.RootElement.GetProperty("omitted").GetInt32().Should().Be(12);

        using var defaults = JsonDocument.Parse(Cli.Discover("TEST-001", "DistinctFixtureMatch"));
        defaults.RootElement.GetProperty("paths").GetArrayLength().Should().Be(12);
        Assert.Throws<ArgumentException>(() => Cli.Discover("TEST-001", " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => Cli.Discover("TEST-001", "Test", 51));
    }


    [Fact]
    public void Triage_reports_dirty_work_separately_from_a_done_registry()
    {
        Write("tasks/tasks.json", """{"tasks":[{"id":"TEST-001","title":"Completed","status":"DONE"}]}""");
        Write("config/agent-pipeline/tool-registry.json", """
            {"specReviews":[
                {"id":"TEST-UI","kind":"docs","directory":"docs/review"},
                {"id":"TEST-GATE","kind":"docs","directory":"docs/gate"}
            ]}
            """);
        foreach (var name in new[] { "task-contract", "reuse-decision", "test-spec" })
            Write($"docs/review/{name}.md", "# TEST-UI\nStatus: DRAFT");
        Write("docs/gate/task-contract.md", "# TEST-GATE\nStatus: APPROVED");
        Git("add", "tasks", "config", "docs");
        Git("-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit", "-qm", "register");
        Git("update-ref", "refs/remotes/origin/fixture", "HEAD^");
        var branch = LocalToolProcess.Run("git", ["branch", "--show-current"], Root).Stdout.Trim();
        Git("config", $"branch.{branch}.remote", "origin");
        Git("config", "remote.origin.fetch", "+refs/heads/*:refs/remotes/origin/*");
        Git("config", $"branch.{branch}.merge", "refs/heads/fixture");
        Write("README.md", "# Staged");
        Git("add", "README.md");
        Write("README.md", "# Unstaged");
        Write("untracked.txt", "x");

        var json = JsonSerializer.SerializeToElement(PipelineTriage.Read(Root), new JsonSerializerOptions(JsonSerializerDefaults.Web));

        json.GetProperty("queue").GetProperty("open").GetInt32().Should().Be(0);
        json.TryGetProperty("git", out var git).Should().BeTrue("a DONE registry is not a clean checkout");
        git.GetProperty("stagedEntries").GetInt32().Should().Be(1);
        git.GetProperty("unstagedEntries").GetInt32().Should().Be(1);
        git.GetProperty("untrackedEntries").GetInt32().Should().Be(1);
        git.GetProperty("aheadOfCachedUpstream").GetInt32().Should().Be(1);
        git.GetProperty("behindCachedUpstream").GetInt32().Should().Be(0);
        git.GetProperty("comparedAgainst").GetString().Should().Be("CACHED_UPSTREAM");
        var specs = json.GetProperty("specReviews").GetProperty("items");
        specs[0].GetProperty("declaredStatus").GetString().Should().Be("DRAFT");
        specs[1].GetProperty("declaredStatus").GetString().Should().Be("APPROVED");
        json.GetRawText().Should().NotContain("untracked.txt");
    }

    [Fact]
    public void Triage_reports_git_only_work_and_does_not_invent_an_upstream()
    {
        Write("tasks/tasks.json", """{"tasks":[]}""");
        Write("config/agent-pipeline/tool-registry.json", """{"specReviews":[]}""");
        Git("add", "tasks", "config");
        Git("-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit", "-qm", "empty");
        PipelineTriage.Read(Root).Status.Should().Be("NO_ACTIONABLE_TASK");
        Git("mv", "docs/contracts/README.md", "docs/contracts/renamed file.md");
        Write("untracked.txt", "x");
        var json = JsonSerializer.SerializeToElement(PipelineTriage.Read(Root), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        json.GetProperty("status").GetString().Should().Be("LOCAL_WORK_REVIEW");
        var git = json.GetProperty("git");
        git.GetProperty("stagedEntries").GetInt32().Should().Be(1);
        git.GetProperty("untrackedEntries").GetInt32().Should().Be(1);
        git.GetProperty("aheadOfCachedUpstream").ValueKind.Should().Be(JsonValueKind.Null);
        git.GetProperty("comparedAgainst").GetString().Should().Be("UNKNOWN_UPSTREAM");
    }

    [Fact]
    public void Auto_triage_skips_done_specs_and_finds_a_draft_outside_the_review_index()
    {
        Write("tasks/tasks.json", """{"tasks":[{"id":"TEST-001","title":"Complete","status":"DONE"}]}""");
        Write("config/agent-pipeline/tool-registry.json", """
            {"specReviews":[{"id":"TEST-OLD","kind":"docs","directory":"docs/specs/TEST-OLD"}]}
            """);
        Write("docs/specs/TEST-OLD/task-contract.md", "# TEST-OLD\nStatus: DONE");
        foreach (var name in new[] { "task-contract", "reuse-decision", "test-spec" })
            Write($"docs/specs/TEST-NEW/{name}.md", "# TEST-NEW\nStatus: DRAFT");

        var result = PipelineTriage.Read(Root, auto: true);
        result.Status.Should().Be("AUTO_SPEC");
        result.Spec!.Id.Should().Be("TEST-NEW");
        result.SpecReviews.Total.Should().Be(2);
        result.SpecReviews.Items.First(x => x.Id == "TEST-OLD").DeclaredStatus.Should().Be("DONE");
        Directory.Exists(Path.Combine(Root, ".businessforge")).Should().BeFalse();
    }

    [Fact]
    public void Auto_triage_respects_dependencies_and_exclusions_without_marking_work_done()
    {
        const string registry = """
            {"tasks":[
              {"id":"TEST-WAIT","title":"Dependency not done","status":"TODO","depends_on":["TEST-BLOCK"]},
              {"id":"TEST-BLOCK","title":"Blocked","status":"BLOCKED"},
              {"id":"TEST-FIRST","title":"Started","status":"IN_PROGRESS"},
              {"id":"TEST-SECOND","title":"Next","status":"TODO"}
            ]}
            """;
        Write("tasks/tasks.json", registry);
        Write("docs/specs/TEST-WAIT/task-contract.md", "# TEST-WAIT\nStatus: DRAFT");
        var first = PipelineTriage.Read(Root, auto: true);
        first.Status.Should().Be("AUTO_TASK");
        first.Queue.Candidates[0].Id.Should().Be("TEST-FIRST");
        var next = PipelineTriage.Read(Root, auto: true, skip: ["TEST-FIRST"]);
        next.Queue.Candidates[0].Id.Should().Be("TEST-SECOND");
        next.Queue.WaitingForDependencies.Should().Be(1);
        var last = PipelineTriage.Read(Root, auto: true, skip: ["TEST-FIRST", "TEST-SECOND"]);
        last.Status.Should().NotBe("AUTO_SPEC");
        File.ReadAllText(Path.Combine(Root, "tasks/tasks.json")).Should().Be(registry);
        Directory.Exists(Path.Combine(Root, ".businessforge")).Should().BeFalse();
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
