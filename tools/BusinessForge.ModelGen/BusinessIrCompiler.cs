using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal sealed record BusinessIr(
    string SchemaVersion,
    string ProjectId,
    IReadOnlyList<StatusContract> Types,
    IReadOnlyList<EntityIr> Entities,
    IReadOnlyList<RelationshipIr> Relationships,
    IReadOnlyList<FeatureContract> Features,
    IReadOnlyList<WorkflowContract> Workflows,
    IReadOnlyList<PermissionMatrix> Permissions,
    IReadOnlyList<RuleContract> Rules);

internal sealed record EntityIr(
    string StableId,
    string Name,
    string PrimaryKey,
    IReadOnlyList<FieldIr> Fields);

internal sealed record FieldIr(
    string StableId,
    string EntityId,
    string Name,
    string Type,
    bool Required,
    bool Unique,
    int? Precision,
    int? Scale);

internal sealed record RelationshipIr(
    string StableId,
    string Name,
    string From,
    string To,
    string Cardinality,
    string? ForeignKey,
    string? InverseName);

internal sealed record BusinessIrSnapshot(
    BusinessIr Ir,
    string CanonicalJson,
    string Digest);

internal sealed record BusinessIrDiffPreview(
    string ProjectId,
    string BaseDigest,
    string HeadDigest,
    IReadOnlyList<TypedChange> Changes);

/// <summary>
/// Compiles already schema- and semantically-validated v1 manifests into a typed,
/// deterministic Business IR. This class is pure and performs no file or database I/O.
/// </summary>
internal static class BusinessIrCompiler
{
    private static readonly JsonSerializerOptions CanonicalOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    internal static BusinessIrSnapshot Compile(JsonElement manifest, ManifestSemanticContracts contracts)
    {
        var schemaVersion = RequiredString(manifest, "schemaVersion");
        var entities = ReadArray(manifest, "entities")
            .Select(entity =>
            {
                var name = RequiredString(entity, "name");
                var fields = ReadArray(entity, "fields")
                    .Select(field =>
                    {
                        var fieldName = RequiredString(field, "name");
                        return new FieldIr(
                            OptionalString(field, "id") ?? $"{name}.{fieldName}",
                            name,
                            fieldName,
                            RequiredString(field, "type"),
                            GetBoolean(field, "required"),
                            GetBoolean(field, "unique"),
                            OptionalInt(field, "precision"),
                            OptionalInt(field, "scale"));
                    })
                    .OrderBy(field => field.StableId, StringComparer.Ordinal)
                    .ToArray();
                return new EntityIr(
                    OptionalString(entity, "id") ?? name,
                    name,
                    OptionalString(entity, "primaryKey") ?? "Id",
                    fields);
            })
            .OrderBy(entity => entity.StableId, StringComparer.Ordinal)
            .ToArray();

        var relationships = ReadArray(manifest, "relationships")
            .Select(relationship => new RelationshipIr(
                OptionalString(relationship, "id") ?? RequiredString(relationship, "name"),
                RequiredString(relationship, "name"),
                RequiredString(relationship, "from"),
                RequiredString(relationship, "to"),
                RequiredString(relationship, "cardinality"),
                OptionalString(relationship, "foreignKey"),
                OptionalString(relationship, "inverseName")))
            .OrderBy(relationship => relationship.StableId, StringComparer.Ordinal)
            .ToArray();

        var ir = new BusinessIr(
            schemaVersion,
            contracts.Project,
            contracts.Statuses.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray(),
            entities,
            relationships,
            contracts.Features.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray(),
            contracts.Workflows.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray(),
            contracts.PermissionMatrices.OrderBy(item => item.RoleId, StringComparer.Ordinal).ToArray(),
            contracts.Rules.OrderBy(item => item.EntityId, StringComparer.Ordinal)
                .ThenBy(item => item.Id, StringComparer.Ordinal).ToArray());

        var canonicalJson = JsonSerializer.Serialize(ir, CanonicalOptions);
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson)))
            .ToLowerInvariant();
        return new BusinessIrSnapshot(ir, canonicalJson, digest);
    }

    private static JsonElement[] ReadArray(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
            return [];
        if (value.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{property} must be an array");
        return value.EnumerateArray().ToArray();
    }

    private static string RequiredString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new InvalidOperationException($"Missing or invalid {property}");

    private static string? OptionalString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? OptionalInt(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : null;

    private static bool GetBoolean(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;
}
