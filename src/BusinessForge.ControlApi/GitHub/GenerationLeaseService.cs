using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;

namespace BusinessForge.ControlApi.GitHub;

public interface IGitRemoteTransport
{
    Task<string?> ResolveRemoteCommitAsync(Uri origin, string gitRef, CancellationToken cancellationToken);
}

public sealed class ProcessGitRemoteTransport : IGitRemoteTransport
{
    private static readonly Regex CommitShaPattern = new("^[0-9a-f]{40}([0-9a-f]{24})?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<string?> ResolveRemoteCommitAsync(Uri origin, string gitRef, CancellationToken cancellationToken)
    {
        var originText = origin.IsFile ? origin.LocalPath : origin.AbsoluteUri;
        var startInfo = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add("core.hooksPath=/dev/null");
        startInfo.ArgumentList.Add("ls-remote");
        startInfo.ArgumentList.Add("--refs");
        startInfo.ArgumentList.Add(originText);
        startInfo.ArgumentList.Add(gitRef);

        using var process = Process.Start(startInfo);
        if (process is null) return null;
        var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0) return null;
        var line = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        if (line is null) return null;
        var sha = line.Split('\t', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return sha is not null && CommitShaPattern.IsMatch(sha) ? sha : null;
    }
}

public sealed class GenerationLeaseService : IRepositoryLeasePort
{
    private static readonly Regex CommitShaPattern = new("^[0-9a-f]{40}([0-9a-f]{24})?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private sealed class LeaseSlot
    {
        public long LastFence;
        public RepositoryLease? Active;
    }

    private readonly IGitRemoteTransport _remote;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<(long RepositoryId, string Ref), LeaseSlot> _slots = new();
    private readonly ConcurrentDictionary<(Guid WorkspaceId, string ProjectId, Guid JobId), PinnedRepositoryBase> _pinnedBases = new();
    private readonly object _gate = new();

    public GenerationLeaseService(IGitRemoteTransport? remote = null, TimeProvider? timeProvider = null)
    {
        _remote = remote ?? new ProcessGitRemoteTransport();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<ContractResult<RepositoryLease>> AcquireAsync(
        RepositoryBinding binding, Guid jobId, TimeSpan ttl, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (binding.Project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(binding.Project.ProjectId) || jobId == Guid.Empty)
            return Task.FromResult(Fail<RepositoryLease>(ContractStatus.Forbidden, "FORBIDDEN", "Workspace, project hoặc job không hợp lệ."));
        if (ttl <= TimeSpan.Zero || ttl > TimeSpan.FromHours(1))
            return Task.FromResult(Fail<RepositoryLease>(ContractStatus.Rejected, "INVALID_TTL", "Thời hạn lease phải lớn hơn 0 và tối đa 1 giờ."));

        var now = _timeProvider.GetUtcNow();
        var key = (binding.RepositoryId, binding.MainRef);
        lock (_gate)
        {
            var slot = _slots.GetOrAdd(key, static _ => new LeaseSlot());
            if (slot.Active is not null && slot.Active.ExpiresAtUtc > now)
                return Task.FromResult(Fail<RepositoryLease>(ContractStatus.Conflict, "BUSY", "Repository ref đang được giữ bởi một job khác."));

            var fence = ++slot.LastFence;
            var lease = new RepositoryLease(binding.Project, binding.RepositoryId, binding.MainRef, jobId, fence, now.Add(ttl));
            slot.Active = lease;
            return Task.FromResult(Success(lease));
        }
    }

    public Task<ContractResult<RepositoryLease>> RenewAsync(
        RepositoryLease lease, TimeSpan ttl, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ttl <= TimeSpan.Zero || ttl > TimeSpan.FromHours(1))
            return Task.FromResult(Fail<RepositoryLease>(ContractStatus.Rejected, "INVALID_TTL", "Thời hạn gia hạn lease không hợp lệ."));

        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            if (!_slots.TryGetValue((lease.RepositoryId, lease.Ref), out var slot) || !IsSameActiveHolder(slot.Active, lease, now))
                return Task.FromResult(Fail<RepositoryLease>(ContractStatus.Conflict, "LEASE_LOST", "Lease đã hết hạn hoặc bị chiếm quyền."));

            var renewed = lease with { ExpiresAtUtc = now.Add(ttl) };
            slot.Active = renewed;
            return Task.FromResult(Success(renewed));
        }
    }

