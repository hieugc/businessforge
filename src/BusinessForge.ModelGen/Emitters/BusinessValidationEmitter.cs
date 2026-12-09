using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace BusinessForge.ModelGen.Emitters;

// Tasks: BE-08
/// <summary>
/// Emits deterministic BusinessValidation.g.cs and StoredBusinessActionValidation code
/// from compiled Business IR, preserving BE-04 parity and failing closed on missing bindings or duplicate outputs.
/// </summary>
internal sealed partial class BusinessValidationEmitter
{
    private static readonly HashSet<string> NumericTypes =
        new(["short", "int", "long", "byte", "float", "double", "decimal"], StringComparer.Ordinal);

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierRegex();

    internal sealed record StoredActionValidatorInfo(
        [property: JsonPropertyName("featureId")] string FeatureId,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("method")] string Method,
        [property: JsonPropertyName("ruleIds")] IReadOnlyList<string> RuleIds);

    internal sealed record ValidationEmissionResult(
        [property: JsonPropertyName("source")] string Source,
        [property: JsonPropertyName("storedActionValidators")] IReadOnlyList<StoredActionValidatorInfo> StoredActionValidators,
        [property: JsonPropertyName("implementedRuleIds")] IReadOnlyList<string> ImplementedRuleIds,
        [property: JsonPropertyName("unresolvedRuleIds")] IReadOnlyList<string> UnresolvedRuleIds,
        [property: JsonPropertyName("databaseConstraintRuleIds")] IReadOnlyList<string> DatabaseConstraintRuleIds,
        [property: JsonPropertyName("requiresFluentValidation")] bool RequiresFluentValidation);

    internal static async Task<ValidationEmissionResult> EmitFromFileAsync(string irPath)
    {
        await using var irStream = File.OpenRead(irPath);
        using var irDoc = await JsonDocument.ParseAsync(irStream);
        return EmitFromIr(irDoc.RootElement);
    }

    internal static ValidationEmissionResult EmitFromIr(
        JsonElement ir,
        IReadOnlyList<string>? plannedOutputPaths = null)
    {
        if (plannedOutputPaths is not null)
        {
            var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in plannedOutputPaths)
            {
                if (!uniquePaths.Add(path))
                    throw new InvalidOperationException($"DUPLICATE_PLANNED_OUTPUT: Duplicate validation output path '{path}'.");
            }
        }

        var projectId = ir.GetProperty("projectId").GetString()
            ?? throw new InvalidDataException("IR missing projectId.");
        var prefix = Pascal(projectId);

        var entities = new HashSet<string>(StringComparer.Ordinal);
        if (ir.TryGetProperty("entities", out var entitiesEl) && entitiesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var entity in entitiesEl.EnumerateArray())
            {
                if (entity.TryGetProperty("name", out var nameEl) && nameEl.GetString() is { } name)
                    entities.Add(name);
            }
        }

        var customActions = new Dictionary<string, (string Name, string? EntityId)>(StringComparer.Ordinal);
        if (ir.TryGetProperty("features", out var featuresEl) && featuresEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var feature in featuresEl.EnumerateArray())
            {
                var id = GetOptionalString(feature, "id");
                var kind = GetOptionalString(feature, "kind");
                var impl = GetOptionalString(feature, "implementation");
                var name = GetOptionalString(feature, "name");
                if (id is not null && kind == "action" && impl == "custom" && name is not null)
                    customActions[id] = (name, GetOptionalString(feature, "entityId"));
            }
        }

        var rules = new List<JsonElement>();
        if (ir.TryGetProperty("rules", out var rulesEl) && rulesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var r in rulesEl.EnumerateArray())
                rules.Add(r);
        }

        var sortedRules = rules
            .OrderBy(r => GetOptionalString(r, "id") ?? string.Empty, StringComparer.Ordinal)
            .ToList();

        var fluentEntities = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in sortedRules)
        {
            var entityName = GetOptionalString(rule, "entityName") ?? GetOptionalString(rule, "entityId");
            if (GetOptionalString(rule, "kind") == "email"
                && GetOptionalString(rule, "featureId") is null
                && entityName is not null
                && entities.Contains(entityName))
            {
                fluentEntities.Add(entityName);
            }
        }

        var implemented = new List<string>();
        var unresolved = new List<string>();
        var database = new List<string>();
        var checks = entities.ToDictionary(
            name => name,
            _ => new List<(string RuleId, string FieldName, string ErrorCode, string MessageLiteral, string Expression)>(),
            StringComparer.Ordinal);
        var fluentChecks = fluentEntities.ToDictionary(
            name => name,
            _ => new List<JsonElement>(),
            StringComparer.Ordinal);
        var storedActionChecks = new SortedDictionary<(string FeatureId, string Method, string EntityName), List<JsonElement>>(
            Comparer<(string FeatureId, string Method, string EntityName)>.Create((a, b) =>
            {
                var c = string.CompareOrdinal(a.FeatureId, b.FeatureId);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.Method, b.Method);
                return c != 0 ? c : string.CompareOrdinal(a.EntityName, b.EntityName);
            }));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in sortedRules)
        {
            var ruleId = GetOptionalString(rule, "id");
            if (string.IsNullOrEmpty(ruleId))
                throw new InvalidDataException("Validation rule requires a stable ID");
            if (!seen.Add(ruleId))
                throw new InvalidDataException("Duplicate validation rule ID: " + ruleId);

            var entityName = GetOptionalString(rule, "entityName") ?? GetOptionalString(rule, "entityId");
            if (string.IsNullOrEmpty(entityName) || !entities.Contains(entityName))
                throw new InvalidDataException($"MISSING_TYPE_BINDING: Rule '{ruleId}' references unknown entity '{entityName}'.");

            var fieldName = Identifier(GetOptionalString(rule, "fieldName") ?? string.Empty);
            var kind = GetOptionalString(rule, "kind");
            var target = GetOptionalString(rule, "validatorTarget");

            if (target == "databaseUnique" || kind == "unique")
            {
                database.Add(ruleId);
                continue;
            }

            var featureId = GetOptionalString(rule, "featureId");
            if (!string.IsNullOrEmpty(featureId))
            {
                if (customActions.TryGetValue(featureId, out var action)
                    && action.EntityId == entityName
                    && kind is "minimum" or "maximum" or "email"
                    && target == "fluentValidation"
                    && !string.IsNullOrEmpty(GetOptionalString(rule, "generatedFragment")))
                {
                    var method = "Validate" + Pascal(action.Name);
                    var key = (featureId, method, entityName);
                    if (!storedActionChecks.TryGetValue(key, out var list))
                    {
                        list = [];
                        storedActionChecks[key] = list;
                    }
                    list.Add(rule);
                }
                unresolved.Add(ruleId);
                continue;
            }

            var fieldType = GetOptionalString(rule, "fieldType") ?? string.Empty;
            if (fluentEntities.Contains(entityName) &&
                (kind is "email" or "minimum" or "maximum" || (kind == "required" && fieldType == "string")))
            {
                fluentChecks[entityName].Add(rule);
                implemented.Add(ruleId);
                continue;
            }

            var errorCode = Identifier(GetOptionalString(rule, "errorCode") ?? string.Empty);
            var messageLiteral = Literal(GetOptionalString(rule, "message") ?? string.Empty);
            string? expression = null;

            if (kind is "minimum" or "maximum")
            {
                if (!NumericTypes.Contains(fieldType))
                    throw new InvalidDataException("Numeric validation targets a non-numeric field: " + ruleId);
                if (!rule.TryGetProperty("operand", out var operandEl) || operandEl.ValueKind != JsonValueKind.Number)
                    throw new InvalidDataException("Numeric validation requires a numeric operand: " + ruleId);

                var raw = operandEl.GetRawText();
                var suffix = fieldType switch { "decimal" => "m", "float" => "f", "long" => "L", _ => "" };
                var op = kind == "minimum" ? "<" : ">";
                expression = $"entity.{fieldName} {op} {raw}{suffix}";
            }
            else if (kind == "required" && fieldType == "string")
            {
                expression = $"string.IsNullOrWhiteSpace(entity.{fieldName})";
            }

            if (expression is null)
            {
                unresolved.Add(ruleId);
                continue;
            }

            checks[entityName].Add((ruleId, fieldName, errorCode, messageLiteral, expression));
            implemented.Add(ruleId);
        }

        var requiresFluent = fluentEntities.Count > 0 || storedActionChecks.Count > 0;
        var sourceLines = new List<string>
        {
            "// <auto-generated> BusinessForge supported scalar validation rules. </auto-generated>",
            "#nullable enable",
            "using System;",
            "using System.Collections.Generic;"
        };
        if (requiresFluent)
            sourceLines.Add("using FluentValidation;");
        sourceLines.AddRange([
            "using BusinessForge.Generated.Models;",
            "namespace App.Application.Validation;",
            "",
            "public sealed record BusinessValidationFailure(string RuleId, string Field, string Code, string Message);",
            "public static class BusinessValidation",
            "{"
        ]);

        foreach (var entityName in checks.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            var entityType = prefix + Identifier(entityName);
            var method = "Validate" + Identifier(entityName);
            if (fluentEntities.Contains(entityName))
            {
                EmitFluentValidator(sourceLines, entityType, method, fluentChecks[entityName], null);
                continue;
            }
            sourceLines.Add($"    public static IReadOnlyList<BusinessValidationFailure> {method}({entityType} entity)");
            sourceLines.Add("    {");
            sourceLines.Add("        var failures = new List<BusinessValidationFailure>();");
            foreach (var (ruleId, fieldName, errorCode, messageLiteral, expression) in checks[entityName])
            {
                sourceLines.Add(
                    $"        if ({expression}) failures.Add(new({Literal(ruleId)}, {Literal(fieldName)}, {Literal(errorCode)}, {messageLiteral}));");
            }
            sourceLines.Add("        return failures;");
            sourceLines.Add("    }");
            sourceLines.Add("");
        }
        sourceLines.Add("}");

        var storedActionValidators = new List<StoredActionValidatorInfo>();
        if (storedActionChecks.Count > 0)
        {
            sourceLines.Add("");
            sourceLines.Add("public static class StoredBusinessActionValidation");
            sourceLines.Add("{");
            foreach (var ((featureId, method, entityName), actionRules) in storedActionChecks)
            {
                EmitFluentValidator(sourceLines, prefix + Identifier(entityName), method, actionRules, method + "Validator");
                storedActionValidators.Add(new StoredActionValidatorInfo(
                    featureId,
                    "StoredBusinessActionValidation",
                    method,
                    actionRules.Select(r => r.GetProperty("id").GetString()!).ToArray()));
            }
            sourceLines.Add("}");
        }

        var source = (implemented.Count > 0 || storedActionValidators.Count > 0)
            ? string.Join("\n", sourceLines) + "\n"
            : string.Empty;

        return new ValidationEmissionResult(
            source,
            storedActionValidators,
            implemented,
            unresolved,
            database,
            requiresFluent);
    }

    private static void EmitFluentValidator(
        List<string> lines,
        string entityType,
        string method,
        IReadOnlyList<JsonElement> rules,
        string? validatorName)
    {
        var name = validatorName ?? entityType + "Validator";
        lines.AddRange([
            $"    private static readonly {name} {method}Rules = new();",
            $"    public static IReadOnlyList<BusinessValidationFailure> {method}({entityType} entity)",
            "    {",
            $"        var failures = {method}Rules.Validate(entity).Errors;",
            "        return failures.ConvertAll(failure => new BusinessValidationFailure(",
            "            (string)failure.CustomState!, failure.PropertyName, failure.ErrorCode, failure.ErrorMessage));",
            "    }",
            $"    private sealed class {name} : AbstractValidator<{entityType}>",
            "    {",
            $"        public {name}()",
            "        {"
        ]);
        foreach (var rule in rules)
        {
            var fragment = GetOptionalString(rule, "generatedFragment") ?? string.Empty;
            if (!fragment.EndsWith(';'))
                throw new InvalidDataException("Expected a bound FluentValidation rule fragment");
            var ruleId = rule.GetProperty("id").GetString()!;
            lines.Add($"            {fragment[..^1]}.WithState(_ => {Literal(ruleId)});");
        }
        lines.AddRange(["        }", "    }", ""]);
    }

    private static string? GetOptionalString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String ? val.GetString() : null;

    private static string Identifier(string value)
    {
        if (!IdentifierRegex().IsMatch(value))
            throw new InvalidDataException($"Invalid generated identifier '{value}'.");
        return value;
    }

    private static string Pascal(string value)
    {
        Identifier(value);
        return char.ToUpperInvariant(value[0]) + value[1..];
    }

    private static string Literal(string value) =>
        JsonSerializer.Serialize(value);
}
