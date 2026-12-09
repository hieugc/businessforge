using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;
using BusinessForge.ControlApi.GitHub;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace BusinessForge.ControlApi.Tests.GitHub;

public sealed class SnapshotAuditPublishTests
{
    private sealed class InMemoryContentSource : ISnapshotContentSource
    {
        public ConcurrentDictionary<string, byte[]> Files { get; } = new(StringComparer.Ordinal);
        public Task<byte[]?> ReadGeneratedBytesAsync(WorkspaceProject project, string relativePath, CancellationToken ct) =>
            Task.FromResult(Files.TryGetValue(relativePath, out var data) ? data : null);
    }

    private sealed class StubGitHubRepoClient(Uri origin) : IGitHubInstallationClient, IGitHubRepositoryClient
    {
        public Task<GitHubInstallationInfo> VerifyInstallationAsync(long installationId, string secretReference, CancellationToken ct) =>
            Task.FromResult(new GitHubInstallationInfo(GitHubClientOutcome.Ok, "acme", new HashSet<long>([701L])));

        public Task<GitHubMintedToken> MintInstallationTokenAsync(
            long installationId, long repositoryId, RepositoryContentsPermission permission, string secretReference, CancellationToken ct) =>
            Task.FromResult(new GitHubMintedToken(GitHubClientOutcome.Ok, "ghs_pub_token", DateTimeOffset.UtcNow.AddMinutes(10)));

        public Task<GitHubRepositoryDescriptor?> ResolveRepositoryAsync(long repositoryId, CancellationToken ct) =>
            Task.FromResult<GitHubRepositoryDescriptor?>(new(repositoryId, "acme/crm", origin, "main", true));
    }

