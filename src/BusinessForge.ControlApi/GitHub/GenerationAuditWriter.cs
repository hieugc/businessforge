using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;

namespace BusinessForge.ControlApi.GitHub;

public sealed class GenerationAuditWriter : IGenerationCommitAuditPort
{
    private static readonly Regex Sha256Pattern = new("^[0-9a-f]{64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private sealed record ReservedGeneration(
        WorkspaceProject Project, Guid JobId, string IdempotencyKey, string RequestSha256, GenerationAuditId GenerationId);

    private readonly SnapshotWorkspace _snapshots;
    private readonly GenerationLeaseService? _leases;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<(Guid WorkspaceId, string ProjectId, Guid JobId, string IdempotencyKey), ReservedGeneration> _reservations = new();
    private readonly ConcurrentDictionary<(Guid WorkspaceId, string ProjectId, Guid JobId), RepositoryCommitReceipt> _receipts = new();
    private readonly ConcurrentDictionary<string, RepositoryCommitReceipt> _receiptsByGenerationId = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private long _sequence;

    public GenerationAuditWriter(
        SnapshotWorkspace snapshots,
        GenerationLeaseService? leases = null,
        TimeProvider? timeProvider = null)
    {
        _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
        _leases = leases;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<ContractResult<GenerationAuditId>> ReserveIdAsync(
        WorkspaceProject project, Guid jobId, string idempotencyKey, string requestSha256, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(project.ProjectId) || jobId == Guid.Empty)
            return Task.FromResult(Fail<GenerationAuditId>(ContractStatus.Forbidden, "FORBIDDEN", "Workspace, project hoặc job không hợp lệ."));
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 200)
            return Task.FromResult(Fail<GenerationAuditId>(ContractStatus.Rejected, "INVALID_IDEMPOTENCY_KEY", "IdempotencyKey không hợp lệ."));
        if (!Sha256Pattern.IsMatch(requestSha256))
            return Task.FromResult(Fail<GenerationAuditId>(ContractStatus.Rejected, "INVALID_REQUEST_SHA256", "RequestSha256 phải là 64 ký tự hex thường."));

