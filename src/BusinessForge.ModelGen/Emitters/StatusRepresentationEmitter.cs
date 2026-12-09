using BusinessForge.ModelGen.Validation;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

internal sealed record StatusValueContract(string Id, string WireValue, string Label, string CodeName);

internal sealed record StatusContract(
    string Id,
    string Name,
    string Kind,
    string? BaseType,
    IReadOnlyList<StatusValueContract> Values,
    string? LookupEntityId,
    string? KeyField,
    string? LabelField,
    bool HasExplicitMembers);

internal static class StatusRepresentationEmitter
{
    private static readonly HashSet<string> BackingTypes = new(StringComparer.Ordinal) { "string", "int", "uuid" };

    internal static StatusContract Bind(JsonElement definition, IReadOnlyDictionary<string, JsonElement> symbols)
    {
        var name = GetString(definition, "name");
        var id = TryGetString(definition, "id") ?? name;
        var kind = GetString(definition, "kind");

        return kind switch
        {
            "enum" or "constants" => BindValueType(definition, id, name, kind),
            "recordStruct" or "class" => BindWrapper(definition, id, name, kind),
            "lookup" => BindLookup(definition, id, name, symbols),
            _ => throw new InvalidOperationException($"{name}: unsupported status/type kind '{kind}'")
        };
    }

    internal static string ResolveStorageType(
        string typeName,
        IReadOnlyDictionary<string, JsonElement> symbols,
        string context)
    {
        if (BackingTypes.Contains(typeName))
            return typeName;

        if (symbols.TryGetValue(typeName, out var definition))
        {
            var kind = GetString(definition, "kind");
            if (kind is "recordStruct" or "class")
            {
                var baseType = GetString(definition, "baseType");
                if (BackingTypes.Contains(baseType))
                    return baseType;
            }
        }

        throw new InvalidOperationException($"{context}: lookup key must use string/int/uuid or a recordStruct/class backed by one of them");
    }

    internal static string Emit(StatusContract contract, string target, string generatedName) =>
        target switch
        {
            "csharp" => EmitCSharp(contract, generatedName),
            "typescript" => EmitTypeScript(contract, generatedName),
            _ => throw new ArgumentException($"Unknown status emission target '{target}'", nameof(target))
        };

    private static StatusContract BindValueType(JsonElement definition, string id, string name, string kind)
    {
        var hasValues = TryGetArray(definition, "values", out var legacyValues);
        var hasMembers = TryGetArray(definition, "members", out var members);
        if (hasValues == hasMembers)
            throw new InvalidOperationException($"{name}: supply exactly one of legacy values[] or structured members[]");

        if (hasValues)
        {
            if (legacyValues.Length == 0)
                throw new InvalidOperationException($"{name}: {kind} must have at least one value");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var values = new List<StatusValueContract>();
            foreach (var item in legacyValues)
            {
                if (item.ValueKind != JsonValueKind.String)
                    throw new InvalidOperationException($"{name}: legacy values must be strings");
                var value = RequireIdentifier(item.GetString()!, $"{name} legacy value");
                if (!seen.Add(value))
                    throw new InvalidOperationException($"{name}: duplicate legacy value '{value}'");
                values.Add(new StatusValueContract(value, value, value, value));
            }
            return new StatusContract(id, name, kind, null, values, null, null, null, false);
        }

        return new StatusContract(id, name, kind, null, BindMembers(members, $"{name}.members", null), null, null, null, true);
    }

    private static StatusContract BindWrapper(JsonElement definition, string id, string name, string kind)
    {
        if (definition.TryGetProperty("values", out _) ||
            definition.TryGetProperty("members", out _) ||
            definition.TryGetProperty("seed", out _))
            throw new InvalidOperationException($"{name}: {kind} cannot declare values, members or seed");

        var baseType = GetString(definition, "baseType");
        if (!BackingTypes.Contains(baseType))
            throw new InvalidOperationException($"{name}: {kind} supports string/int/uuid baseType");

        return new StatusContract(id, name, kind, baseType, [], null, null, null, false);
    }

