using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Business-specific checks outside JSON Schema. This is the v1 manifest
/// preflight, not the typed Business IR compiler (tracked separately as B-08).
/// </summary>
internal static class BusinessManifestValidator
{
    private static readonly HashSet<string> Primitives = new(StringComparer.Ordinal)
    {
        "uuid", "string", "int", "long", "decimal", "bool", "date", "datetime"
    };

    internal static void ValidateSemantics(JsonElement root, string file, HashSet<string> seenProjects)
    {
        var project = root.GetProperty("project").GetString()!;
        RequireIdentifier(project, "project");

        if (!string.Equals(project, Path.GetFileNameWithoutExtension(file), StringComparison.Ordinal))
            throw new InvalidOperationException($"{Path.GetFileName(file)}: project does not match filename: {project}");
        if (!seenProjects.Add(project))
            throw new InvalidOperationException($"Duplicate project: {project}");

        var typeNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in Array(root, "types"))
        {
            var name = type.GetProperty("name").GetString()!;
            RequireIdentifier(name, "type");
            if (!typeNames.Add(name))
                throw new InvalidOperationException($"{project}: Duplicate custom type: {name}");

            var kind = type.GetProperty("kind").GetString()!;
            if (kind == "recordStruct")
            {
                if (!type.TryGetProperty("baseType", out var baseType) ||
                    baseType.GetString() is not ("uuid" or "string" or "int"))
                    throw new InvalidOperationException($"{project}.{name}: recordStruct needs string/int/uuid baseType");
            }
            else
            {
                if (!type.TryGetProperty("values", out var values) ||
                    values.ValueKind != JsonValueKind.Array || values.GetArrayLength() == 0)
                    throw new InvalidOperationException($"{project}.{name}: enum/constants must have values");

                var seenValues = new HashSet<string>(StringComparer.Ordinal);
                foreach (var value in values.EnumerateArray())
                {
                    var item = value.GetString()!;
                    RequireIdentifier(item, "type value");
                    if (!seenValues.Add(item))
                        throw new InvalidOperationException($"{project}.{name}: Duplicate type value: {item}");
                }
            }
        }

        var entityNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entity in Array(root, "entities"))
        {
            var name = entity.GetProperty("name").GetString()!;
            RequireIdentifier(name, "entity");
            if (!entityNames.Add(name) || typeNames.Contains(name))
                throw new InvalidOperationException($"{project}: Duplicate entity/type: {name}");

            var seenFields = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in Array(entity, "fields"))
            {
                var fieldName = field.GetProperty("name").GetString()!;
                RequireIdentifier(fieldName, "field");
                if (!seenFields.Add(fieldName))
                    throw new InvalidOperationException($"{project}.{name}: Duplicate field: {fieldName}");

                var fieldType = field.GetProperty("type").GetString()!;
                if (!Primitives.Contains(fieldType) && !typeNames.Contains(fieldType))
                    throw new InvalidOperationException($"{project}.{name}.{fieldName}: Unknown field type: {fieldType}");
            }
        }

        var seenFeatures = new HashSet<string>(StringComparer.Ordinal);
        foreach (var feature in Array(root, "features"))
        {
            var id = feature.GetProperty("id").GetString()!;
            RequireIdentifier(feature.GetProperty("name").GetString()!, "feature");
            if (!seenFeatures.Add(id))
                throw new InvalidOperationException($"{project}: Duplicate feature id: {id}");
        }
    }

    private static JsonElement.ArrayEnumerator Array(JsonElement root, string name) =>
        root.TryGetProperty(name, out var element) ? element.EnumerateArray() : default;

    private static void RequireIdentifier(string name, string context)
    {
        if (!Regex.IsMatch(name, @"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant) ||
            Keywords.Values.Contains(name))
            throw new InvalidOperationException($"Invalid {context} identifier: {name}");
    }
}
