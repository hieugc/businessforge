using System.Globalization;
using System.Text.Json;

internal sealed record SeedFixtureRow(
    string EntityId,
    string EntityName,
    string StableKey,
    string Profile,
    IReadOnlyDictionary<string, JsonElement> Fields);

internal sealed record SeedFixtureBatch(
    int Order,
    string EntityId,
    string EntityName,
    IReadOnlyList<SeedFixtureRow> Rows);

internal sealed record SeedFixtureProfile(
    string Profile,
    int RowCount,
    IReadOnlyList<SeedFixtureBatch> Batches);

internal sealed record SeedFixturePreview(
    string ProjectId,
    IReadOnlyDictionary<string, SeedFixtureProfile> Profiles);

/// <summary>
/// Compiles manifest-owned lookup seeds and separately authored demo/test fixtures.
/// This class is pure: it validates and orders data but never connects to a database.
/// </summary>
internal static class SeedFixtureEmitter
{
    private static readonly string[] Profiles = ["reference", "demo", "test"];

    internal static SeedFixturePreview Compile(BusinessIr model, JsonElement document)
    {
        if (GetString(document, "schemaVersion") != "1.0")
            throw new InvalidOperationException("Seed fixture schemaVersion must be 1.0");
        if (GetString(document, "project") != model.ProjectId)
            throw new InvalidOperationException("Seed fixture project does not match Business IR");

        var rows = new List<SeedFixtureRow>();
        rows.AddRange(BuildReferenceRows(model));

        foreach (var fixture in ReadArray(document, "fixtures"))
        {
            var profile = GetString(fixture, "profile");
            if (profile is not ("demo" or "test"))
                throw new InvalidOperationException("Authored fixtures may use only demo or test profile; reference data comes from lookup contracts");

            var fieldsElement = fixture.GetProperty("fields");
            if (fieldsElement.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("Seed fixture fields must be an object");

            var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var property in fieldsElement.EnumerateObject())
            {
                if (!fields.TryAdd(property.Name, property.Value.Clone()))
                    throw new InvalidOperationException($"Duplicate fixture field: {property.Name}");
            }

            rows.Add(new SeedFixtureRow(
                GetString(fixture, "entityId"),
                string.Empty,
                GetString(fixture, "stableKey"),
                profile,
                fields));
        }

        var entities = model.Entities.ToDictionary(entity => entity.StableId, StringComparer.Ordinal);
        var byName = model.Entities.ToDictionary(entity => entity.Name, StringComparer.Ordinal);
        rows = rows.Select(row =>
        {
            if (!entities.TryGetValue(row.EntityId, out var entity))
                throw new InvalidOperationException($"Unknown fixture entity stable ID: {row.EntityId}");
            return row with { EntityName = entity.Name };
        }).ToList();

        var result = new Dictionary<string, SeedFixtureProfile>(StringComparer.Ordinal);
        foreach (var profile in Profiles)
        {
            var selected = rows.Where(row => row.Profile == profile).ToArray();
            result.Add(profile, Order(profile, selected, model, entities, byName));
        }

        return new SeedFixturePreview(model.ProjectId, result);
    }

