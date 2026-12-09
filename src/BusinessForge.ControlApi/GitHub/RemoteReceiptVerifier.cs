using System.Collections.Concurrent;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;

namespace BusinessForge.ControlApi.GitHub;

public sealed class RemoteReceiptVerifier : IRemoteReceiptVerifierPort
{
    private const int MaxAttempts = 3;

    private readonly GenerationAuditWriter _audits;
    private readonly IRepositoryBindingPort _bindings;
    private readonly SnapshotWorkspace _snapshots;
    private readonly MainPublisher _publisher;
    private readonly IInstallationConnectionPort? _connections;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<(Guid WorkspaceId, string ProjectId, Guid JobId), int> _attempts = new();

    public RemoteReceiptVerifier(
        GenerationAuditWriter audits,
        IRepositoryBindingPort bindings,
        SnapshotWorkspace snapshots,
        MainPublisher publisher,
        IInstallationConnectionPort? connections = null,
        TimeProvider? timeProvider = null)
    {
        _audits = audits ?? throw new ArgumentNullException(nameof(audits));
        _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
        _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
        _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
        _connections = connections;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ContractResult<RemotePublicationReceipt>> VerifyAsync(
        RepositoryCommitReceipt receipt, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (receipt.NoChanges || string.IsNullOrWhiteSpace(receipt.CommitSha))
        {
            var noop = new RemotePublicationReceipt(
                RemotePublicationState.NotPublished, receipt.RepositoryId, "refs/heads/main",
                receipt.BaseSha, string.Empty, null, 0, _timeProvider.GetUtcNow());
            return new(ContractStatus.Success, noop, Array.Empty<ContractDiagnostic>());
        }

        var bindingResult = await _bindings.ResolveAsync(receipt.Project, cancellationToken);
        if (bindingResult.Status != ContractStatus.Success || bindingResult.Value is null)
            return new(bindingResult.Status, null, bindingResult.Diagnostics);
        var binding = bindingResult.Value;

        if (_connections is not null)
        {
            var tokenResult = await _connections.LeaseTokenAsync(
                new(binding.Project.WorkspaceId, binding.ConnectionId, binding.RepositoryId, RepositoryContentsPermission.Read),
                cancellationToken);
            if (tokenResult.Status != ContractStatus.Success || tokenResult.Value is null)
                return new(tokenResult.Status, null, tokenResult.Diagnostics);
            await using var _ = tokenResult.Value;
        }

        var attempt = _attempts.GetOrAdd((receipt.Project.WorkspaceId, receipt.Project.ProjectId, receipt.JobId), 1);
        var inspected = await InspectFromLocalOrTempAsync(binding, receipt, attempt, cancellationToken);
        var normalized = inspected with { RepositoryId = binding.RepositoryId, Ref = binding.MainRef };
        return new(ContractStatus.Success, normalized, Array.Empty<ContractDiagnostic>());
    }

    public async Task<ContractResult<RemotePublicationReceipt>> RetryAsync(
        WorkspaceProject project, Guid jobId, Guid publisherId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(project.ProjectId) ||
            jobId == Guid.Empty || publisherId == Guid.Empty)
        {
            return Fail(ContractStatus.Forbidden, "FORBIDDEN", "Phạm vi project, job hoặc publisher không hợp lệ.");
        }

        var receipt = _audits.FindByJob(project with { ProjectId = project.ProjectId.Trim() }, jobId);
        if (receipt is null)
            return Fail(ContractStatus.NotFound, "RECEIPT_NOT_FOUND", "Không tìm thấy commit receipt của job trong workspace.");

        var current = await VerifyAsync(receipt, cancellationToken);
        if (current.Status != ContractStatus.Success || current.Value is null)
            return current;

        // Reconcile first: if remote already received the candidate commit, never push or commit again.
        if (current.Value.State is RemotePublicationState.VerifiedAtHead or RemotePublicationState.VerifiedThenAdvanced)
            return current;

        if (current.Value.State == RemotePublicationState.Conflict)
            return new(ContractStatus.Conflict, current.Value, [new ContractDiagnostic("REMOTE_CONFLICT", "Nhánh main đã tiến triển khác với base của candidate.")]);

        if (current.Value.State != RemotePublicationState.Ready)
            return new(ContractStatus.Unavailable, current.Value, [new ContractDiagnostic("REMOTE_UNKNOWN", "Không thể xác minh trạng thái remote để retry.")]);

        var key = (receipt.Project.WorkspaceId, receipt.Project.ProjectId, receipt.JobId);
        var attempt = _attempts.AddOrUpdate(key, 1, static (_, prev) => prev + 1);
        if (attempt > MaxAttempts)
            return Fail(ContractStatus.Conflict, "RETRY_LIMIT_EXCEEDED", "Đã vượt quá số lần retry push cho phép.");

        var bindingResult = await _bindings.ResolveAsync(receipt.Project, cancellationToken);
        if (bindingResult.Status != ContractStatus.Success || bindingResult.Value is null)
            return new(bindingResult.Status, null, bindingResult.Diagnostics);
        var binding = bindingResult.Value;

        if (!_snapshots.TryGetJobWorkingDirectory(receipt.Project, receipt.JobId, out var workDir))
        {
            return new(ContractStatus.Unavailable, current.Value, [new ContractDiagnostic("SNAPSHOT_UNAVAILABLE", "Thiếu snapshot local của candidate commit để retry push.")]);
        }

        _ = await GitProcessRunner.RunAsync(workDir, cancellationToken, "push", "origin", $"{receipt.CommitSha}:{binding.MainRef}");
        var after = await _publisher.InspectRemoteAsync(workDir, binding.MainRef, receipt.BaseSha, receipt.CommitSha!, cancellationToken, attempt);
        var result = after with { RepositoryId = binding.RepositoryId, Ref = binding.MainRef };
        if (result.State is RemotePublicationState.VerifiedAtHead or RemotePublicationState.VerifiedThenAdvanced)
            return new(ContractStatus.Success, result, Array.Empty<ContractDiagnostic>());

        var status = result.State == RemotePublicationState.Unknown ? ContractStatus.Unavailable : ContractStatus.Conflict;
        return new(status, result, [new ContractDiagnostic("RETRY_INCOMPLETE", $"Trạng thái remote sau retry: {result.State}.")]);
    }