    public Task<ContractResult<bool>> ReleaseAsync(RepositoryLease lease, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            if (!_slots.TryGetValue((lease.RepositoryId, lease.Ref), out var slot) || !IsSameActiveHolder(slot.Active, lease, now))
                return Task.FromResult(Fail<bool>(ContractStatus.Conflict, "LEASE_LOST", "Chỉ holder đúng fence còn hạn mới được nhả lease."));

            slot.Active = null;
            return Task.FromResult(Success(true));
        }
    }

    public async Task<ContractResult<PinnedRepositoryBase>> FetchBaseAsync(
        RepositoryLease lease, RepositoryBinding binding, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (lease.Project != binding.Project || lease.RepositoryId != binding.RepositoryId || lease.Ref != binding.MainRef)
            return Fail<PinnedRepositoryBase>(ContractStatus.Conflict, "BINDING_CHANGED", "Lease không khớp với repository binding hiện tại.");

        if (!IsLeaseCurrentlyActive(lease))
            return Fail<PinnedRepositoryBase>(ContractStatus.Conflict, "LEASE_LOST", "Lease đã hết hạn trước khi fetch remote.");

        var commitSha = await _remote.ResolveRemoteCommitAsync(binding.Origin, binding.MainRef, cancellationToken);
        if (string.IsNullOrWhiteSpace(commitSha) || !CommitShaPattern.IsMatch(commitSha))
            return Fail<PinnedRepositoryBase>(ContractStatus.Unavailable, "MAIN_NOT_FOUND", "Không xác minh được commit tại refs/heads/main.");

        lock (_gate)
        {
            var now = _timeProvider.GetUtcNow();
            if (!_slots.TryGetValue((lease.RepositoryId, lease.Ref), out var slot) || !IsSameActiveHolder(slot.Active, lease, now))
                return Fail<PinnedRepositoryBase>(ContractStatus.Conflict, "LEASE_LOST", "Lease đã hết hạn trong lúc fetch; không thể ghi base.");

            var pinKey = (binding.Project.WorkspaceId, binding.Project.ProjectId, lease.JobId);
            if (_pinnedBases.TryGetValue(pinKey, out var existing))
            {
                if (existing.Binding.Version != binding.Version)
                    return Fail<PinnedRepositoryBase>(ContractStatus.Conflict, "BINDING_CHANGED", "Binding revision đã thay đổi.");
                return Success(existing);
            }

            var pinned = new PinnedRepositoryBase(binding, lease.JobId, lease.Fence, commitSha);
            _pinnedBases[pinKey] = pinned;
            return Success(pinned);
        }
    }

    internal bool IsLeaseCurrentlyActive(RepositoryLease lease)
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            return _slots.TryGetValue((lease.RepositoryId, lease.Ref), out var slot) &&
                   IsSameActiveHolder(slot.Active, lease, now);
        }
    }

    private static bool IsSameActiveHolder(RepositoryLease? active, RepositoryLease expected, DateTimeOffset now) =>
        active is not null &&
        active.ExpiresAtUtc > now &&
        active.Project == expected.Project &&
        active.JobId == expected.JobId &&
        active.Fence == expected.Fence;

    private static ContractResult<T> Success<T>(T value) => new(ContractStatus.Success, value, Array.Empty<ContractDiagnostic>());
    private static ContractResult<T> Fail<T>(ContractStatus status, string code, string message) =>
        new(status, default, [new ContractDiagnostic(code, message)]);
}
