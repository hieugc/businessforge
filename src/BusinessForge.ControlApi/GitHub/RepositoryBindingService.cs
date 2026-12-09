using System.Collections.Concurrent;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Git;

namespace BusinessForge.ControlApi.GitHub;

public sealed record GitHubRepositoryDescriptor(
    long RepositoryId,
    string DisplayName,
    Uri Origin,
    string DefaultBranch,
    bool Accessible);

public interface IGitHubRepositoryClient
{
    Task<GitHubRepositoryDescriptor?> ResolveRepositoryAsync(
        long repositoryId, CancellationToken cancellationToken);
}

public sealed class RepositoryBindingService : IRepositoryBindingPort
{
    private const string RequiredBranch = "refs/heads/main";

    private readonly IInstallationConnectionPort _connections;
    private readonly IGitHubRepositoryClient _repositoryClient;
    private readonly ConcurrentDictionary<(Guid WorkspaceId, string ProjectId), RepositoryBinding> _bindings = new();
    private readonly ConcurrentDictionary<(Guid WorkspaceId, long RepositoryId), string> _repoOwners = new();
    private readonly object _gate = new();

    public RepositoryBindingService(
        IInstallationConnectionPort connections,
        IGitHubRepositoryClient repositoryClient)
    {
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _repositoryClient = repositoryClient ?? throw new ArgumentNullException(nameof(repositoryClient));
    }

    public async Task<ContractResult<RepositoryBinding>> BindAsync(
        WorkspaceProject project,
        RepositoryBindingRequest request,
        Guid administratorId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(project.ProjectId) || administratorId == Guid.Empty)
            return Fail(ContractStatus.Forbidden, "FORBIDDEN", "Workspace, project hoặc actor không hợp lệ.");
        if (request.ConnectionId == Guid.Empty || request.RepositoryId <= 0)
            return Fail(ContractStatus.Rejected, "INVALID_BINDING", "ConnectionId và RepositoryId phải hợp lệ.");

        var normalizedProject = project with { ProjectId = project.ProjectId.Trim() };
        var leaseResult = await _connections.LeaseTokenAsync(
            new InstallationTokenRequest(normalizedProject.WorkspaceId, request.ConnectionId, request.RepositoryId, RepositoryContentsPermission.Read),
            cancellationToken);
        if (leaseResult.Status != ContractStatus.Success || leaseResult.Value is null)
            return new(leaseResult.Status, null, leaseResult.Diagnostics);
        await using var _ = leaseResult.Value;

        var descriptor = await _repositoryClient.ResolveRepositoryAsync(request.RepositoryId, cancellationToken);
        if (descriptor is null || !descriptor.Accessible)
            return Fail(ContractStatus.NotFound, "REPOSITORY_NOT_FOUND", "Không thể truy cập repository được chọn.");

        lock (_gate)
        {
            var key = (normalizedProject.WorkspaceId, normalizedProject.ProjectId);
            _bindings.TryGetValue(key, out var existing);

            if (existing is null)
            {
                if (request.ExpectedVersion is not null)
                    return Fail(ContractStatus.Conflict, "REVISION_CONFLICT", "Binding chưa tồn tại để cập nhật theo expectedVersion.");
            }
            else if (request.ExpectedVersion is null || existing.Version != request.ExpectedVersion.Value)
            {
                return Fail(ContractStatus.Conflict, "REVISION_CONFLICT", "Phiên bản repository binding đã thay đổi.");
            }

            var repoKey = (normalizedProject.WorkspaceId, request.RepositoryId);
            if (_repoOwners.TryGetValue(repoKey, out var boundProject) &&
                !string.Equals(boundProject, normalizedProject.ProjectId, StringComparison.Ordinal))
            {
                return Fail(ContractStatus.Conflict, "REPOSITORY_ALREADY_BOUND", "Repository này đã được gắn cho project khác.");
            }

            if (existing is not null && existing.RepositoryId != request.RepositoryId)
                _repoOwners.TryRemove((normalizedProject.WorkspaceId, existing.RepositoryId), out var _);

            var nextVersion = existing is null ? 1L : existing.Version + 1L;
            var binding = new RepositoryBinding(
                normalizedProject,
                request.ConnectionId,
                descriptor.RepositoryId,
                descriptor.DisplayName,
                descriptor.Origin,
                RequiredBranch,
                nextVersion);
            _bindings[key] = binding;
            _repoOwners[repoKey] = normalizedProject.ProjectId;
            return new(ContractStatus.Success, binding, Array.Empty<ContractDiagnostic>());
        }
    }

    public async Task<ContractResult<RepositoryBinding>> ResolveAsync(
        WorkspaceProject project,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(project.ProjectId))
            return Fail(ContractStatus.Forbidden, "FORBIDDEN", "Workspace hoặc project không hợp lệ.");

        var normalizedProject = project with { ProjectId = project.ProjectId.Trim() };
        if (!_bindings.TryGetValue((normalizedProject.WorkspaceId, normalizedProject.ProjectId), out var binding))
            return Fail(ContractStatus.NotFound, "MISSING_BINDING", "Project chưa được gắn repository.");

        var leaseResult = await _connections.LeaseTokenAsync(
            new InstallationTokenRequest(normalizedProject.WorkspaceId, binding.ConnectionId, binding.RepositoryId, RepositoryContentsPermission.Read),
            cancellationToken);
        if (leaseResult.Status != ContractStatus.Success || leaseResult.Value is null)
            return new(leaseResult.Status, null, leaseResult.Diagnostics);
        await using var _ = leaseResult.Value;

        var descriptor = await _repositoryClient.ResolveRepositoryAsync(binding.RepositoryId, cancellationToken);
        if (descriptor is null || !descriptor.Accessible)
            return Fail(ContractStatus.Unavailable, "REPOSITORY_UNAVAILABLE", "Không xác minh được repository từ remote.");

        var verified = binding with
        {
            DisplayName = descriptor.DisplayName,
            Origin = descriptor.Origin,
            MainRef = RequiredBranch
        };
        return new(ContractStatus.Success, verified, Array.Empty<ContractDiagnostic>());
    }

    private static ContractResult<RepositoryBinding> Fail(ContractStatus status, string code, string message) =>
        new(status, null, [new ContractDiagnostic(code, message)]);
}