        var normalizedKey = (project.WorkspaceId, project.ProjectId.Trim(), jobId, idempotencyKey.Trim());
        lock (_gate)
        {
            if (_reservations.TryGetValue(normalizedKey, out var existing))
            {
                if (!string.Equals(existing.RequestSha256, requestSha256, StringComparison.Ordinal))
                    return Task.FromResult(Fail<GenerationAuditId>(ContractStatus.Conflict, "IDEMPOTENCY_CONFLICT", "IdempotencyKey đã được dùng cho fingerprint khác."));
                return Task.FromResult(Success(existing.GenerationId));
            }

            var scope = Regex.Replace(normalizedKey.Item2.ToUpperInvariant(), "[^A-Z0-9]+", "-").Trim('-');
            if (string.IsNullOrEmpty(scope)) scope = "BF";
            var seq = ++_sequence;
            var genId = new GenerationAuditId($"BF-{scope}-{seq:D6}");
            _reservations[normalizedKey] = new ReservedGeneration(
                project with { ProjectId = normalizedKey.Item2 }, jobId, normalizedKey.Item4, requestSha256, genId);
            return Task.FromResult(Success(genId));
        }
    }

    public async Task<ContractResult<RepositoryCommitReceipt>> CommitVerifiedAsync(
        StagedRepositoryChanges changes, GenerationAuditId generationId, CandidateBuildEvidence evidence, Guid actorId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (actorId == Guid.Empty)
            return Fail<RepositoryCommitReceipt>(ContractStatus.Forbidden, "FORBIDDEN", "Actor không hợp lệ.");

        var pinned = changes.Snapshot.PinnedBase;
        var projectKey = (pinned.Binding.Project.WorkspaceId, pinned.Binding.Project.ProjectId, pinned.JobId);
        if (_receipts.TryGetValue(projectKey, out var priorReceipt))
        {
            if (priorReceipt.GenerationId == generationId && priorReceipt.DiffSha256 == changes.DiffSha256)
                return Success(priorReceipt);
            return Fail<RepositoryCommitReceipt>(ContractStatus.Conflict, "AUDIT_CONFLICT", "Job này đã ghi commit receipt khác.");
        }

        if (_leases is not null && !_leases.IsLeaseCurrentlyActive(
                new(pinned.Binding.Project, pinned.Binding.RepositoryId, pinned.Binding.MainRef,
                    pinned.JobId, pinned.Fence, DateTimeOffset.MaxValue)))
        {
            return Fail<RepositoryCommitReceipt>(ContractStatus.Conflict, "LEASE_LOST", "Lease đã hết hạn trước khi commit.");
        }

        if (!Sha256Pattern.IsMatch(evidence.ReportSha256) ||
            !string.Equals(evidence.BaseSha, pinned.CommitSha, StringComparison.Ordinal) ||
            !string.Equals(evidence.DiffSha256, changes.DiffSha256, StringComparison.Ordinal))
        {
            return Fail<RepositoryCommitReceipt>(ContractStatus.Rejected, "GATE_MISSING", "Bằng chứng chất lượng không khớp base/diff của candidate.");
        }

        if (!_snapshots.TryGetWorkingDirectory(changes.Snapshot.SnapshotId, out var workDir))
            return Fail<RepositoryCommitReceipt>(ContractStatus.NotFound, "UNKNOWN_SNAPSHOT", "Không tìm thấy snapshot đang stage.");

        var headOut = await GitProcessRunner.RunAsync(workDir, cancellationToken, "rev-parse", "HEAD");
        if (headOut.ExitCode != 0 || !string.Equals(headOut.StdOut.Trim(), pinned.CommitSha, StringComparison.Ordinal))
            return Fail<RepositoryCommitReceipt>(ContractStatus.Conflict, "BASE_MISMATCH", "Base HEAD của snapshot đã thay đổi.");

        var diffBytes = await GitProcessRunner.RunBytesAsync(workDir, cancellationToken, "diff", "--cached", "--binary", "--no-ext-diff");
        var actualDiffSha = Convert.ToHexString(SHA256.HashData(diffBytes)).ToLowerInvariant();
        if (diffBytes.Length == 0)
        {
            var noChangeReceipt = new RepositoryCommitReceipt(
                pinned.Binding.Project, pinned.Binding.RepositoryId, pinned.JobId, pinned.Fence,
                generationId, pinned.CommitSha, null, actualDiffSha, evidence.ReportSha256,
                actorId, _timeProvider.GetUtcNow(), NoChanges: true);
            RecordReceipt(projectKey, noChangeReceipt);
            return Success(noChangeReceipt);
        }

        if (!string.Equals(actualDiffSha, changes.DiffSha256, StringComparison.Ordinal))
            return Fail<RepositoryCommitReceipt>(ContractStatus.Conflict, "DIFF_CHANGED", "Patch đã stage thay đổi so với bản đã duyệt.");

        var commit = await GitProcessRunner.RunAsync(
            workDir, cancellationToken,
            "-c", "user.name=BusinessForge Bot", "-c", "user.email=bot@businessforge.local", "-c", "commit.gpgsign=false",
            "commit", "-m", $"[{generationId.Value}] Generate {pinned.Binding.Project.ProjectId}",
            "-m", $"BusinessForge-Generation-ID: {generationId.Value}");
        if (commit.ExitCode != 0)
            return Fail<RepositoryCommitReceipt>(ContractStatus.Unavailable, "COMMIT_FAILED", "Không thể tạo verified candidate commit.");

        var candidateSha = (await GitProcessRunner.RunAsync(workDir, cancellationToken, "rev-parse", "HEAD")).StdOut.Trim();
        var parentSha = (await GitProcessRunner.RunAsync(workDir, cancellationToken, "rev-parse", "HEAD^")).StdOut.Trim();
        if (!string.Equals(parentSha, pinned.CommitSha, StringComparison.Ordinal))
            return Fail<RepositoryCommitReceipt>(ContractStatus.Conflict, "BASE_MISMATCH", "Commit cha không khớp pinned base.");

        var receipt = new RepositoryCommitReceipt(
            pinned.Binding.Project, pinned.Binding.RepositoryId, pinned.JobId, pinned.Fence,
            generationId, pinned.CommitSha, candidateSha, actualDiffSha, evidence.ReportSha256,
            actorId, _timeProvider.GetUtcNow(), NoChanges: false);
        RecordReceipt(projectKey, receipt);
        return Success(receipt);
    }

    internal RepositoryCommitReceipt? FindByJob(WorkspaceProject project, Guid jobId) =>
        _receipts.TryGetValue((project.WorkspaceId, project.ProjectId, jobId), out var receipt) ? receipt : null;

    internal RepositoryCommitReceipt? FindByGenerationId(string generationId) =>
        _receiptsByGenerationId.TryGetValue(generationId, out var receipt) ? receipt : null;

    private void RecordReceipt((Guid WorkspaceId, string ProjectId, Guid JobId) projectKey, RepositoryCommitReceipt receipt)
    {
        _receipts[projectKey] = receipt;
        _receiptsByGenerationId[receipt.GenerationId.Value] = receipt;
    }

    private static ContractResult<T> Success<T>(T value) => new(ContractStatus.Success, value, Array.Empty<ContractDiagnostic>());
    private static ContractResult<T> Fail<T>(ContractStatus status, string code, string message) =>
        new(status, default, [new ContractDiagnostic(code, message)]);
}
