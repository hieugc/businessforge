using System.Collections.Concurrent;
using System.Security.Cryptography;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;

namespace BusinessForge.ControlApi.GitHub;

public interface ISnapshotContentSource
{
    Task<byte[]?> ReadGeneratedBytesAsync(
        WorkspaceProject project, string relativePath, CancellationToken cancellationToken);
}

public sealed class SnapshotWorkspace : IRepositorySnapshotPort
{
    private sealed record SnapshotState(RepositorySnapshot Snapshot, string WorkingDirectory);

    private readonly string _snapshotsRoot;
    private readonly ISnapshotContentSource _contentSource;
    private readonly GenerationLeaseService? _leases;
    private readonly ConcurrentDictionary<Guid, SnapshotState> _snapshots = new();
    private readonly ConcurrentDictionary<(Guid WorkspaceId, string ProjectId, Guid JobId), Guid> _jobSnapshots = new();

    public SnapshotWorkspace(
        string snapshotsRoot,
        ISnapshotContentSource contentSource,
        GenerationLeaseService? leases = null)
    {
        if (string.IsNullOrWhiteSpace(snapshotsRoot))
            throw new ArgumentException("Snapshots root is required.", nameof(snapshotsRoot));
        _snapshotsRoot = Path.GetFullPath(snapshotsRoot);
        _contentSource = contentSource ?? throw new ArgumentNullException(nameof(contentSource));
        _leases = leases;
    }

    public async Task<ContractResult<RepositorySnapshot>> CreateAsync(
        PinnedRepositoryBase pinnedBase, Guid attemptId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (pinnedBase.JobId == Guid.Empty || attemptId == Guid.Empty)
            return Fail<RepositorySnapshot>(ContractStatus.Rejected, "INVALID_SNAPSHOT_REQUEST", "JobId và AttemptId phải hợp lệ.");
        if (!GitProcessRunner.CommitShaPattern.IsMatch(pinnedBase.CommitSha))
            return Fail<RepositorySnapshot>(ContractStatus.Rejected, "BASE_MISMATCH", "Base commit SHA không hợp lệ.");
        if (_leases is not null && !IsLeaseValid(pinnedBase))
            return Fail<RepositorySnapshot>(ContractStatus.Conflict, "LEASE_LOST", "Lease đã hết hạn trước khi tạo snapshot.");

        Directory.CreateDirectory(_snapshotsRoot);
        var snapshotId = Guid.NewGuid();
        var checkoutDir = Path.Combine(_snapshotsRoot, $"{pinnedBase.JobId:N}-{attemptId:N}-{snapshotId:N}");
        if (Directory.Exists(checkoutDir))
            return Fail<RepositorySnapshot>(ContractStatus.Conflict, "DIRTY_SNAPSHOT", "Thư mục snapshot đã tồn tại.");

        try
        {
            var origin = GitProcessRunner.OriginArg(pinnedBase.Binding.Origin);
            var clone = await GitProcessRunner.RunAsync(
                _snapshotsRoot, cancellationToken,
                "clone", "--no-local", "--no-checkout", "--single-branch", "--branch", "main", "--no-tags", "--", origin, checkoutDir);
            if (clone.ExitCode != 0)
                return Fail<RepositorySnapshot>(ContractStatus.Unavailable, "CLONE_FAILED", "Không thể tạo isolated checkout từ remote.");

            var head = await GitProcessRunner.RunAsync(checkoutDir, cancellationToken, "rev-parse", "refs/remotes/origin/main");
            if (head.ExitCode != 0 || !string.Equals(head.StdOut.Trim(), pinnedBase.CommitSha, StringComparison.Ordinal))
            {
                CleanupDirectory(checkoutDir);
                return Fail<RepositorySnapshot>(ContractStatus.Conflict, "BASE_MISMATCH", "Remote main khác với base đã ghim.");
            }

            var detach = await GitProcessRunner.RunAsync(checkoutDir, cancellationToken, "checkout", "--detach", pinnedBase.CommitSha);
            var status = await GitProcessRunner.RunAsync(checkoutDir, cancellationToken, "status", "--porcelain", "--untracked-files=all");
            if (detach.ExitCode != 0 || status.ExitCode != 0 || !string.IsNullOrWhiteSpace(status.StdOut))
            {
                CleanupDirectory(checkoutDir);
                return Fail<RepositorySnapshot>(ContractStatus.Conflict, "DIRTY_SNAPSHOT", "Snapshot không sạch sau khi checkout base.");
            }

            var snapshot = new RepositorySnapshot(snapshotId, pinnedBase, attemptId);
            _snapshots[snapshotId] = new SnapshotState(snapshot, checkoutDir);
            _jobSnapshots[(pinnedBase.Binding.Project.WorkspaceId, pinnedBase.Binding.Project.ProjectId, pinnedBase.JobId)] = snapshotId;
            return Success(snapshot);
        }
        catch
        {
            CleanupDirectory(checkoutDir);
            throw;
        }
    }

