using BusinessForge.Application.Abstractions;

namespace BusinessForge.Application.Features.Projects.Validate;

public sealed record EffectivePermissionScope(string ScopeKind, string? ScopeFieldId);
public sealed record EffectivePermissionChange(
    string RoleId, string FeatureId, string Action, string Kind,
    EffectivePermissionScope? Before, EffectivePermissionScope? After);

public interface IRevisionPermissionReader
{
    Task<ContractResult<IReadOnlyList<EffectivePermissionChange>>> CompareAsync(
        string projectId, string? parentSnapshot, string revisionSnapshot, CancellationToken cancellationToken);
}
