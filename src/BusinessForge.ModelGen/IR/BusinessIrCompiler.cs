using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.IO;

internal sealed record BusinessIr(
    string SchemaVersion,
    string ProjectId,
    IReadOnlyList<StatusContract> Types,
    IReadOnlyList<EntityIr> Entities,
    IReadOnlyList<RelationshipIr> Relationships,
    IReadOnlyList<FeatureContract> Features,
    IReadOnlyList<CallableDescriptor> Callables,
    IReadOnlyList<WorkflowContract> Workflows,
    IReadOnlyList<PermissionMatrix> Permissions,
    IReadOnlyList<RuleContract> Rules,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<BusinessFlow>? BusinessFlows,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    JsonElement? UiDesign = null);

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
    string? InverseName,
    string? JoinTable,
    string? OnDelete);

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
                var entityStableId = OptionalString(entity, "id") ?? name;
                var fields = ReadArray(entity, "fields")
                    .Select(field =>
                    {
                        var fieldName = RequiredString(field, "name");
                        return new FieldIr(
                            OptionalString(field, "id") ?? $"{entityStableId}.{fieldName}",
                            entityStableId,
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
                    entityStableId,
                    name,
                    OptionalString(entity, "primaryKey") ?? "Id",
                    fields);
            })
            .OrderBy(entity => entity.StableId, StringComparer.Ordinal)
            .ToArray();

        RejectDuplicateIds(entities.Select(entity => entity.StableId), "entity");
        RejectDuplicateIds(entities.SelectMany(entity => entity.Fields).Select(field => field.StableId), "field");

        var relationships = ReadArray(manifest, "relationships")
            .Select(relationship => new RelationshipIr(
                OptionalString(relationship, "id") ?? $"{RequiredString(relationship, "from")}.{RequiredString(relationship, "name")}",
                RequiredString(relationship, "name"),
                RequiredString(relationship, "from"),
                RequiredString(relationship, "to"),
                RequiredString(relationship, "cardinality"),
                OptionalString(relationship, "foreignKey"),
                OptionalString(relationship, "inverseName"),
                OptionalString(relationship, "joinTable"),
                OptionalString(relationship, "onDelete")))
            .OrderBy(relationship => relationship.StableId, StringComparer.Ordinal)
            .ToArray();

        RejectDuplicateIds(relationships.Select(item => item.StableId), "relationship");
        RejectDuplicateIds(contracts.Statuses.Select(item => item.Id), "type");

        var ir = new BusinessIr(
            schemaVersion,
            contracts.Project,
            contracts.Statuses.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray(),
            entities,
            relationships,
            contracts.Features.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray(),
            contracts.Callables.OrderBy(item => item.Id, StringComparer.Ordinal)
                .ThenBy(item => item.Version, StringComparer.Ordinal).ToArray(),
            contracts.Workflows.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray(),
            contracts.PermissionMatrices.OrderBy(item => item.RoleId, StringComparer.Ordinal).ToArray(),
            contracts.Rules.OrderBy(item => item.EntityId, StringComparer.Ordinal)
                .ThenBy(item => item.Id, StringComparer.Ordinal).ToArray(),
            contracts.BusinessFlows,
            manifest.TryGetProperty("uiDesign", out var uiDesignEl) && uiDesignEl.ValueKind == JsonValueKind.Object
                ? uiDesignEl.Clone()
                : null);

        var serialized = JsonSerializer.Serialize(ir, CanonicalOptions);
        var canonicalJson = CanonicalizeJson(serialized);
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson)))
            .ToLowerInvariant();
        return new BusinessIrSnapshot(ir, canonicalJson, digest);
    }

    private static void RejectDuplicateIds(IEnumerable<string> ids, string kind)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidOperationException($"Invalid {kind} stable ID: empty");
            if (!seen.Add(id))
                throw new InvalidOperationException($"Duplicate {kind} stable ID: {id}");
        }
    }

    internal static string CanonicalizeJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            WriteCanonical(document.RootElement, writer);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteCanonical(JsonElement element, Utf8JsonWriter writer)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(item => item.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(property.Value, writer);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteCanonical(item, writer);
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                writer.WriteStringValue(element.GetString());
                break;
            case JsonValueKind.Number:
                writer.WriteRawValue(element.GetRawText(), skipInputValidation: true);
                break;
            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;
            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                writer.WriteNullValue();
                break;
            default:
                throw new InvalidOperationException($"Unsupported JSON token: {element.ValueKind}");
        }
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