    public async Task<ContractResult<StagedRepositoryChanges>> StageGeneratedAsync(
        RepositorySnapshot snapshot, VerifiedRepositoryChangeSet changeSet, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_snapshots.TryGetValue(snapshot.SnapshotId, out var state))
            return Fail<StagedRepositoryChanges>(ContractStatus.NotFound, "UNKNOWN_SNAPSHOT", "Không tìm thấy snapshot cho attempt này.");
        if (_leases is not null && !IsLeaseValid(snapshot.PinnedBase))
            return Fail<StagedRepositoryChanges>(ContractStatus.Conflict, "LEASE_LOST", "Lease đã hết hạn trước khi stage.");

        var workDir = state.WorkingDirectory;
        var cleanCheck = await GitProcessRunner.RunAsync(workDir, cancellationToken, "status", "--porcelain", "--untracked-files=all");
        if (cleanCheck.ExitCode != 0 || !string.IsNullOrWhiteSpace(cleanCheck.StdOut))
            return Fail<StagedRepositoryChanges>(ContractStatus.Conflict, "DIRTY_SNAPSHOT", "Snapshot phải sạch trước khi stage thay đổi.");

        var stagedPaths = new List<string>(changeSet.Changes.Count);
        try
        {
            foreach (var change in changeSet.Changes)
            {
                if (change.Owner is PublicationFileOwner.CustomOwned)
                    return AbortAndFail(workDir, ContractStatus.Rejected, "OWNERSHIP_VIOLATION", $"Không được sửa hoặc xóa file custom-owned: {change.RelativePath}");

                var safeDest = ResolveSafePath(workDir, change.RelativePath);
                if (safeDest is null)
                    return AbortAndFail(workDir, ContractStatus.Rejected, "UNSAFE_PATH", $"Đường dẫn không an toàn: {change.RelativePath}");

                if (change.Kind == PublicationChangeKind.Removed)
                {
                    if (!File.Exists(safeDest))
                        return AbortAndFail(workDir, ContractStatus.Conflict, "HASH_MISMATCH", $"File cần xóa không tồn tại: {change.RelativePath}");
                    if (change.BeforeSha256 is not null && !HashMatches(await File.ReadAllBytesAsync(safeDest, cancellationToken), change.BeforeSha256))
                        return AbortAndFail(workDir, ContractStatus.Conflict, "HASH_MISMATCH", $"Hash file gốc không khớp: {change.RelativePath}");
                    var rm = await GitProcessRunner.RunAsync(workDir, cancellationToken, "rm", "--", change.RelativePath);
                    if (rm.ExitCode != 0)
                        return AbortAndFail(workDir, ContractStatus.Conflict, "STAGE_FAILED", rm.StdErr);
                }
                else
                {
                    if (File.Exists(safeDest) && change.Kind == PublicationChangeKind.Added)
                        return AbortAndFail(workDir, ContractStatus.Conflict, "OWNERSHIP_VIOLATION", $"Không được ghi đè file đã tồn tại: {change.RelativePath}");
                    if (File.Exists(safeDest) && change.BeforeSha256 is not null &&
                        !HashMatches(await File.ReadAllBytesAsync(safeDest, cancellationToken), change.BeforeSha256))
                    {
                        return AbortAndFail(workDir, ContractStatus.Conflict, "HASH_MISMATCH", $"Hash file gốc đã thay đổi: {change.RelativePath}");
                    }

                    var bytes = await _contentSource.ReadGeneratedBytesAsync(snapshot.PinnedBase.Binding.Project, change.RelativePath, cancellationToken);
                    if (bytes is null)
                        return AbortAndFail(workDir, ContractStatus.NotFound, "MISSING_GENERATED_CONTENT", $"Thiếu nội dung đã kiểm cho {change.RelativePath}");
                    if (change.AfterSha256 is null || !HashMatches(bytes, change.AfterSha256))
                        return AbortAndFail(workDir, ContractStatus.Conflict, "HASH_MISMATCH", $"Hash nội dung mới không khớp: {change.RelativePath}");

                    Directory.CreateDirectory(Path.GetDirectoryName(safeDest)!);
                    await File.WriteAllBytesAsync(safeDest, bytes, cancellationToken);
                    var add = await GitProcessRunner.RunAsync(workDir, cancellationToken, "add", "--", change.RelativePath);
                    if (add.ExitCode != 0)
                        return AbortAndFail(workDir, ContractStatus.Conflict, "STAGE_FAILED", add.StdErr);
                }
                stagedPaths.Add(change.RelativePath);
            }

            var diffBytes = await GitProcessRunner.RunBytesAsync(workDir, cancellationToken, "diff", "--cached", "--binary", "--no-ext-diff");
            var diffSha = Convert.ToHexString(SHA256.HashData(diffBytes)).ToLowerInvariant();
            _jobSnapshots[(snapshot.PinnedBase.Binding.Project.WorkspaceId, snapshot.PinnedBase.Binding.Project.ProjectId, snapshot.PinnedBase.JobId)] = snapshot.SnapshotId;
            return Success(new StagedRepositoryChanges(snapshot, diffSha, stagedPaths.OrderBy(p => p, StringComparer.Ordinal).ToArray()));
        }
        catch
        {
            CleanupAttempt(snapshot.SnapshotId);
            throw;
        }
    }

    internal bool TryGetWorkingDirectory(Guid snapshotId, out string workingDirectory)
    {
        if (_snapshots.TryGetValue(snapshotId, out var state))
        {
            workingDirectory = state.WorkingDirectory;
            return true;
        }
        workingDirectory = string.Empty;
        return false;
    }

    internal bool TryGetJobWorkingDirectory(WorkspaceProject project, Guid jobId, out string workingDirectory)
    {
        if (_jobSnapshots.TryGetValue((project.WorkspaceId, project.ProjectId, jobId), out var snapshotId))
            return TryGetWorkingDirectory(snapshotId, out workingDirectory);
        workingDirectory = string.Empty;
        return false;
    }

    public void CleanupAttempt(Guid snapshotId)
    {
        if (_snapshots.TryRemove(snapshotId, out var state))
            CleanupDirectory(state.WorkingDirectory);
    }

    private bool IsLeaseValid(PinnedRepositoryBase pinned)
    {
        if (_leases is null) return true;
        var lease = new RepositoryLease(
            pinned.Binding.Project, pinned.Binding.RepositoryId, pinned.Binding.MainRef,
            pinned.JobId, pinned.Fence, DateTimeOffset.MaxValue);
        return _leases.IsLeaseCurrentlyActive(lease);
    }

    private static string? ResolveSafePath(string workDir, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath) || relativePath.Contains('\\'))
            return null;
        var segments = relativePath.Split('/', StringSplitOptions.None);
        if (segments.Any(s => s is "" or "." or ".."))
            return null;
        if (segments.Contains(".git", StringComparer.OrdinalIgnoreCase))
            return null;

        var fullRoot = Path.GetFullPath(workDir);
        var current = fullRoot;
        foreach (var segment in segments)
        {
            current = Path.Combine(current, segment);
            if (Directory.Exists(current) && new DirectoryInfo(current).LinkTarget is not null)
                return null;
            if (File.Exists(current) && new FileInfo(current).LinkTarget is not null)
                return null;
        }
        var resolved = Path.GetFullPath(current);
        return resolved.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? resolved : null;
    }

    private static bool HashMatches(byte[] bytes, string expectedSha256)
    {
        var actual = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        return string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase);
    }

    private ContractResult<StagedRepositoryChanges> AbortAndFail(
        string workDir, ContractStatus status, string code, string message)
    {
        // Reset staged changes on this isolated checkout on error without touching sibling attempts.
        _ = GitProcessRunner.RunAsync(workDir, CancellationToken.None, "reset", "--hard", "HEAD").GetAwaiter().GetResult();
        _ = GitProcessRunner.RunAsync(workDir, CancellationToken.None, "clean", "-fd").GetAwaiter().GetResult();
        return Fail<StagedRepositoryChanges>(status, code, message);
    }

    private static void CleanupDirectory(string dir)
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private static ContractResult<T> Success<T>(T value) => new(ContractStatus.Success, value, Array.Empty<ContractDiagnostic>());
    private static ContractResult<T> Fail<T>(ContractStatus status, string code, string message) =>
        new(status, default, [new ContractDiagnostic(code, message)]);
}
