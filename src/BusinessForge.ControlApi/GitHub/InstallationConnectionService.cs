using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;
using Microsoft.Extensions.Logging;

namespace BusinessForge.ControlApi.GitHub;

public enum GitHubClientOutcome { Ok, NotConfigured, InstallationRevoked, RepositoryNotGranted, RateLimited, Unavailable }

public sealed record GitHubInstallationInfo(
    GitHubClientOutcome Outcome,
    string? Account = null,
    IReadOnlySet<long>? AllowedRepositoryIds = null);

public sealed record GitHubMintedToken(
    GitHubClientOutcome Outcome,
    string? Token = null,
    DateTimeOffset ExpiresAtUtc = default);

public interface IGitHubInstallationClient
{
    Task<GitHubInstallationInfo> VerifyInstallationAsync(
        long installationId, string secretReference, CancellationToken cancellationToken);

    Task<GitHubMintedToken> MintInstallationTokenAsync(
        long installationId, long repositoryId, RepositoryContentsPermission permission,
        string secretReference, CancellationToken cancellationToken);
}

internal interface IBackendCredentialLease : IScopedRepositoryCredentialLease
{
    string ReadCredentialUnsafe();
}

internal sealed class ScopedTokenLease : IBackendCredentialLease
{
    private string? _token;
    private int _disposed;

    public ScopedTokenLease(InstallationTokenRequest scope, string token, DateTimeOffset expiresAtUtc)
    {
        Scope = scope;
        _token = token;
        ExpiresAtUtc = expiresAtUtc;
    }

    public InstallationTokenRequest Scope { get; }
    public DateTimeOffset ExpiresAtUtc { get; }

    public string ReadCredentialUnsafe()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return _token ?? throw new ObjectDisposedException(nameof(ScopedTokenLease));
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
            _token = null;
        return ValueTask.CompletedTask;
    }

    public override string ToString() => "[REDACTED]";
}

public sealed class InstallationConnectionService : IInstallationConnectionPort
{
    private static readonly TimeSpan RefreshSkew = TimeSpan.FromMinutes(1);
    private static readonly string[] RawSecretPrefixes = ["ghp_", "gho_", "ghs_", "ghu_", "github_pat_", "-----BEGIN"];

    private sealed record StoredConnection(
        Guid WorkspaceId, Guid ConnectionId, long InstallationId, string Account,
        string SecretReference, RepositoryConnectionState State, HashSet<long> AllowedRepositories);

    private readonly record struct TokenCacheKey(
        Guid WorkspaceId, Guid ConnectionId, long RepositoryId, RepositoryContentsPermission Permission);

    private sealed record CachedToken(string Token, DateTimeOffset ExpiresAtUtc);

    private readonly IGitHubInstallationClient _client;
    private readonly ILogger<InstallationConnectionService> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<Guid, StoredConnection> _connections = new();
    private readonly ConcurrentDictionary<TokenCacheKey, CachedToken> _tokenCache = new();
    private readonly ConcurrentDictionary<TokenCacheKey, SemaphoreSlim> _refreshLocks = new();
    private readonly object _stateGate = new();

