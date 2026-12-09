using System.Diagnostics;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;
using BusinessForge.ControlApi.GitHub;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace BusinessForge.ControlApi.Tests.GitHub;

public sealed class RepositoryBindingAndLeaseTests
{
    private sealed class FakeTimeProvider(DateTimeOffset initialUtc) : TimeProvider
    {
        private DateTimeOffset _utc = initialUtc;
        public override DateTimeOffset GetUtcNow() => _utc;
        public void Advance(TimeSpan delta) => _utc = _utc.Add(delta);
    }

    private sealed class StubGitHubClient : IGitHubInstallationClient, IGitHubRepositoryClient
    {
        public string RepoDisplayName { get; set; } = "acme/crm-generated";
        public Uri RepoOrigin { get; set; } = new("https://github.com/acme/crm-generated.git");
        public bool RepoAccessible { get; set; } = true;

        public Task<GitHubInstallationInfo> VerifyInstallationAsync(long installationId, string secretReference, CancellationToken ct) =>
            Task.FromResult(new GitHubInstallationInfo(GitHubClientOutcome.Ok, "acme", new HashSet<long>([501L, 502L])));

        public Task<GitHubMintedToken> MintInstallationTokenAsync(
            long installationId, long repositoryId, RepositoryContentsPermission permission, string secretReference, CancellationToken ct) =>
            Task.FromResult(new GitHubMintedToken(GitHubClientOutcome.Ok, "ghs_ephemeral_token", DateTimeOffset.UtcNow.AddMinutes(10)));

        public Task<GitHubRepositoryDescriptor?> ResolveRepositoryAsync(long repositoryId, CancellationToken ct) =>
            Task.FromResult<GitHubRepositoryDescriptor?>(
                new GitHubRepositoryDescriptor(repositoryId, RepoDisplayName, RepoOrigin, "main", RepoAccessible));
    }

    [Fact]
    public async Task G02_BindingSurvivesRepoRenameEnforcesCasAndIsolatesWorkspaces()
    {
        var stub = new StubGitHubClient();
        var connections = new InstallationConnectionService(stub, NullLogger<InstallationConnectionService>.Instance);
        var bindings = new RepositoryBindingService(connections, stub);

        var wsA = Guid.NewGuid();
        var wsB = Guid.NewGuid();
        var adminA = Guid.NewGuid();
        var connA = (await connections.BindAsync(new(wsA, 10L, "vault://gh/a"), adminA, CancellationToken.None)).Value!;

        var project = new WorkspaceProject(wsA, "crm");
        var bound1 = await bindings.BindAsync(project, new(connA.ConnectionId, 501L, null), adminA, CancellationToken.None);
        bound1.Status.Should().Be(ContractStatus.Success);
        bound1.Value!.Version.Should().Be(1);
        bound1.Value.DisplayName.Should().Be("acme/crm-generated");

        // Stale expectedVersion is rejected atomically.
        var conflict = await bindings.BindAsync(project, new(connA.ConnectionId, 501L, 99L), adminA, CancellationToken.None);
        conflict.Status.Should().Be(ContractStatus.Conflict);
        conflict.Diagnostics[0].Code.Should().Be("REVISION_CONFLICT");

        // Duplicate repository binding across projects in the same workspace is blocked.
        var dupRepo = await bindings.BindAsync(new(wsA, "inventory"), new(connA.ConnectionId, 501L, null), adminA, CancellationToken.None);
        dupRepo.Status.Should().Be(ContractStatus.Conflict);
        dupRepo.Diagnostics[0].Code.Should().Be("REPOSITORY_ALREADY_BOUND");

        // Repo rename preserves repositoryId while ResolveAsync reflects the current remote name.
        stub.RepoDisplayName = "acme/crm-renamed";
        var resolved = await bindings.ResolveAsync(project, CancellationToken.None);
        resolved.Status.Should().Be(ContractStatus.Success);
        resolved.Value!.RepositoryId.Should().Be(501L);
        resolved.Value.DisplayName.Should().Be("acme/crm-renamed");

        // Cross-workspace resolution never discloses workspace A's binding.
        var cross = await bindings.ResolveAsync(new(wsB, "crm"), CancellationToken.None);
        cross.Status.Should().Be(ContractStatus.NotFound);
    }

    [Fact]
    public async Task G03_LeaseAllowsSingleHolderIncreasesFenceAndRejectsExpiredHolderAfterFetch()
    {
        var root = Path.Combine(Path.GetTempPath(), "bf-g03-bare-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var bare = Path.Combine(root, "origin.git");
            var seed = Path.Combine(root, "seed");
            RunGit(root, "init", "--bare", bare);
            RunGit(root, "clone", bare, seed);
            RunGit(seed, "checkout", "-b", "main");
            await File.WriteAllTextAsync(Path.Combine(seed, "README.md"), "seed\n");
            RunGit(seed, "add", ".");
            RunGit(seed, "-c", "user.name=Test", "-c", "user.email=test@local", "-c", "commit.gpgsign=false", "commit", "-m", "init");
            RunGit(seed, "push", "origin", "main");
            var expectedSha = RunGit(seed, "rev-parse", "HEAD").Trim();

            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));
            var leases = new GenerationLeaseService(new ProcessGitRemoteTransport(), clock);
            var binding = new RepositoryBinding(
                new(Guid.NewGuid(), "crm"), Guid.NewGuid(), 501L, "acme/crm", new Uri(bare), "refs/heads/main", 1L);

            var job1 = Guid.NewGuid();
            var job2 = Guid.NewGuid();
            var lease1 = (await leases.AcquireAsync(binding, job1, TimeSpan.FromMinutes(2), CancellationToken.None)).Value!;
            lease1.Fence.Should().Be(1);

            var contested = await leases.AcquireAsync(binding, job2, TimeSpan.FromMinutes(2), CancellationToken.None);
            contested.Status.Should().Be(ContractStatus.Conflict);
            contested.Diagnostics[0].Code.Should().Be("BUSY");

            // Valid holder fetches and pins the real bare main commit.
            var pinned1 = await leases.FetchBaseAsync(lease1, binding, CancellationToken.None);
            pinned1.Status.Should().Be(ContractStatus.Success);
            pinned1.Value!.CommitSha.Should().Be(expectedSha);

            // Retrying FetchBaseAsync for the same request returns the exact pinned base.
            var pinnedRetry = await leases.FetchBaseAsync(lease1, binding, CancellationToken.None);
            pinnedRetry.Status.Should().Be(ContractStatus.Success);
            pinnedRetry.Value!.CommitSha.Should().Be(expectedSha);

            // Once expired, job1 cannot renew, release, or pin even though bare origin still exists.
            clock.Advance(TimeSpan.FromMinutes(3));
            var expiredRenew = await leases.RenewAsync(lease1, TimeSpan.FromMinutes(2), CancellationToken.None);
            expiredRenew.Status.Should().Be(ContractStatus.Conflict);
            expiredRenew.Diagnostics[0].Code.Should().Be("LEASE_LOST");

            var lease2 = (await leases.AcquireAsync(binding, job2, TimeSpan.FromMinutes(2), CancellationToken.None)).Value!;
            lease2.Fence.Should().Be(2);

            var staleFetch = await leases.FetchBaseAsync(lease1, binding, CancellationToken.None);
            staleFetch.Status.Should().Be(ContractStatus.Conflict);
            staleFetch.Diagnostics[0].Code.Should().Be("LEASE_LOST");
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
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add("core.hooksPath=/dev/null");
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        using var proc = Process.Start(psi)!;
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        if (proc.ExitCode != 0) throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {stderr}");
        return stdout;
    }
}
