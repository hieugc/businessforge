using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.SourceAnalysis;
using BusinessForge.ControlApi.SourceAnalysis;
using FluentAssertions;

namespace BusinessForge.ControlApi.Tests.SourceAnalysis;

public sealed class CodeImpactAndPreviewTests
{
    [Fact]
    public async Task V05_ReverseImpactHandlesMultipleFeaturesCyclesTruncationAndPinnedGitBlobPreview()
    {
        var root = Path.Combine(Path.GetTempPath(), "bf-v05-git-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var repo = Path.Combine(root, "repo");
            Directory.CreateDirectory(repo);
            RunGit(repo, "init");
            RunGit(repo, "checkout", "-b", "main");
            var validatorRel = "src/Validators/LeadAmountValidator.cs";
            Directory.CreateDirectory(Path.Combine(repo, "src/Validators"));
            var v1Text = "public sealed class LeadAmountValidator { /* v1 */ }\n";
            var v1Bytes = Encoding.UTF8.GetBytes(v1Text);
            var v1Sha = Convert.ToHexString(SHA256.HashData(v1Bytes)).ToLowerInvariant();
            await File.WriteAllTextAsync(Path.Combine(repo, validatorRel), v1Text);
            RunGit(repo, "add", ".");
            RunGit(repo, "-c", "user.name=Test", "-c", "user.email=test@local", "-c", "commit.gpgsign=false", "commit", "-m", "v1");
            var v1Commit = RunGit(repo, "rev-parse", "HEAD").Trim();

            // Mutate working tree AND commit v2 — OpenSpanAsync for v1Commit must STILL read v1Text, never working tree or HEAD.
            await File.WriteAllTextAsync(Path.Combine(repo, validatorRel), "public sealed class LeadAmountValidator { /* working tree modified */ }\n");

            var ws = Guid.NewGuid();
            var project = new WorkspaceProject(ws, "crm");
            var rev = new SourceRevision("repo-1", v1Commit, new RevisionIdentity(project, Guid.NewGuid(), "a".repeat(64)));
            var loc = new SourceLocation(rev, v1Sha, new SourceRange(validatorRel, 1, 1, 1, 20), SourceOwnership.Generated);

            var graph = new BusinessCodeGraph(
                "1.0", rev, false, [],
                [
                    new("sym:validator", AnalysisNodeKind.Symbol, "LeadAmountValidator", null, [loc]),
                    new("feat:assign", AnalysisNodeKind.Feature, "AssignLead", "CRM.LEADS.ASSIGN", []),
                    new("feat:qualify", AnalysisNodeKind.Feature, "Qualify", "CRM.LEADS.QUALIFY", []),
                ],
                [
                    new("e1", "feat:assign", "sym:validator", "validates", GraphEvidence.Static, "AssignLead.cs:10"),
                    new("e2", "feat:qualify", "sym:validator", "validates", GraphEvidence.Static, "Qualify.cs:12"),
                    // Cycle edge back from validator to assign to ensure cycle-safety.
                    new("e3", "sym:validator", "feat:assign", "cycle", GraphEvidence.Static, "Cycle.cs:1"),
                ],
                []);

            var graphs = new Dictionary<(Guid, string, string), BusinessCodeGraph> { [(ws, "crm", v1Commit)] = graph };
            var service = new CodeImpactAndPreviewService(graphs, id => id == "repo-1" ? repo : null);

            var impact = await service.GetImpactAsync(new(project, rev, "sym:validator", 4, 20, 2), CancellationToken.None);
            impact.Status.Should().Be(ContractStatus.Success);
            impact.Value!.Affected.Select(a => a.StableFeatureId).Should().Equal("CRM.LEADS.ASSIGN", "CRM.LEADS.QUALIFY");

            // Depth=1 with MaxNodes=2 truncates cleanly without hanging.
            var bounded = await service.GetImpactAsync(new(project, rev, "sym:validator", 2, 2, 1), CancellationToken.None);
            bounded.Status.Should().Be(ContractStatus.Success);
            bounded.Value!.Truncated.Should().BeTrue();

            // Pinned blob preview returns exact v1Commit bytes even though working tree changed.
            var preview = await service.OpenSpanAsync(new(project, loc), CancellationToken.None);
            preview.Status.Should().Be(ContractStatus.Success);
            preview.Value!.Text.Should().Be(v1Text);

            // Cross-workspace preview is rejected with NotFound.
            var otherWs = await service.OpenSpanAsync(new(new WorkspaceProject(Guid.NewGuid(), "crm"), loc), CancellationToken.None);
            otherWs.Status.Should().Be(ContractStatus.NotFound);

            // Path traversal is rejected.
            var traversal = await service.OpenSpanAsync(new(project, loc with { Range = new("../secret", 1, 1, 1, 2) }), CancellationToken.None);
            traversal.Status.Should().Be(ContractStatus.Rejected);
            traversal.Diagnostics[0].Code.Should().Be("UNSAFE_PATH");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static string RunGit(string cwd, params string[] args)
    {
        var psi = new ProcessStartInfo("git")
        {
            WorkingDirectory = cwd,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        using var proc = Process.Start(psi)!;
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        if (proc.ExitCode != 0) throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {stderr}");
        return stdout;
    }
}

file static class StringRepeatExtensions
{
    public static string repeat(this string s, int count) => string.Concat(Enumerable.Repeat(s, count));
}
