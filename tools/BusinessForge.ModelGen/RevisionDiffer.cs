using System.Text.Json;

internal sealed record TypedChange(
    string StableId,
    string Kind,
    string Path,
    string? Before,
    string? After,
    string Risk);

/// <summary>
/// Compares immutable Business IR snapshots by stable identity, never by display name.
/// </summary>
internal static class RevisionDiffer
{
    internal static IReadOnlyList<TypedChange> Compare(BusinessIr previous, BusinessIr current)
    {
        var oldFields = previous.Entities.SelectMany(entity => entity.Fields)
            .ToDictionary(field => field.StableId, StringComparer.Ordinal);
        var newFields = current.Entities.SelectMany(entity => entity.Fields)
            .ToDictionary(field => field.StableId, StringComparer.Ordinal);
        var changes = new List<TypedChange>();

        foreach (var stableId in oldFields.Keys.Union(newFields.Keys, StringComparer.Ordinal)
                     .OrderBy(id => id, StringComparer.Ordinal))
        {
            var hasOld = oldFields.TryGetValue(stableId, out var oldField);
            var hasNew = newFields.TryGetValue(stableId, out var newField);
            if (!hasOld)
            {
                changes.Add(new TypedChange(
                    stableId, "Added", PathFor(newField!), null, newField!.Name, "NonBreaking"));
                continue;
            }
            if (!hasNew)
            {
                changes.Add(new TypedChange(
                    stableId, "Deleted", PathFor(oldField!), oldField!.Name, null, "Breaking"));
                continue;
            }

            if (!string.Equals(oldField!.EntityId, newField!.EntityId, StringComparison.Ordinal))
                changes.Add(new TypedChange(
                    stableId, "OwnerChanged", PathFor(newField), oldField.EntityId, newField.EntityId, "Breaking"));
            if (!string.Equals(oldField.Name, newField.Name, StringComparison.Ordinal))
                changes.Add(new TypedChange(
                    stableId, "Renamed", PathFor(newField), oldField.Name, newField.Name, "NonBreaking"));
            if (!string.Equals(oldField.Type, newField.Type, StringComparison.Ordinal))
                changes.Add(new TypedChange(
                    stableId, "TypeChanged", PathFor(newField), oldField.Type, newField.Type, "Breaking"));
            if (oldField.Required != newField.Required)
            {
                var tightened = !oldField.Required && newField.Required;
                changes.Add(new TypedChange(
                    stableId,
                    tightened ? "NullabilityTightened" : "NullabilityRelaxed",
                    PathFor(newField),
                    oldField.Required.ToString().ToLowerInvariant(),
                    newField.Required.ToString().ToLowerInvariant(),
                    tightened ? "Breaking" : "NonBreaking"));
            }
            if (oldField.Unique != newField.Unique)
                changes.Add(new TypedChange(
                    stableId,
                    newField.Unique ? "UniqueConstraintAdded" : "UniqueConstraintRemoved",
                    PathFor(newField),
                    oldField.Unique.ToString().ToLowerInvariant(),
                    newField.Unique.ToString().ToLowerInvariant(),
                    newField.Unique ? "Breaking" : "NonBreaking"));
            if (oldField.Precision != newField.Precision || oldField.Scale != newField.Scale)
                changes.Add(new TypedChange(
                    stableId, "PrecisionChanged", PathFor(newField),
                    $"{oldField.Precision}:{oldField.Scale}",
                    $"{newField.Precision}:{newField.Scale}",
                    "Breaking"));
        }

        CompareRelationships(previous.Relationships, current.Relationships, changes);
        CompareFeatureSteps(previous.Features, current.Features, changes);

        return changes
            .OrderBy(change => change.StableId, StringComparer.Ordinal)
            .ThenBy(change => change.Kind, StringComparer.Ordinal)
            .ToArray();
    }

    private static void CompareFeatureSteps(
        IReadOnlyList<FeatureContract> previous,
        IReadOnlyList<FeatureContract> current,
        List<TypedChange> changes)
    {
        var oldById = previous.ToDictionary(item => item.Id, StringComparer.Ordinal);
        foreach (var feature in current)
        {
            if (!oldById.TryGetValue(feature.Id, out var oldFeature))
                continue;
            if (!oldFeature.Steps.SequenceEqual(feature.Steps, StringComparer.Ordinal))
                changes.Add(new TypedChange(feature.Id, "ExecutionStepsChanged",
                    $"features/{feature.Id}/steps", JsonSerializer.Serialize(oldFeature.Steps),
                    JsonSerializer.Serialize(feature.Steps), "Breaking"));
        }
    }

    private static void CompareRelationships(
        IReadOnlyList<RelationshipIr> previous,
        IReadOnlyList<RelationshipIr> current,
        List<TypedChange> changes)
    {
        var oldById = previous.ToDictionary(item => item.StableId, StringComparer.Ordinal);
        var newById = current.ToDictionary(item => item.StableId, StringComparer.Ordinal);
        foreach (var id in oldById.Keys.Union(newById.Keys, StringComparer.Ordinal)
                     .OrderBy(id => id, StringComparer.Ordinal))
        {
            if (!oldById.TryGetValue(id, out var oldItem))
            {
                var added = newById[id];
                changes.Add(new TypedChange(id, "Added", RelationshipPath(added), null, added.Name, "Breaking"));
                continue;
            }
            if (!newById.TryGetValue(id, out var newItem))
            {
                changes.Add(new TypedChange(id, "Deleted", RelationshipPath(oldItem), oldItem.Name, null, "Breaking"));
                continue;
            }

            var path = RelationshipPath(newItem);
            void CompareValue(string kind, string property, string? before, string? after, string risk = "Breaking")
            {
                if (!string.Equals(before, after, StringComparison.Ordinal))
                    changes.Add(new TypedChange(id, kind, $"{path}/{property}", before, after, risk));
            }

            CompareValue("Renamed", "name", oldItem.Name, newItem.Name, "NonBreaking");
            CompareValue("SourceChanged", "from", oldItem.From, newItem.From);
            CompareValue("TargetChanged", "to", oldItem.To, newItem.To);
            CompareValue("CardinalityChanged", "cardinality", oldItem.Cardinality, newItem.Cardinality);
            CompareValue("ForeignKeyChanged", "foreignKey", oldItem.ForeignKey, newItem.ForeignKey);
            CompareValue("InverseNameChanged", "inverseName", oldItem.InverseName, newItem.InverseName);
            CompareValue("JoinTableChanged", "joinTable", oldItem.JoinTable, newItem.JoinTable);
            CompareValue("DeleteBehaviorChanged", "onDelete", oldItem.OnDelete, newItem.OnDelete);
        }
    }

    private static string RelationshipPath(RelationshipIr item) =>
        $"relationships/{item.StableId}";

    private static string PathFor(FieldIr field) =>
        $"entities/{field.EntityId}/fields/{field.Name}";
}