    public InstallationConnectionService(
        IGitHubInstallationClient client,
        ILogger<InstallationConnectionService> logger,
        TimeProvider? timeProvider = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ContractResult<RepositoryConnection>> BindAsync(
        InstallationBindingRequest request, Guid administratorId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.WorkspaceId == Guid.Empty || administratorId == Guid.Empty)
            return Fail<RepositoryConnection>(ContractStatus.Forbidden, "FORBIDDEN", "Workspace hoặc actor không hợp lệ.");
        if (request.InstallationId <= 0)
            return Fail<RepositoryConnection>(ContractStatus.Rejected, "INVALID_INSTALLATION_ID", "installationId phải là số nguyên dương.");
        if (string.IsNullOrWhiteSpace(request.SecretReference))
            return Fail<RepositoryConnection>(ContractStatus.Rejected, "NOT_CONFIGURED", "Thiếu tham chiếu bí mật (secretRef).");

        var secretRef = request.SecretReference.Trim();
        if (RawSecretPrefixes.Any(prefix => secretRef.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            return Fail<RepositoryConnection>(ContractStatus.Rejected, "RAW_SECRET_FORBIDDEN", "Không được truyền raw token hoặc private key vào secretRef.");

        var info = await _client.VerifyInstallationAsync(request.InstallationId, secretRef, cancellationToken);
        if (info.Outcome != GitHubClientOutcome.Ok || string.IsNullOrWhiteSpace(info.Account))
            return MapClientFailure<RepositoryConnection>(info.Outcome);

        var connectionId = Guid.NewGuid();
        var allowed = info.AllowedRepositoryIds is null ? new HashSet<long>() : new HashSet<long>(info.AllowedRepositoryIds);
        var stored = new StoredConnection(
            request.WorkspaceId, connectionId, request.InstallationId, info.Account.Trim(),
            secretRef, RepositoryConnectionState.Active, allowed);
        _connections[connectionId] = stored;
        _logger.LogInformation("Bound GitHub installation {InstallationId} as connection {ConnectionId} for workspace {WorkspaceId}",
            stored.InstallationId, stored.ConnectionId, stored.WorkspaceId);
        return Success(ToSummary(stored));
    }

    public Task<ContractResult<RepositoryConnection>> RevokeAsync(
        Guid workspaceId, Guid connectionId, Guid administratorId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (workspaceId == Guid.Empty || administratorId == Guid.Empty)
            return Task.FromResult(Fail<RepositoryConnection>(ContractStatus.Forbidden, "FORBIDDEN", "Workspace hoặc actor không hợp lệ."));

        StoredConnection updated;
        lock (_stateGate)
        {
            if (!_connections.TryGetValue(connectionId, out var current) || current.WorkspaceId != workspaceId)
                return Task.FromResult(Fail<RepositoryConnection>(ContractStatus.NotFound, "NOT_FOUND", "Không tìm thấy kết nối GitHub trong workspace."));

            updated = current with { State = RepositoryConnectionState.Revoked };
            _connections[connectionId] = updated;
            InvalidateConnectionTokens(workspaceId, connectionId);
        }

        _logger.LogInformation("Revoked GitHub connection {ConnectionId} in workspace {WorkspaceId}", connectionId, workspaceId);
        return Task.FromResult(Success(ToSummary(updated)));
    }

    public async Task<ContractResult<IScopedRepositoryCredentialLease>> LeaseTokenAsync(
        InstallationTokenRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.WorkspaceId == Guid.Empty || request.ConnectionId == Guid.Empty || request.RepositoryId <= 0)
            return Fail<IScopedRepositoryCredentialLease>(ContractStatus.Rejected, "INVALID_TOKEN_REQUEST", "Phạm vi cấp token không hợp lệ.");

        if (!_connections.TryGetValue(request.ConnectionId, out var connection) || connection.WorkspaceId != request.WorkspaceId)
            return Fail<IScopedRepositoryCredentialLease>(ContractStatus.NotFound, "NOT_FOUND", "Không tìm thấy kết nối GitHub trong workspace.");

        if (connection.State == RepositoryConnectionState.Revoked)
            return Fail<IScopedRepositoryCredentialLease>(ContractStatus.Rejected, "INSTALLATION_REVOKED", "GitHub App installation đã bị thu hồi.");

        if (connection.AllowedRepositories.Count > 0 && !connection.AllowedRepositories.Contains(request.RepositoryId))
            return Fail<IScopedRepositoryCredentialLease>(ContractStatus.Forbidden, "REPOSITORY_NOT_GRANTED", "Repository không nằm trong phạm vi installation.");

        var key = new TokenCacheKey(request.WorkspaceId, request.ConnectionId, request.RepositoryId, request.Permission);
        if (TryGetValidCached(key, out var cached))
            return Success<IScopedRepositoryCredentialLease>(new ScopedTokenLease(request, cached.Token, cached.ExpiresAtUtc));

        var gate = _refreshLocks.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (!_connections.TryGetValue(request.ConnectionId, out connection) || connection.WorkspaceId != request.WorkspaceId)
                return Fail<IScopedRepositoryCredentialLease>(ContractStatus.NotFound, "NOT_FOUND", "Không tìm thấy kết nối GitHub trong workspace.");
            if (connection.State == RepositoryConnectionState.Revoked)
                return Fail<IScopedRepositoryCredentialLease>(ContractStatus.Rejected, "INSTALLATION_REVOKED", "GitHub App installation đã bị thu hồi.");
            if (TryGetValidCached(key, out cached))
                return Success<IScopedRepositoryCredentialLease>(new ScopedTokenLease(request, cached.Token, cached.ExpiresAtUtc));

            var minted = await _client.MintInstallationTokenAsync(
                connection.InstallationId, request.RepositoryId, request.Permission, connection.SecretReference, cancellationToken);
            if (minted.Outcome == GitHubClientOutcome.InstallationRevoked)
            {
                lock (_stateGate)
                {
                    if (_connections.TryGetValue(request.ConnectionId, out var current))
                        _connections[request.ConnectionId] = current with { State = RepositoryConnectionState.Revoked };
                    InvalidateConnectionTokens(request.WorkspaceId, request.ConnectionId);
                }
                return MapClientFailure<IScopedRepositoryCredentialLease>(minted.Outcome);
            }
            if (minted.Outcome != GitHubClientOutcome.Ok || string.IsNullOrWhiteSpace(minted.Token))
                return MapClientFailure<IScopedRepositoryCredentialLease>(minted.Outcome);

            var entry = new CachedToken(minted.Token, minted.ExpiresAtUtc);
            _tokenCache[key] = entry;
            _logger.LogDebug("Leased scoped GitHub token for connection {ConnectionId} repo {RepositoryId} permission {Permission}",
                request.ConnectionId, request.RepositoryId, request.Permission);
            return Success<IScopedRepositoryCredentialLease>(new ScopedTokenLease(request, entry.Token, entry.ExpiresAtUtc));
        }
        finally
        {
            gate.Release();
        }
    }