    private static (string Root, string Bare, string BaseSha) CreateBareRemote()
    {
        var root = Path.Combine(Path.GetTempPath(), "bf-git-e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var bare = Path.Combine(root, "origin.git");
        var seed = Path.Combine(root, "seed");
        RunGit(root, "init", "--bare", bare);
        RunGit(root, "clone", bare, seed);
        RunGit(seed, "checkout", "-b", "main");
        File.WriteAllText(Path.Combine(seed, "README.md"), "crm base\n");
        RunGit(seed, "add", ".");
        RunGit(seed, "-c", "user.name=Seed", "-c", "user.email=seed@local", "-c", "commit.gpgsign=false", "commit", "-m", "seed");
        RunGit(seed, "push", "origin", "main");
        var baseSha = RunGit(seed, "rev-parse", "HEAD").Trim();
        return (root, bare, baseSha);
    }

    [Fact]
    public async Task G04_G05_G06_G07_FullIsolatedGenerationAuditPublishAndRetryWorkflow()
    {
        var (root, bare, baseSha) = CreateBareRemote();
        try
        {
            var origin = new Uri(bare);
            var stub = new StubGitHubRepoClient(origin);
            var connections = new InstallationConnectionService(stub, NullLogger<InstallationConnectionService>.Instance);
            var bindings = new RepositoryBindingService(connections, stub);
            var leases = new GenerationLeaseService(new ProcessGitRemoteTransport());
            var content = new InMemoryContentSource();
            var snapshotsDir = Path.Combine(root, "snapshots");
            var snapshots = new SnapshotWorkspace(snapshotsDir, content, leases);
            var audits = new GenerationAuditWriter(snapshots, leases);
            var publisher = new MainPublisher(snapshots, leases, connections);
            var verifier = new RemoteReceiptVerifier(audits, bindings, snapshots, publisher, connections);

            var ws = Guid.NewGuid();
            var admin = Guid.NewGuid();
            var project = new WorkspaceProject(ws, "crm");
            var conn = (await connections.BindAsync(new(ws, 100L, "vault://gh/crm"), admin, CancellationToken.None)).Value!;
            var binding = (await bindings.BindAsync(project, new(conn.ConnectionId, 701L, null), admin, CancellationToken.None)).Value!;

            var jobId = Guid.NewGuid();
            var lease = (await leases.AcquireAsync(binding, jobId, TimeSpan.FromMinutes(5), CancellationToken.None)).Value!;
            var pinned = (await leases.FetchBaseAsync(lease, binding, CancellationToken.None)).Value!;
            pinned.CommitSha.Should().Be(baseSha);

            // G-04: isolated attempts; unsafe/custom paths fail cleanly without corrupting sibling attempt.
            var attempt1 = (await snapshots.CreateAsync(pinned, Guid.NewGuid(), CancellationToken.None)).Value!;
            var attempt2 = (await snapshots.CreateAsync(pinned, Guid.NewGuid(), CancellationToken.None)).Value!;
            var dirs = Directory.GetDirectories(snapshotsDir);
            dirs.Should().HaveCount(2);
            var dir1 = dirs.Single(d => d.Contains(attempt1.SnapshotId.ToString("N"), StringComparison.Ordinal));
            var dir2 = dirs.Single(d => d.Contains(attempt2.SnapshotId.ToString("N"), StringComparison.Ordinal));

            var customReject = await snapshots.StageGeneratedAsync(
                attempt1,
                new("plan-sha", "inv-sha", [new("src/Custom/Hook.cs", PublicationFileOwner.CustomOwned, PublicationChangeKind.Modified, null, "abcd")]),
                CancellationToken.None);
            customReject.Status.Should().Be(ContractStatus.Rejected);
            customReject.Diagnostics[0].Code.Should().Be("OWNERSHIP_VIOLATION");

            var traversalReject = await snapshots.StageGeneratedAsync(
                attempt1,
                new("plan-sha", "inv-sha", [new("../outside.txt", PublicationFileOwner.Generated, PublicationChangeKind.Added, null, "abcd")]),
                CancellationToken.None);
            traversalReject.Status.Should().Be(ContractStatus.Rejected);
            traversalReject.Diagnostics[0].Code.Should().Be("UNSAFE_PATH");

            snapshots.CleanupAttempt(attempt1.SnapshotId);
            Directory.Exists(dir1).Should().BeFalse();
            Directory.Exists(dir2).Should().BeTrue();

            // Stage valid generated file on attempt2.
            var fileBytes = Encoding.UTF8.GetBytes("public sealed class Lead {}\n");
            var fileSha = Sha256Hex(fileBytes);
            content.Files["generated-apps/crm/Domain/Lead.g.cs"] = fileBytes;

            var staged = (await snapshots.StageGeneratedAsync(
                attempt2,
                new("plan-sha", "inv-sha", [new("generated-apps/crm/Domain/Lead.g.cs", PublicationFileOwner.Generated, PublicationChangeKind.Added, null, fileSha)]),
                CancellationToken.None)).Value!;
            staged.RelativePaths.Should().Equal("generated-apps/crm/Domain/Lead.g.cs");

            // G-05: idempotent ID reservation & conflict on changed fingerprint.
            var reqSha1 = Sha256Hex(Encoding.UTF8.GetBytes("request-v1"));
            var reqSha2 = Sha256Hex(Encoding.UTF8.GetBytes("request-v2"));
            var genId = (await audits.ReserveIdAsync(project, jobId, "idem-1", reqSha1, CancellationToken.None)).Value!;
            genId.Value.Should().Be("BF-CRM-000001");
            (await audits.ReserveIdAsync(project, jobId, "idem-1", reqSha1, CancellationToken.None)).Value.Should().Be(genId);
            (await audits.ReserveIdAsync(project, jobId, "idem-1", reqSha2, CancellationToken.None)).Status.Should().Be(ContractStatus.Conflict);

            var reportSha = Sha256Hex(Encoding.UTF8.GetBytes("release-passed"));
            var commitReceipt = (await audits.CommitVerifiedAsync(
                staged, genId, new(baseSha, staged.DiffSha256, reportSha), admin, CancellationToken.None)).Value!;
            commitReceipt.NoChanges.Should().BeFalse();
            commitReceipt.CommitSha.Should().NotBeNullOrWhiteSpace();
            RunGit(dir2, "log", "-1", "--pretty=%B").Should().Contain($"BusinessForge-Generation-ID: {genId.Value}");

            // G-06: check base, issue permit, fast-forward push to bare main.
            var permit = (await publisher.CheckBaseAsync(
                commitReceipt, binding, lease, new(commitReceipt.CommitSha!, staged.DiffSha256, reportSha), CancellationToken.None)).Value!;
            var pushed = await publisher.PushAsync(permit, admin, CancellationToken.None);
            pushed.Status.Should().Be(ContractStatus.Success);
            pushed.Value!.State.Should().Be(RemotePublicationState.VerifiedAtHead);
            pushed.Value.ObservedMainSha.Should().Be(commitReceipt.CommitSha);

            // G-07: RetryAsync reconciles already-published commit without creating a second commit.
            var retried = await verifier.RetryAsync(project, jobId, admin, CancellationToken.None);
            retried.Status.Should().Be(ContractStatus.Success);
            retried.Value!.State.Should().Be(RemotePublicationState.VerifiedAtHead);
            retried.Value.ObservedMainSha.Should().Be(commitReceipt.CommitSha);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task G06_G07_RemoteMainAdvancingBetweenCheckAndPushTriggersConflictWithoutForcePush()
    {
        var (root, bare, baseSha) = CreateBareRemote();
        try
        {
            var origin = new Uri(bare);
            var stub = new StubGitHubRepoClient(origin);
            var connections = new InstallationConnectionService(stub, NullLogger<InstallationConnectionService>.Instance);
            var bindings = new RepositoryBindingService(connections, stub);
            var leases = new GenerationLeaseService(new ProcessGitRemoteTransport());
            var content = new InMemoryContentSource();
            var snapshots = new SnapshotWorkspace(Path.Combine(root, "snapshots"), content, leases);
            var audits = new GenerationAuditWriter(snapshots, leases);
            var publisher = new MainPublisher(snapshots, leases, connections);
            var verifier = new RemoteReceiptVerifier(audits, bindings, snapshots, publisher, connections);

            var ws = Guid.NewGuid();
            var admin = Guid.NewGuid();
            var project = new WorkspaceProject(ws, "crm");
            var conn = (await connections.BindAsync(new(ws, 100L, "vault://gh/crm"), admin, CancellationToken.None)).Value!;
            var binding = (await bindings.BindAsync(project, new(conn.ConnectionId, 701L, null), admin, CancellationToken.None)).Value!;
            var jobId = Guid.NewGuid();
            var lease = (await leases.AcquireAsync(binding, jobId, TimeSpan.FromMinutes(5), CancellationToken.None)).Value!;
            var pinned = (await leases.FetchBaseAsync(lease, binding, CancellationToken.None)).Value!;
            var snap = (await snapshots.CreateAsync(pinned, Guid.NewGuid(), CancellationToken.None)).Value!;

            var bytes = Encoding.UTF8.GetBytes("public sealed class Contact {}\n");
            content.Files["generated-apps/crm/Domain/Contact.g.cs"] = bytes;
            var staged = (await snapshots.StageGeneratedAsync(
                snap,
                new("plan", "inv", [new("generated-apps/crm/Domain/Contact.g.cs", PublicationFileOwner.Generated, PublicationChangeKind.Added, null, Sha256Hex(bytes))]),
                CancellationToken.None)).Value!;
            var genId = (await audits.ReserveIdAsync(project, jobId, "idem-conflict", Sha256Hex(bytes), CancellationToken.None)).Value!;
            var receipt = (await audits.CommitVerifiedAsync(
                staged, genId, new(baseSha, staged.DiffSha256, Sha256Hex(bytes)), admin, CancellationToken.None)).Value!;
            var permit = (await publisher.CheckBaseAsync(
                receipt, binding, lease, new(receipt.CommitSha!, staged.DiffSha256, Sha256Hex(bytes)), CancellationToken.None)).Value!;

            // Concurrent push advances bare origin/main before PushAsync executes.
            var rival = Path.Combine(root, "rival");
            RunGit(root, "clone", "-b", "main", bare, rival);
            File.WriteAllText(Path.Combine(rival, "OTHER.md"), "competing commit\n");
            RunGit(rival, "add", ".");
            RunGit(rival, "-c", "user.name=Rival", "-c", "user.email=rival@local", "-c", "commit.gpgsign=false", "commit", "-m", "advance main");
            RunGit(rival, "push", "origin", "main");
            var rivalSha = RunGit(rival, "rev-parse", "HEAD").Trim();

            var push = await publisher.PushAsync(permit, admin, CancellationToken.None);
            push.Status.Should().Be(ContractStatus.Conflict);
            push.Value!.State.Should().Be(RemotePublicationState.Conflict);
            push.Value.ObservedMainSha.Should().Be(rivalSha);

            // Verifier retry also detects conflict and refuses to overwrite main.
            var retry = await verifier.RetryAsync(project, jobId, admin, CancellationToken.None);
            retry.Status.Should().Be(ContractStatus.Conflict);
            retry.Value!.ObservedMainSha.Should().Be(rivalSha);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static string Sha256Hex(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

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
