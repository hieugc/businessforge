internal sealed record MigrationRisk(string StableId, string Path, string Code, string Severity, string Reason);
internal sealed record MigrationReviewPreview(string ProjectId, string BaseDigest, string HeadDigest,
    string Status, bool SqlGenerated, bool CanApply, IReadOnlyList<MigrationRisk> Risks);

/// <summary>Conservative Business IR pre-review. EF migration operations and SQL are still required
/// before a database migration can be approved or applied.</summary>
internal static class MigrationRiskClassifier
{
    internal static MigrationReviewPreview Review(BusinessIrSnapshot previous, BusinessIrSnapshot current)
    {
        var risks = new List<MigrationRisk>();
        var fields = current.Ir.Entities.SelectMany(e => e.Fields).ToDictionary(f => f.StableId, StringComparer.Ordinal);
        foreach (var change in RevisionDiffer.Compare(previous.Ir, current.Ir))
        {
            if (change.Path.StartsWith("features/", StringComparison.Ordinal) ||
                change.Path.StartsWith("workflows/", StringComparison.Ordinal) ||
                change.Path.StartsWith("permissions/", StringComparison.Ordinal) ||
                change.Path.StartsWith("rules/", StringComparison.Ordinal))
                continue;
            var code = change.Kind switch
            {
                "Added" when change.Path.Contains("/fields/", StringComparison.Ordinal) && change.Risk == "Breaking"
                    && fields.TryGetValue(change.StableId, out var field) && field.Required => "BACKFILL_REQUIRED",
                "Added" when change.Risk == "NonBreaking" => null,
                "EntityAdded" or "NullabilityRelaxed" or "UniqueConstraintRemoved" => null,
                "Deleted" or "EntityDeleted" => "DESTRUCTIVE_CHANGE",
                "Renamed" or "EntityRenamed" => "RENAME_MAPPING_REQUIRED",
                "NullabilityTightened" => "BACKFILL_REQUIRED",
                "UniqueConstraintAdded" => "DUPLICATE_CHECK_REQUIRED",
                _ when change.Risk == "Breaking" => "SCHEMA_COMPATIBILITY_REVIEW",
                _ => null
            };
            if (code is not null)
                risks.Add(new MigrationRisk(change.StableId, change.Path, code, "High",
                    $"Review {change.Kind} against actual EF model and existing rows before generating SQL."));
        }
        return new MigrationReviewPreview(current.Ir.ProjectId, previous.Digest, current.Digest,
            previous.Digest == current.Digest ? "NoChanges" : risks.Count > 0 ? "ApprovalRequired" : "RequiresEfDiff",
            false, false, risks.ToArray());
    }
}