    private async Task<RemotePublicationReceipt> InspectFromLocalOrTempAsync(
        RepositoryBinding binding, RepositoryCommitReceipt receipt, int attempt, CancellationToken cancellationToken)
    {
        if (_snapshots.TryGetJobWorkingDirectory(receipt.Project, receipt.JobId, out var workDir))
            return await _publisher.InspectRemoteAsync(workDir, binding.MainRef, receipt.BaseSha, receipt.CommitSha!, cancellationToken, attempt);

        var origin = GitProcessRunner.OriginArg(binding.Origin);
        var ls = await GitProcessRunner.RunAsync(Path.GetTempPath(), cancellationToken, "ls-remote", "--refs", origin, binding.MainRef);
        if (ls.ExitCode != 0)
            return new(RemotePublicationState.Unknown, binding.RepositoryId, binding.MainRef, receipt.BaseSha, receipt.CommitSha!, null, attempt, _timeProvider.GetUtcNow());
        var observed = ls.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Split('\t').FirstOrDefault();
        var state = string.Equals(observed, receipt.CommitSha, StringComparison.Ordinal)
            ? RemotePublicationState.VerifiedAtHead
            : string.Equals(observed, receipt.BaseSha, StringComparison.Ordinal)
                ? RemotePublicationState.Ready
                : string.IsNullOrWhiteSpace(observed)
                    ? RemotePublicationState.Unknown
                    : RemotePublicationState.Conflict;
        return new(state, binding.RepositoryId, binding.MainRef, receipt.BaseSha, receipt.CommitSha!, observed, attempt, _timeProvider.GetUtcNow());
    }

    private static ContractResult<RemotePublicationReceipt> Fail(ContractStatus status, string code, string message) =>
        new(status, null, [new ContractDiagnostic(code, message)]);
}
