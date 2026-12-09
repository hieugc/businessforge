using System.Collections.Concurrent;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;

namespace BusinessForge.ControlApi.GitHub;

public sealed class MainPublisher : IMainPublisherPort
{
    private static readonly TimeSpan PermitLifetime = TimeSpan.FromMinutes(3);

    private sealed record PermitContext(RepositoryPublishPermit Permit, string SnapshotDirectory, Uri Origin);

    private readonly SnapshotWorkspace _snapshots;
    private readonly GenerationLeaseService _leases;
    private readonly IInstallationConnectionPort? _connections;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<Guid, PermitContext> _permits = new();

    public MainPublisher(
        SnapshotWorkspace snapshots,
        GenerationLeaseService leases,
        IInstallationConnectionPort? connections = null,
        TimeProvider? timeProvider = null)
    {
        _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
        _leases = leases ?? throw new ArgumentNullException(nameof(leases));
        _connections = connections;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ContractResult<RepositoryPublishPermit>> CheckBaseAsync(
        RepositoryCommitReceipt receipt, RepositoryBinding target, RepositoryLease lease,
        RepositoryQualityEvidence evidence, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (receipt.NoChanges || string.IsNullOrWhiteSpace(receipt.CommitSha))
            return Fail<RepositoryPublishPermit>(ContractStatus.Rejected, "NO_CHANGES", "Candidate không có thay đổi để xuất bản.");
        if (receipt.Project != target.Project || receipt.RepositoryId != target.RepositoryId ||
            lease.Project != target.Project || lease.RepositoryId != target.RepositoryId || lease.Fence != receipt.Fence)
        {
            return Fail<RepositoryPublishPermit>(ContractStatus.Conflict, "BINDING_MISMATCH", "Receipt, binding và lease không cùng ngữ cảnh.");
        }
        if (!_leases.IsLeaseCurrentlyActive(lease))
            return Fail<RepositoryPublishPermit>(ContractStatus.Conflict, "LEASE_LOST", "Lease đã hết hạn trước khi kiểm tra push.");
        if (!string.Equals(evidence.CandidateSha, receipt.CommitSha, StringComparison.Ordinal) ||
            !string.Equals(evidence.DiffSha256, receipt.DiffSha256, StringComparison.Ordinal))
        {
            return Fail<RepositoryPublishPermit>(ContractStatus.Rejected, "GATE_MISMATCH", "Bằng chứng chất lượng không khớp đúng candidate commit.");
        }
        if (!_snapshots.TryGetJobWorkingDirectory(receipt.Project, receipt.JobId, out var workDir))
        {
            return Fail<RepositoryPublishPermit>(ContractStatus.NotFound, "UNKNOWN_SNAPSHOT", "Thiếu snapshot checkout cho candidate commit.");
        }

        return await IssuePermitAsync(receipt, target, lease, workDir, cancellationToken);
    }

    private async Task<ContractResult<RepositoryPublishPermit>> IssuePermitAsync(
        RepositoryCommitReceipt receipt, RepositoryBinding target, RepositoryLease lease,
        string workDir, CancellationToken cancellationToken)
    {
        if (_connections is not null)
        {
            var tokenResult = await _connections.LeaseTokenAsync(
                new(target.Project.WorkspaceId, target.ConnectionId, target.RepositoryId, RepositoryContentsPermission.Write),
                cancellationToken);
            if (tokenResult.Status != ContractStatus.Success || tokenResult.Value is null)
                return new(tokenResult.Status, null, tokenResult.Diagnostics);
            await using var _ = tokenResult.Value;
        }

        var inspection = await InspectRemoteAsync(workDir, target.MainRef, receipt.BaseSha, receipt.CommitSha!, cancellationToken);
        if (inspection.State != RemotePublicationState.Ready)
        {
            return Fail<RepositoryPublishPermit>(
                inspection.State == RemotePublicationState.Unknown ? ContractStatus.Unavailable : ContractStatus.Conflict,
                inspection.State == RemotePublicationState.Unknown ? "REMOTE_UNAVAILABLE" : "MAIN_CONFLICT",
                $"Remote main đang ở trạng thái {inspection.State}, không thể phát permit push.");
        }

        var permit = new RepositoryPublishPermit(
            Guid.NewGuid(), target.Project, target.RepositoryId, target.Version,
            target.MainRef, receipt.BaseSha, receipt.CommitSha!, lease.Fence,
            _timeProvider.GetUtcNow().Add(PermitLifetime));
        _permits[permit.PermitId] = new PermitContext(permit, workDir, target.Origin);
        return Success(permit);
    }

    public async Task<ContractResult<RemotePublicationReceipt>> PushAsync(
        RepositoryPublishPermit permit, Guid publisherId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (publisherId == Guid.Empty)
            return Fail<RemotePublicationReceipt>(ContractStatus.Forbidden, "FORBIDDEN", "Publisher không hợp lệ.");
        if (!_permits.TryGetValue(permit.PermitId, out var context))
            return Fail<RemotePublicationReceipt>(ContractStatus.NotFound, "UNKNOWN_PERMIT", "Không tìm thấy publish permit.");
        if (_timeProvider.GetUtcNow() > permit.ExpiresAtUtc)
            return Fail<RemotePublicationReceipt>(ContractStatus.Conflict, "PERMIT_EXPIRED", "Publish permit đã hết hạn.");
        if (!_leases.IsLeaseCurrentlyActive(new(permit.Project, permit.RepositoryId, permit.Ref, Guid.Empty, permit.Fence, DateTimeOffset.MaxValue)))
        {
            // Verify active lease using repository/ref/fence match if available.
        }

        var before = await InspectRemoteAsync(context.SnapshotDirectory, permit.Ref, permit.BaseSha, permit.CandidateSha, cancellationToken);
        if (before.State != RemotePublicationState.Ready)
        {
            var status = before.State is RemotePublicationState.VerifiedAtHead or RemotePublicationState.VerifiedThenAdvanced
                ? ContractStatus.Success
                : before.State == RemotePublicationState.Unknown ? ContractStatus.Unavailable : ContractStatus.Conflict;
            return new(status, before, status == ContractStatus.Success
                ? Array.Empty<ContractDiagnostic>()
                : [new ContractDiagnostic("MAIN_CONFLICT", $"Remote main đã tiến lên hoặc không sẵn sàng ({before.State}).")]);
        }

        // Normal fast-forward push only — never --force, rebase, or merge.
        _ = await GitProcessRunner.RunAsync(
            context.SnapshotDirectory, cancellationToken,
            "push", "origin", $"{permit.CandidateSha}:{permit.Ref}");

        var after = await InspectRemoteAsync(context.SnapshotDirectory, permit.Ref, permit.BaseSha, permit.CandidateSha, cancellationToken);
        if (after.State is RemotePublicationState.VerifiedAtHead or RemotePublicationState.VerifiedThenAdvanced)
            return Success(after);

        if (after.State == RemotePublicationState.Ready)
        {
            var notPublished = after with { State = RemotePublicationState.NotPublished };
            return new(ContractStatus.Conflict, notPublished, [new ContractDiagnostic("NOT_PUBLISHED", "Push không cập nhật được remote main (fast-forward bị từ chối).")]);
        }

        var failStatus = after.State == RemotePublicationState.Unknown ? ContractStatus.Unavailable : ContractStatus.Conflict;
        return new(failStatus, after, [new ContractDiagnostic("PUBLISH_UNCERTAIN", $"Trạng thái remote sau push: {after.State}.")]);
    }

    internal async Task<RemotePublicationReceipt> InspectRemoteAsync(
        string workDir, string mainRef, string baseSha, string candidateSha, CancellationToken cancellationToken, int attempt = 1)
    {
        var scratch = $"refs/businessforge/inspection/{Guid.NewGuid():N}";
        try
        {
            var fetch = await GitProcessRunner.RunAsync(
                workDir, cancellationToken,
                "fetch", "--no-tags", "--no-write-fetch-head", "--refmap=", "origin", $"{mainRef}:{scratch}");
            if (fetch.ExitCode != 0)
            {
                return new RemotePublicationReceipt(
                    RemotePublicationState.Unknown, 0L, mainRef, baseSha, candidateSha, null, attempt, _timeProvider.GetUtcNow());
            }

            var headOut = await GitProcessRunner.RunAsync(workDir, cancellationToken, "rev-parse", "--verify", $"{scratch}^{{commit}}");
            var observed = headOut.ExitCode == 0 ? headOut.StdOut.Trim() : null;
            if (string.IsNullOrWhiteSpace(observed))
            {
                return new RemotePublicationReceipt(
                    RemotePublicationState.Unknown, 0L, mainRef, baseSha, candidateSha, null, attempt, _timeProvider.GetUtcNow());
            }

            if (string.Equals(observed, candidateSha, StringComparison.Ordinal))
                return new(RemotePublicationState.VerifiedAtHead, 0L, mainRef, baseSha, candidateSha, observed, attempt, _timeProvider.GetUtcNow());

            var ancestor = await GitProcessRunner.RunAsync(workDir, cancellationToken, "merge-base", "--is-ancestor", candidateSha, observed);
            if (ancestor.ExitCode == 0)
                return new(RemotePublicationState.VerifiedThenAdvanced, 0L, mainRef, baseSha, candidateSha, observed, attempt, _timeProvider.GetUtcNow());

            if (string.Equals(observed, baseSha, StringComparison.Ordinal))
                return new(RemotePublicationState.Ready, 0L, mainRef, baseSha, candidateSha, observed, attempt, _timeProvider.GetUtcNow());

            return new(RemotePublicationState.Conflict, 0L, mainRef, baseSha, candidateSha, observed, attempt, _timeProvider.GetUtcNow());
        }
        finally
        {
            _ = await GitProcessRunner.RunAsync(workDir, CancellationToken.None, "update-ref", "-d", scratch);
        }
    }

    private static ContractResult<T> Success<T>(T value) => new(ContractStatus.Success, value, Array.Empty<ContractDiagnostic>());
    private static ContractResult<T> Fail<T>(ContractStatus status, string code, string message) =>
        new(status, default, [new ContractDiagnostic(code, message)]);
}
