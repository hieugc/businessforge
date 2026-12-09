using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Features.Projects.Validate;
using BusinessForge.ModelGen.Compilation;

namespace BusinessForge.Infrastructure.Validation;

public sealed class ModelGenRevisionPermissionReader : IRevisionPermissionReader
{
    public async Task<ContractResult<IReadOnlyList<EffectivePermissionChange>>> CompareAsync(
        string projectId, string? parentSnapshot, string revisionSnapshot, CancellationToken cancellationToken)
    {
        try
        {
            var result = await ManifestPermissionReview.CompareAsync(
                projectId, parentSnapshot, revisionSnapshot, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (result.Diagnostics.Count != 0)
                return new(ContractStatus.Rejected, null, result.Diagnostics
                    .Select(item => new ContractDiagnostic(item.Code, item.Message, item.Snapshot + ":" + item.Path))
                    .ToArray());

            return new(ContractStatus.Success, result.Changes.Select(item => new EffectivePermissionChange(
                item.RoleId, item.FeatureId, item.Action, item.Kind, Convert(item.Before), Convert(item.After))).ToArray(), []);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new(ContractStatus.Unavailable, null, []);
        }
    }

    private static EffectivePermissionScope? Convert(ManifestPermissionScope? scope) =>
        scope is null ? null : new(scope.ScopeKind, scope.ScopeFieldId);
}
