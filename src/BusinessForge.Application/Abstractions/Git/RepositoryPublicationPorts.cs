using BusinessForge.Application.Abstractions;

namespace BusinessForge.Application.Abstractions.Git;

public enum RepositoryContentsPermission { Read, Write }
public enum RepositoryConnectionState { Active, Revoked, NotConfigured }
public enum RemotePublicationState
{
    Ready, Submitted, VerifiedAtHead, VerifiedThenAdvanced, Conflict, Unknown, NotPublished
}

// Tasks: G-01
public sealed record InstallationBindingRequest(Guid WorkspaceId, long InstallationId, string SecretReference);
public sealed record RepositoryConnection(Guid WorkspaceId, Guid ConnectionId, long InstallationId,
    string Account, RepositoryConnectionState State);
public sealed record InstallationTokenRequest(Guid WorkspaceId, Guid ConnectionId, long RepositoryId,
    RepositoryContentsPermission Permission);

// The handle is backend-only and opaque: the underlying credential must never appear in response DTOs or logs.
public interface IScopedRepositoryCredentialLease : IAsyncDisposable
{
    InstallationTokenRequest Scope { get; }
    DateTimeOffset ExpiresAtUtc { get; }
}

public interface IInstallationConnectionPort
{
    Task<ContractResult<RepositoryConnection>> BindAsync(
        InstallationBindingRequest request, Guid administratorId, CancellationToken cancellationToken);
    Task<ContractResult<IScopedRepositoryCredentialLease>> LeaseTokenAsync(
        InstallationTokenRequest request, CancellationToken cancellationToken);
}

// Tasks: G-02
public sealed record RepositoryBindingRequest(Guid ConnectionId, long RepositoryId, long? ExpectedVersion);
public sealed record RepositoryBinding(WorkspaceProject Project, Guid ConnectionId, long RepositoryId,
    string DisplayName, Uri Origin, string MainRef, long Version);

public interface IRepositoryBindingPort
{
    Task<ContractResult<RepositoryBinding>> BindAsync(WorkspaceProject project,
        RepositoryBindingRequest request, Guid administratorId, CancellationToken cancellationToken);
    Task<ContractResult<RepositoryBinding>> ResolveAsync(WorkspaceProject project, CancellationToken cancellationToken);
}

// Tasks: G-03
public sealed record RepositoryLease(WorkspaceProject Project, long RepositoryId, string Ref,
    Guid JobId, long Fence, DateTimeOffset ExpiresAtUtc);
public sealed record PinnedRepositoryBase(RepositoryBinding Binding, Guid JobId, long Fence, string CommitSha);

public interface IRepositoryLeasePort
{
    Task<ContractResult<RepositoryLease>> AcquireAsync(RepositoryBinding binding,
        Guid jobId, TimeSpan ttl, CancellationToken cancellationToken);
    Task<ContractResult<RepositoryLease>> RenewAsync(RepositoryLease lease,
        TimeSpan ttl, CancellationToken cancellationToken);
    Task<ContractResult<bool>> ReleaseAsync(RepositoryLease lease, CancellationToken cancellationToken);
    Task<ContractResult<PinnedRepositoryBase>> FetchBaseAsync(RepositoryLease lease,
        RepositoryBinding binding, CancellationToken cancellationToken);
}

// Tasks: G-04
public sealed record RepositorySnapshot(Guid SnapshotId, PinnedRepositoryBase PinnedBase, Guid AttemptId);
public enum PublicationFileOwner { Generated, CustomOwned, Scaffold, Report }
public enum PublicationChangeKind { Added, Modified, Removed }
public sealed record PublicationFileChange(string RelativePath, PublicationFileOwner Owner,
    PublicationChangeKind Kind, string? BeforeSha256, string? AfterSha256);
public sealed record VerifiedRepositoryChangeSet(string PlanSha256, string InventorySha256,
    IReadOnlyList<PublicationFileChange> Changes);
public sealed record StagedRepositoryChanges(RepositorySnapshot Snapshot, string DiffSha256,
    IReadOnlyList<string> RelativePaths);

public interface IRepositorySnapshotPort
{
    Task<ContractResult<RepositorySnapshot>> CreateAsync(PinnedRepositoryBase pinnedBase,
        Guid attemptId, CancellationToken cancellationToken);
    Task<ContractResult<StagedRepositoryChanges>> StageGeneratedAsync(RepositorySnapshot snapshot,
        VerifiedRepositoryChangeSet changeSet, CancellationToken cancellationToken);
}

// Tasks: G-05
public sealed record GenerationAuditId(string Value);
public sealed record RepositoryQualityEvidence(string CandidateSha, string DiffSha256, string ReportSha256);
public sealed record CandidateBuildEvidence(string BaseSha, string DiffSha256, string ReportSha256);
public sealed record RepositoryCommitReceipt(WorkspaceProject Project, long RepositoryId, Guid JobId,
    long Fence, GenerationAuditId GenerationId, string BaseSha, string? CommitSha, string DiffSha256,
    string EvidenceSha256, Guid ActorId, DateTimeOffset RecordedAtUtc, bool NoChanges);

public interface IGenerationCommitAuditPort
{
    Task<ContractResult<GenerationAuditId>> ReserveIdAsync(WorkspaceProject project, Guid jobId,
        string idempotencyKey, string requestSha256, CancellationToken cancellationToken);
    Task<ContractResult<RepositoryCommitReceipt>> CommitVerifiedAsync(StagedRepositoryChanges changes,
        GenerationAuditId generationId, CandidateBuildEvidence evidence, Guid actorId,
        CancellationToken cancellationToken);
}

// Tasks: G-06
public sealed record RepositoryPublishPermit(Guid PermitId, WorkspaceProject Project, long RepositoryId,
    long BindingVersion, string Ref, string BaseSha, string CandidateSha, long Fence,
    DateTimeOffset ExpiresAtUtc);
public sealed record RemotePublicationReceipt(RemotePublicationState State, long RepositoryId, string Ref,
    string BaseSha, string CandidateSha, string? ObservedMainSha, int Attempt, DateTimeOffset ObservedAtUtc);

public interface IMainPublisherPort
{
    Task<ContractResult<RepositoryPublishPermit>> CheckBaseAsync(RepositoryCommitReceipt receipt,
        RepositoryBinding target, RepositoryLease lease, RepositoryQualityEvidence evidence,
        CancellationToken cancellationToken);

    // Only the exact candidate may be submitted, using a normal fast-forward push to the pinned main ref.
    Task<ContractResult<RemotePublicationReceipt>> PushAsync(RepositoryPublishPermit permit,
        Guid publisherId, CancellationToken cancellationToken);
}

// Tasks: G-07
public interface IRemoteReceiptVerifierPort
{
    Task<ContractResult<RemotePublicationReceipt>> VerifyAsync(RepositoryCommitReceipt receipt,
        CancellationToken cancellationToken);

    // Reconcile the existing receipt before retrying the same commit. Never create a new candidate.
    Task<ContractResult<RemotePublicationReceipt>> RetryAsync(WorkspaceProject project, Guid jobId,
        Guid publisherId, CancellationToken cancellationToken);
}