    private static IEnumerable<SeedFixtureRow> BuildReferenceRows(BusinessIr model)
    {
        foreach (var lookup in model.Types.Where(type => type.Kind == "lookup")
                     .OrderBy(type => type.Id, StringComparer.Ordinal))
        {
            var entity = model.Entities.SingleOrDefault(candidate =>
                candidate.Name == lookup.LookupEntityId || candidate.StableId == lookup.LookupEntityId)
                ?? throw new InvalidOperationException($"Lookup '{lookup.Name}' entity was not found");
            var keyName = lookup.KeyField ?? throw new InvalidOperationException($"Lookup '{lookup.Name}' has no keyField");
            var labelName = lookup.LabelField ?? throw new InvalidOperationException($"Lookup '{lookup.Name}' has no labelField");
            if (entity.PrimaryKey != keyName)
                throw new InvalidOperationException($"Lookup '{lookup.Name}' keyField must be the entity primary key for safe reference seeding");
            if (entity.Fields.Any(field => field.Required && field.Name != keyName && field.Name != labelName))
                throw new InvalidOperationException($"Lookup '{lookup.Name}' requires additional fields; add an explicit fixture instead");
            if (model.Relationships.Any(relation => DependentName(relation) == entity.Name))
                throw new InvalidOperationException($"Lookup '{lookup.Name}' entity participates as a dependent; explicit fixture ordering is required");

            foreach (var value in lookup.Values.OrderBy(value => value.Id, StringComparer.Ordinal))
            {
                var key = ParseWireValue(value.WireValue, lookup.BaseType ?? "string", $"{lookup.Name}.{value.Id}");
                var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    [keyName] = key,
                    [labelName] = JsonSerializer.SerializeToElement(value.Label)
                };
                yield return new SeedFixtureRow(
                    entity.StableId,
                    entity.Name,
                    $"reference:{lookup.Id}:{value.Id}",
                    "reference",
                    fields);
            }
        }
    }

    private static SeedFixtureProfile Order(
        string profile,
        IReadOnlyList<SeedFixtureRow> rows,
        BusinessIr model,
        IReadOnlyDictionary<string, EntityIr> entities,
        IReadOnlyDictionary<string, EntityIr> byName)
    {
        var stableKeys = new HashSet<(string EntityId, string StableKey)>();
        var primaryKeys = new HashSet<(string EntityId, string Value)>();
        var uniqueValues = new HashSet<(string EntityId, string Field, string Value)>();
        var rowsByEntity = rows.GroupBy(row => row.EntityId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.StableKey, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.StableKey))
                throw new InvalidOperationException("Seed fixture stableKey cannot be empty");
            if (!stableKeys.Add((row.EntityId, row.StableKey)))
                throw new InvalidOperationException($"Duplicate seed stableKey: {row.EntityName}/{row.StableKey}");

            var entity = entities[row.EntityId];
            var fields = entity.Fields.ToDictionary(field => field.Name, StringComparer.Ordinal);
            foreach (var supplied in row.Fields)
            {
                if (!fields.TryGetValue(supplied.Key, out var field))
                    throw new InvalidOperationException($"Unknown fixture field: {entity.Name}.{supplied.Key}");
                if (!IsValidValue(supplied.Value, field, model))
                    throw new InvalidOperationException($"Invalid fixture value: {entity.Name}.{field.Name}");
                if (field.Unique && supplied.Value.ValueKind != JsonValueKind.Null)
                {
                    var uniqueKey = (entity.StableId, field.Name, Canonical(supplied.Value));
                    if (!uniqueValues.Add(uniqueKey))
                        throw new InvalidOperationException($"Duplicate fixture unique value: {entity.Name}.{field.Name}");
                }
            }

            foreach (var field in entity.Fields.Where(field => field.Required))
            {
                if (!row.Fields.TryGetValue(field.Name, out var value) || value.ValueKind == JsonValueKind.Null)
                    throw new InvalidOperationException($"Required fixture field missing: {entity.Name}.{field.Name}");
            }

            if (!row.Fields.TryGetValue(entity.PrimaryKey, out var primaryKey) || primaryKey.ValueKind == JsonValueKind.Null)
                throw new InvalidOperationException($"Fixture primary key missing: {entity.Name}.{entity.PrimaryKey}");
            if (!primaryKeys.Add((entity.StableId, Canonical(primaryKey))))
                throw new InvalidOperationException($"Duplicate fixture primary key: {entity.Name}.{entity.PrimaryKey}");
        }

        var edges = rowsByEntity.Keys.ToDictionary(id => id, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var relation in model.Relationships.Where(relation => relation.Cardinality != "manyToMany"))
        {
            var dependentName = DependentName(relation);
            var principalName = PrincipalName(relation);
            if (!byName.TryGetValue(dependentName, out var dependent) || !byName.TryGetValue(principalName, out var principal))
                throw new InvalidOperationException($"Unresolved relationship entity: {relation.Name}");
            if (!rowsByEntity.TryGetValue(dependent.StableId, out var dependentRows) ||
                !rowsByEntity.TryGetValue(principal.StableId, out var principalRows))
                continue;

            edges[principal.StableId].Add(dependent.StableId);
            var principalKeys = principalRows
                .Select(row => row.Fields.TryGetValue(principal.PrimaryKey, out var key) ? Canonical(key) : "")
                .ToHashSet(StringComparer.Ordinal);
            var foreignKey = relation.ForeignKey
                ?? throw new InvalidOperationException($"Relationship '{relation.Name}' has no foreign key");

            foreach (var child in dependentRows)
            {
                if (!child.Fields.TryGetValue(foreignKey, out var fkValue) || fkValue.ValueKind == JsonValueKind.Null)
                    continue;
                if (!principalKeys.Contains(Canonical(fkValue)))
                    throw new InvalidOperationException(
                        $"Unresolved fixture FK: {dependent.Name}.{foreignKey} in '{child.StableKey}' does not match a seeded {principal.Name} row");
            }
        }

        var indegree = rowsByEntity.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        foreach (var children in edges.Values)
            foreach (var child in children)
                indegree[child]++;

        var ready = new SortedSet<string>(indegree.Where(pair => pair.Value == 0).Select(pair => pair.Key), StringComparer.Ordinal);
        var ordered = new List<string>();
        while (ready.Count > 0)
        {
            var current = ready.Min!;
            ready.Remove(current);
            ordered.Add(current);
            foreach (var child in edges[current].OrderBy(value => value, StringComparer.Ordinal))
            {
                indegree[child]--;
                if (indegree[child] == 0)
                    ready.Add(child);
            }
        }

        if (ordered.Count != rowsByEntity.Count)
            throw new InvalidOperationException("Seed fixture relationship cycle detected; break the cycle with a two-step fixture update");

        var batches = ordered.Select((entityId, index) => new SeedFixtureBatch(
            index,
            entityId,
            entities[entityId].Name,
            rowsByEntity[entityId])).ToArray();
        return new SeedFixtureProfile(profile, rows.Count, batches);
    }

    private static string DependentName(RelationshipIr relation) =>
        relation.Cardinality == "manyToOne" ? relation.From : relation.To;

    private static string PrincipalName(RelationshipIr relation) =>
        relation.Cardinality == "manyToOne" ? relation.To : relation.From;

    private static string Canonical(JsonElement value) => value.GetRawText();

    private static bool IsValidValue(JsonElement value, FieldIr field, BusinessIr model)
    {
        if (value.ValueKind == JsonValueKind.Null)
            return !field.Required;

        var custom = model.Types.FirstOrDefault(type => type.Name == field.Type);
        if (custom is not null)
        {
            if (custom.Kind is "enum" or "constants")
                return value.ValueKind == JsonValueKind.String && custom.Values.Any(item => item.WireValue == value.GetString());
            if (custom.Kind == "lookup")
                return IsScalar(value, custom.BaseType ?? "string") && custom.Values.Any(item => item.WireValue == value.ToString());
            if (custom.Kind is "recordStruct" or "class")
                return IsScalar(value, custom.BaseType ?? "string");
            return false;
        }

        return IsScalar(value, field.Type);
    }

    private static bool IsScalar(JsonElement value, string type) => type switch
    {
        "string" => value.ValueKind == JsonValueKind.String,
        "uuid" => value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out _),
        "short" => value.ValueKind == JsonValueKind.Number && value.TryGetInt16(out _),
        "int" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _),
        "long" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        "byte" => value.ValueKind == JsonValueKind.Number && value.TryGetByte(out _),
        "float" => value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out _),
        "double" => value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out _),
        "decimal" => value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out _),
        "bool" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "date" => value.ValueKind == JsonValueKind.String && DateOnly.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        "time" => value.ValueKind == JsonValueKind.String && TimeOnly.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        "datetime" => value.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        "binary" => value.ValueKind == JsonValueKind.String && IsBase64(value.GetString()),
        _ => false
    };

    private static bool IsBase64(string? value)
    {
        if (value is null) return false;
        try { _ = Convert.FromBase64String(value); return true; }
        catch (FormatException) { return false; }
    }

    private static JsonElement ParseWireValue(string value, string type, string context)
    {
        object parsed = type switch
        {
            "string" => value,
            "int" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) => number,
            "uuid" when Guid.TryParse(value, out var guid) => guid,
            _ => throw new InvalidOperationException($"Invalid lookup seed value for {context}: {value}")
        };
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(parsed));
        return document.RootElement.Clone();
    }

    private static string GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new InvalidOperationException($"Missing or invalid {name}");

    private static JsonElement[] ReadArray(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().ToArray()
            : throw new InvalidOperationException($"Missing or invalid {name} array");
}