    internal Task<ContractResult<RepositoryConnection>> GetConnectionAsync(
        Guid workspaceId, Guid connectionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_connections.TryGetValue(connectionId, out var stored) || stored.WorkspaceId != workspaceId)
            return Task.FromResult(Fail<RepositoryConnection>(ContractStatus.NotFound, "NOT_FOUND", "Không tìm thấy kết nối GitHub trong workspace."));
        return Task.FromResult(Success(ToSummary(stored)));
    }

    private bool TryGetValidCached(TokenCacheKey key, [NotNullWhen(true)] out CachedToken? cached)
    {
        if (_tokenCache.TryGetValue(key, out var entry))
        {
            var now = _timeProvider.GetUtcNow();
            if (entry.ExpiresAtUtc - now > RefreshSkew)
            {
                cached = entry;
                return true;
            }
            _tokenCache.TryRemove(key, out _);
        }
        cached = null;
        return false;
    }

    private void InvalidateConnectionTokens(Guid workspaceId, Guid connectionId)
    {
        foreach (var key in _tokenCache.Keys)
        {
            if (key.WorkspaceId == workspaceId && key.ConnectionId == connectionId)
                _tokenCache.TryRemove(key, out _);
        }
    }

    private static RepositoryConnection ToSummary(StoredConnection stored) =>
        new(stored.WorkspaceId, stored.ConnectionId, stored.InstallationId, stored.Account, stored.State);

    private static ContractResult<T> Success<T>(T value) =>
        new(ContractStatus.Success, value, Array.Empty<ContractDiagnostic>());

    private static ContractResult<T> Fail<T>(ContractStatus status, string code, string message) =>
        new(status, default, [new ContractDiagnostic(code, message)]);

    private static ContractResult<T> MapClientFailure<T>(GitHubClientOutcome outcome) => outcome switch
    {
        GitHubClientOutcome.NotConfigured => Fail<T>(ContractStatus.Rejected, "NOT_CONFIGURED", "Chưa cấu hình GitHub App installation."),
        GitHubClientOutcome.InstallationRevoked => Fail<T>(ContractStatus.Rejected, "INSTALLATION_REVOKED", "GitHub App installation đã bị thu hồi."),
        GitHubClientOutcome.RepositoryNotGranted => Fail<T>(ContractStatus.Forbidden, "REPOSITORY_NOT_GRANTED", "Repository chưa được cấp quyền cho installation."),
        GitHubClientOutcome.RateLimited => Fail<T>(ContractStatus.Unavailable, "RATE_LIMITED", "GitHub API đang giới hạn tần suất."),
        _ => Fail<T>(ContractStatus.Unavailable, "GITHUB_UNAVAILABLE", "Không thể xác minh GitHub App installation.")
    };
}