    private static StatusContract BindLookup(
        JsonElement definition,
        string id,
        string name,
        IReadOnlyDictionary<string, JsonElement> symbols)
    {
        if (definition.TryGetProperty("values", out _) || definition.TryGetProperty("members", out _))
            throw new InvalidOperationException($"{name}: lookup uses seed[] and cannot declare values[] or members[]");

        var entityId = GetString(definition, "lookupEntityId");
        var keyName = GetString(definition, "keyField");
        var labelName = GetString(definition, "labelField");
        if (keyName == labelName)
            throw new InvalidOperationException($"{name}: keyField and labelField must be different");

        if (!symbols.TryGetValue(entityId, out var entity) ||
            !entity.TryGetProperty("fields", out var fieldsElement) ||
            fieldsElement.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{name}: lookup entity '{entityId}' was not found");

        var fields = fieldsElement.EnumerateArray().ToArray();
        var keyField = fields.FirstOrDefault(field => TryGetString(field, "name") == keyName);
        if (keyField.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException($"{name}: lookup key field '{entityId}.{keyName}' was not found");

        var labelField = fields.FirstOrDefault(field => TryGetString(field, "name") == labelName);
        if (labelField.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException($"{name}: lookup label field '{entityId}.{labelName}' was not found");

        var storageType = ResolveStorageType(GetString(keyField, "type"), symbols, $"{name}.{keyName}");
        var primaryKeyName = TryGetString(entity, "primaryKey") ?? "Id";
        if (!IsTrue(keyField, "required") ||
            (!IsTrue(keyField, "unique") && !string.Equals(keyName, primaryKeyName, StringComparison.Ordinal)))
            throw new InvalidOperationException($"{name}: lookup key field '{entityId}.{keyName}' must be required and unique or be the entity primary key");
        if (GetString(labelField, "type") != "string" || !IsTrue(labelField, "required"))
            throw new InvalidOperationException($"{name}: lookup label field '{entityId}.{labelName}' must be a required string");

        if (!TryGetArray(definition, "seed", out var seed))
            throw new InvalidOperationException($"{name}: lookup requires seed[]");

        return new StatusContract(
            id, name, "lookup", storageType,
            BindMembers(seed, $"{name}.seed", storageType),
            entityId, keyName, labelName, true);
    }

    private static IReadOnlyList<StatusValueContract> BindMembers(
        IReadOnlyList<JsonElement> members,
        string context,
        string? storageType)
    {
        if (members.Count == 0)
            throw new InvalidOperationException($"{context}: at least one member is required");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var wireValues = new HashSet<string>(StringComparer.Ordinal);
        var codeNames = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<StatusValueContract>();

        foreach (var member in members)
        {
            var id = GetString(member, "id");
            var wireValue = GetString(member, "wireValue");
            var label = GetString(member, "label");
            if (!ids.Add(id))
                throw new InvalidOperationException($"{context}: duplicate member id '{id}'");
            if (!wireValues.Add(wireValue))
                throw new InvalidOperationException($"{context}: Duplicate wireValue '{wireValue}'");
            ValidateWireValue(wireValue, storageType, context);

            var codeName = ToIdentifier(id, context);
            if (!codeNames.Add(codeName))
                throw new InvalidOperationException($"{context}: wire values produce duplicate generated identifier '{codeName}'");
            result.Add(new StatusValueContract(id, wireValue, label, codeName));
        }

        return result;
    }

    private static void ValidateWireValue(string value, string? storageType, string context)
    {
        if (storageType is null or "string")
            return;
        if (storageType == "int" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            return;
        if (storageType == "uuid" && Guid.TryParse(value, out _))
            return;
        throw new InvalidOperationException($"{context}: wireValue '{value}' is not a valid {storageType} key");
    }

    private static string EmitCSharp(StatusContract contract, string name)
    {
        var builder = new StringBuilder();
        switch (contract.Kind)
        {
            case "enum":
                if (!contract.HasExplicitMembers)
                {
                    builder.Append("public enum ").Append(name).Append(" { ")
                        .Append(string.Join(", ", contract.Values.Select(value => value.CodeName)))
                        .AppendLine(" }");
                    return builder.ToString();
                }
                builder.Append("public enum ").Append(name).AppendLine();
                builder.AppendLine("{");
                foreach (var value in contract.Values)
                {
                    builder.Append("    [System.Text.Json.Serialization.JsonStringEnumMemberName(")
                        .Append(JsonSerializer.Serialize(value.WireValue)).AppendLine(")]");
                    builder.Append("    ").Append(value.CodeName).AppendLine(",");
                }
                builder.AppendLine("}");
                AppendLabels(builder, contract, name, true);
                return builder.ToString();

            case "constants":
                builder.Append("public static class ").Append(name).AppendLine();
                builder.AppendLine("{");
                foreach (var value in contract.Values)
                    builder.Append("    public const string ").Append(value.CodeName).Append(" = ")
                        .Append(JsonSerializer.Serialize(value.WireValue)).AppendLine(";");
                builder.AppendLine("}");
                if (contract.HasExplicitMembers)
                    AppendLabels(builder, contract, name, false);
                return builder.ToString();

            case "recordStruct":
                builder.Append("public readonly record struct ").Append(name).Append('(')
                    .Append(CsBacking(contract.BaseType!)).AppendLine(" Value);");
                return builder.ToString();

            case "class":
                builder.Append("public sealed record class ").Append(name).Append('(')
                    .Append(CsBacking(contract.BaseType!)).AppendLine(" Value);");
                return builder.ToString();

            case "lookup":
                builder.Append("public readonly record struct ").Append(name).Append('(')
                    .Append(CsBacking(contract.BaseType!)).AppendLine(" Value);");
                builder.Append("public sealed record ").Append(name).Append("Entry(")
                    .Append(name).AppendLine(" Key, string Label);");
                builder.Append("public static class ").Append(name).AppendLine("Catalog");
                builder.AppendLine("{");
                builder.Append("    public static System.Collections.Generic.IReadOnlyList<")
                    .Append(name).Append("Entry> Values { get; } = new ").Append(name).AppendLine("Entry[]");
                builder.AppendLine("    {");
                foreach (var value in contract.Values)
                    builder.Append("        new(new ").Append(name).Append('(')
                        .Append(CsLiteral(value.WireValue, contract.BaseType!)).Append("), ")
                        .Append(JsonSerializer.Serialize(value.Label)).AppendLine("),");
                builder.AppendLine("    };");
                builder.AppendLine("}");
                return builder.ToString();

            default:
                throw new InvalidOperationException($"Unsupported C# status kind: {contract.Kind}");
        }
    }

    private static void AppendLabels(StringBuilder builder, StatusContract contract, string name, bool isEnum)
    {
        builder.Append("public static class ").Append(name).AppendLine("Labels");
        builder.AppendLine("{");
        builder.Append("    public static string GetLabel(").Append(isEnum ? name : "string")
            .AppendLine(" value) => value switch");
        builder.AppendLine("    {");
        foreach (var member in contract.Values)
            builder.Append("        ").Append(name).Append('.').Append(member.CodeName).Append(" => ")
                .Append(JsonSerializer.Serialize(member.Label)).AppendLine(",");
        builder.AppendLine("        _ => throw new System.ArgumentOutOfRangeException(nameof(value), value, null)");
        builder.AppendLine("    };");
        builder.AppendLine("}");
    }

    private static string EmitTypeScript(StatusContract contract, string name)
    {
        var builder = new StringBuilder();
        switch (contract.Kind)
        {
            case "enum":
            case "constants":
                if (!contract.HasExplicitMembers)
                {
                    builder.Append("export type ").Append(name).Append(" = ")
                        .Append(string.Join(" | ", contract.Values.Select(value => JsonSerializer.Serialize(value.WireValue))))
                        .AppendLine(";");
                    return builder.ToString();
                }
                builder.Append("export const ").Append(name).AppendLine(" = {");
                foreach (var value in contract.Values)
                    builder.Append("  ").Append(value.CodeName).Append(": { wireValue: ")
                        .Append(JsonSerializer.Serialize(value.WireValue)).Append(", label: ")
                        .Append(JsonSerializer.Serialize(value.Label)).AppendLine(" },");
                builder.AppendLine("} as const;");
                builder.Append("export type ").Append(name).Append(" = (typeof ").Append(name)
                    .Append(")[keyof typeof ").Append(name).AppendLine("][\"wireValue\"];");
                return builder.ToString();

            case "recordStruct":
                builder.Append("export type ").Append(name).Append(" = ").Append(TsBacking(contract.BaseType!)).AppendLine(";");
                return builder.ToString();

            case "class":
                builder.Append("export type ").Append(name).Append(" = ").Append(TsBacking(contract.BaseType!))
                    .Append(" & { readonly __brand: ").Append(JsonSerializer.Serialize(name)).AppendLine(" };");
                return builder.ToString();

            case "lookup":
                builder.Append("export type ").Append(name).Append(" = ").Append(TsBacking(contract.BaseType!))
                    .Append(" & { readonly __brand: ").Append(JsonSerializer.Serialize(name)).AppendLine(" };");
                builder.Append("export const ").Append(name).AppendLine("Catalog = [");
                foreach (var value in contract.Values)
                    builder.Append("  { id: ").Append(JsonSerializer.Serialize(value.Id))
                        .Append(", wireValue: ").Append(TsLiteral(value.WireValue, contract.BaseType!))
                        .Append(", label: ").Append(JsonSerializer.Serialize(value.Label)).AppendLine(" },");
                builder.AppendLine("] as const;");
                return builder.ToString();

            default:
                throw new InvalidOperationException($"Unsupported TypeScript status kind: {contract.Kind}");
        }
    }

    private static string CsBacking(string type) => type switch
    {
        "string" => "string",
        "int" => "int",
        "uuid" => "System.Guid",
        _ => throw new InvalidOperationException("Unsupported backing type: " + type)
    };

    private static string TsBacking(string type) => type switch
    {
        "string" or "uuid" => "string",
        "int" => "number",
        _ => throw new InvalidOperationException("Unsupported backing type: " + type)
    };

    private static string CsLiteral(string value, string type) => type switch
    {
        "string" => JsonSerializer.Serialize(value),
        "int" => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
        "uuid" => $"new System.Guid({JsonSerializer.Serialize(value)})",
        _ => throw new InvalidOperationException("Unsupported lookup key type: " + type)
    };

    private static string TsLiteral(string value, string type) => type switch
    {
        "string" or "uuid" => JsonSerializer.Serialize(value),
        "int" => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
        _ => throw new InvalidOperationException("Unsupported lookup key type: " + type)
    };

    private static string ToIdentifier(string value, string context)
    {
        var words = new List<string>();
        foreach (Match match in Regex.Matches(value, "[A-Za-z0-9]+", RegexOptions.CultureInvariant))
            words.Add(match.Value);
        var identifier = string.Concat(words.Select(word =>
            char.ToUpperInvariant(word[0]) + (word.Length > 1 ? word[1..].ToLowerInvariant() : string.Empty)));
        if (identifier.Length == 0)
            throw new InvalidOperationException($"{context}: wireValue '{value}' cannot produce a code identifier");
        if (char.IsDigit(identifier[0]))
            identifier = "_" + identifier;
        if (LanguageIdentifiers.IsReserved(identifier))
            identifier += "Value";
        return identifier;
    }

    private static string RequireIdentifier(string value, string context)
    {
        if (!Regex.IsMatch(value, "^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant) ||
            LanguageIdentifiers.IsReserved(value))
            throw new InvalidOperationException($"{context}: invalid identifier '{value}'");
        return value;
    }

    private static bool TryGetArray(JsonElement obj, string name, out JsonElement[] values)
    {
        if (!obj.TryGetProperty(name, out var element))
        {
            values = [];
            return false;
        }
        if (element.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{name} must be an array");
        values = element.EnumerateArray().ToArray();
        return true;
    }

    private static bool IsTrue(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static string GetString(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidOperationException($"Missing or invalid {name}");
        return value.GetString()!;
    }

    private static string? TryGetString(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var value))
            return null;
        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidOperationException($"Invalid {name}");
        return value.GetString();
    }
}
