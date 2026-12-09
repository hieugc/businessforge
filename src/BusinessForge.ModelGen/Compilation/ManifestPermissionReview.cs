namespace BusinessForge.ModelGen.Compilation;

public sealed record ManifestPermissionScope(string ScopeKind, string? ScopeFieldId);
public sealed record ManifestPermissionChange(
    string RoleId, string FeatureId, string Action, string Kind,
    ManifestPermissionScope? Before, ManifestPermissionScope? After);
public sealed record ManifestPermissionReviewDiagnostic(string Snapshot, string Code, string Path, string Message);
public sealed record ManifestPermissionReviewResult(
    IReadOnlyList<ManifestPermissionChange> Changes,
    IReadOnlyList<ManifestPermissionReviewDiagnostic> Diagnostics);

/// <summary>Compare the compiler's effective grants without changing either saved snapshot.</summary>
public static class ManifestPermissionReview
{
    public static async Task<ManifestPermissionReviewResult> CompareAsync(
        string projectId, string? parentSnapshot, string revisionSnapshot,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var parent = parentSnapshot is null
            ? new ManifestRevisionAnalysis([], [])
            : await ManifestRevisionValidation.AnalyzeAsync(projectId, parentSnapshot, cancellationToken);
        var revision = await ManifestRevisionValidation.AnalyzeAsync(projectId, revisionSnapshot, cancellationToken);

        if (parent.Diagnostics.Count > 0 || revision.Diagnostics.Count > 0)
        {
            return new ManifestPermissionReviewResult([], Diagnostics("parent", parent.Diagnostics)
                .Concat(Diagnostics("revision", revision.Diagnostics)).ToArray());
        }

        var before = Index(parent.Permissions);
        var after = Index(revision.Permissions);
        var changes = new List<ManifestPermissionChange>();
        foreach (var key in before.Keys.Union(after.Keys)
                     .OrderBy(key => key.RoleId, StringComparer.Ordinal)
                     .ThenBy(key => key.FeatureId, StringComparer.Ordinal)
                     .ThenBy(key => key.Action, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            before.TryGetValue(key, out var oldScope);
            after.TryGetValue(key, out var newScope);
            if (oldScope == newScope)
                continue;
            var kind = oldScope is null ? "Added" : newScope is null ? "Removed" : "ScopeChanged";
            changes.Add(new(key.RoleId, key.FeatureId, key.Action, kind, oldScope, newScope));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ManifestPermissionReviewResult(changes.ToArray(), []);
    }

    private static Dictionary<(string RoleId, string FeatureId, string Action), ManifestPermissionScope> Index(
        IReadOnlyList<PermissionMatrix> matrices) =>
        matrices.SelectMany(matrix => matrix.Grants.Select(grant => (matrix.RoleId, Grant: grant)))
            .ToDictionary(item => (item.RoleId, item.Grant.FeatureId, item.Grant.Action),
                item => new ManifestPermissionScope(item.Grant.ScopeKind, item.Grant.ScopeFieldId));

    private static IEnumerable<ManifestPermissionReviewDiagnostic> Diagnostics(
        string snapshot, IReadOnlyList<ManifestRevisionDiagnostic> diagnostics) =>
        diagnostics.Select(item => new ManifestPermissionReviewDiagnostic(snapshot, item.Code, item.Path, item.Message));
}
