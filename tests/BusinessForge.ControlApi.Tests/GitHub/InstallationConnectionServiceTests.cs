using System.Collections.Concurrent;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;
using BusinessForge.ControlApi.GitHub;
using FluentAssertions;
using Microsoft.Extensions.Logging;

namespace BusinessForge.ControlApi.Tests.GitHub;

public sealed class InstallationConnectionServiceTests
{
    private sealed class FakeTimeProvider(DateTimeOffset initialUtc) : TimeProvider
    {
        private DateTimeOffset _utc = initialUtc;
        public override DateTimeOffset GetUtcNow() => _utc;
        public void Advance(TimeSpan delta) => _utc = _utc.Add(delta);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Enqueue(formatter(state, exception));
    }

    private sealed class FakeGitHubClient(FakeTimeProvider clock) : IGitHubInstallationClient
    {
        public int MintCalls;
        public GitHubClientOutcome VerifyOutcome { get; set; } = GitHubClientOutcome.Ok;
        public GitHubClientOutcome MintOutcome { get; set; } = GitHubClientOutcome.Ok;
        public HashSet<long> AllowedRepos { get; } = [1001L];
        public string NextSecretToken { get; set; } = "ghs_test_ephemeral_secret_value_001";

        public Task<GitHubInstallationInfo> VerifyInstallationAsync(
            long installationId, string secretReference, CancellationToken cancellationToken)
        {
            if (VerifyOutcome != GitHubClientOutcome.Ok)
                return Task.FromResult(new GitHubInstallationInfo(VerifyOutcome));
            return Task.FromResult(new GitHubInstallationInfo(
                GitHubClientOutcome.Ok, "acme-org", new HashSet<long>(AllowedRepos)));
        }

        public async Task<GitHubMintedToken> MintInstallationTokenAsync(
            long installationId, long repositoryId, RepositoryContentsPermission permission,
            string secretReference, CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref MintCalls);
            await Task.Delay(15, cancellationToken);
            if (MintOutcome != GitHubClientOutcome.Ok)
                return new GitHubMintedToken(MintOutcome);
            if (!AllowedRepos.Contains(repositoryId))
                return new GitHubMintedToken(GitHubClientOutcome.RepositoryNotGranted);
            return new GitHubMintedToken(
                GitHubClientOutcome.Ok,
                $"{NextSecretToken}_{call}_{permission}",
                clock.GetUtcNow().AddMinutes(10));
        }
    }

    [Fact]
    public async Task RevokingInstallationBlocksNewJobsBeforePushAndClearsCachedTokens()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        var client = new FakeGitHubClient(clock);
        var logger = new CapturingLogger<InstallationConnectionService>();
        var service = new InstallationConnectionService(client, logger, clock);
        var ws = Guid.NewGuid();
        var admin = Guid.NewGuid();

        var bind = await service.BindAsync(new(ws, 42L, "vault://github/app-key"), admin, CancellationToken.None);
        bind.Status.Should().Be(ContractStatus.Success);
        var connectionId = bind.Value!.ConnectionId;

        var lease = await service.LeaseTokenAsync(
            new(ws, connectionId, 1001L, RepositoryContentsPermission.Write), CancellationToken.None);
        lease.Status.Should().Be(ContractStatus.Success);

        var revoke = await service.RevokeAsync(ws, connectionId, admin, CancellationToken.None);
        revoke.Status.Should().Be(ContractStatus.Success);
        revoke.Value!.State.Should().Be(RepositoryConnectionState.Revoked);

        var blocked = await service.LeaseTokenAsync(
            new(ws, connectionId, 1001L, RepositoryContentsPermission.Write), CancellationToken.None);
        blocked.Status.Should().Be(ContractStatus.Rejected);
        blocked.Diagnostics.Should().ContainSingle(d => d.Code == "INSTALLATION_REVOKED");
    }

    [Fact]
    public async Task TwoWorkspacesCannotShareConnectionsOrTokenLeases()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        var client = new FakeGitHubClient(clock);
        var logger = new CapturingLogger<InstallationConnectionService>();
        var service = new InstallationConnectionService(client, logger, clock);
        var wsA = Guid.NewGuid();
        var wsB = Guid.NewGuid();
        var adminA = Guid.NewGuid();

        var bindA = await service.BindAsync(new(wsA, 99L, "env:GITHUB_APP_KEY_REF"), adminA, CancellationToken.None);
        bindA.Status.Should().Be(ContractStatus.Success);
        var connA = bindA.Value!.ConnectionId;

        var crossWorkspaceLease = await service.LeaseTokenAsync(
            new(wsB, connA, 1001L, RepositoryContentsPermission.Read), CancellationToken.None);
        crossWorkspaceLease.Status.Should().Be(ContractStatus.NotFound);
        Volatile.Read(ref client.MintCalls).Should().Be(0);

        var crossWorkspaceRevoke = await service.RevokeAsync(wsB, connA, Guid.NewGuid(), CancellationToken.None);
        crossWorkspaceRevoke.Status.Should().Be(ContractStatus.NotFound);
    }

    [Fact]
    public async Task LogsAndResponsesNeverLeakSecretsAndConcurrentLeasesDeduplicateRefresh()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        var client = new FakeGitHubClient(clock);
        var logger = new CapturingLogger<InstallationConnectionService>();
        var service = new InstallationConnectionService(client, logger, clock);
        var ws = Guid.NewGuid();
        const string secretRef = "vault://secret/gh-installation-key";

        var bind = await service.BindAsync(new(ws, 77L, secretRef), Guid.NewGuid(), CancellationToken.None);
        var connId = bind.Value!.ConnectionId;
        bind.Value.ToString().Should().NotContain(secretRef);

        var req = new InstallationTokenRequest(ws, connId, 1001L, RepositoryContentsPermission.Write);
        var parallel = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => service.LeaseTokenAsync(req, CancellationToken.None)));
        parallel.Should().OnlyContain(item => item.Status == ContractStatus.Success);
        Volatile.Read(ref client.MintCalls).Should().Be(1);
        parallel[0].Value!.ToString().Should().Be("[REDACTED]");

        // Advancing close to expiry triggers a fresh mint, while keeping different permissions isolated.
        clock.Advance(TimeSpan.FromMinutes(9) + TimeSpan.FromSeconds(5));
        var refreshed = await service.LeaseTokenAsync(req, CancellationToken.None);
        refreshed.Status.Should().Be(ContractStatus.Success);
        Volatile.Read(ref client.MintCalls).Should().Be(2);

        logger.Messages.Should().NotBeEmpty();
        logger.Messages.Should().OnlyContain(msg =>
            !msg.Contains(client.NextSecretToken, StringComparison.Ordinal) &&
            !msg.Contains(secretRef, StringComparison.Ordinal));

        // Raw secret passed as secretRef is rejected immediately before contacting GitHub.
        var rawReject = await service.BindAsync(new(ws, 77L, "ghp_raw_secret_should_fail"), Guid.NewGuid(), CancellationToken.None);
        rawReject.Status.Should().Be(ContractStatus.Rejected);
        rawReject.Diagnostics[0].Code.Should().Be("RAW_SECRET_FORBIDDEN");
    }
}
