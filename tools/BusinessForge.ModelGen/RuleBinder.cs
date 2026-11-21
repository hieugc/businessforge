using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Binds field, database and business validation metadata into deterministic rule contracts.
/// It is a pure manifest compiler stage: it does not access a database or network.
/// </summary>
internal static class RuleBinder
{
    private static readonly HashSet<string> NumericTypes = new(StringComparer.Ordinal)
    {
        "short", "int", "long", "byte", "float", "double", "decimal"
    };

    private static readonly HashSet<string> SupportedKinds = new(StringComparer.Ordinal)
    {
        "minimum", "maximum", "required", "custom"
    };

    internal static IReadOnlyList<RuleContract> Bind(
        JsonElement manifest,
        IReadOnlyDictionary<string, JsonElement> entities,
        IReadOnlyDictionary<string, FeatureContract> features)
    {
        var rules = new Dictionary<string, RuleContract>(StringComparer.Ordinal);

        foreach (var entityPair in entities.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var entityId = entityPair.Key;
            foreach (var field in ReadArray(entityPair.Value, "fields"))
            {
                var fieldName = RequiredString(field, "name");
                var fieldType = RequiredString(field, "type");
                var fieldId = OptionalString(field, "id") ?? $"{entityId}.{fieldName}";
                if (GetBoolean(field, "required"))
                {
                    var id = $"{entityId}_{fieldName}_REQUIRED";
                    Add(rules, new RuleContract(
                        id, entityId, null, fieldId, "required", null, false,
                        $"{entityId}_{fieldName}_REQUIRED",
                        $"{fieldName} is required",
                        "fluentValidation", null, false, []));
                }

                if (GetBoolean(field, "unique"))
                {
                    var id = $"{entityId}_{fieldName}_UNIQUE";
                    Add(rules, new RuleContract(
                        id, entityId, null, fieldId, "unique", null, false,
                        $"{entityId}_{fieldName}_DUPLICATE",
                        $"{fieldName} must be unique",
                        "databaseUnique", $"UX_{entityId}_{fieldName}", false, []));
                }
            }
        }

        foreach (var rule in ReadArray(manifest, "rules"))
        {
            var id = RequiredString(rule, "id");
            var entityId = RequiredString(rule, "entityId");
            if (!entities.TryGetValue(entityId, out var entity))
                throw new InvalidOperationException($"{id}: Unknown validation entity: {entityId}");

            var featureId = OptionalString(rule, "featureId");
            if (featureId is not null)
            {
                if (!features.TryGetValue(featureId, out var feature))
                    throw new InvalidOperationException($"{id}: Unknown validation feature: {featureId}");
                if (feature.EntityId is not null && feature.EntityId != entityId)
                    throw new InvalidOperationException($"{id}: Validation feature belongs to {feature.EntityId}, not {entityId}");
            }

            var kind = RequiredString(rule, "kind");
            if (!SupportedKinds.Contains(kind))
                throw new InvalidOperationException($"{id}: Unsupported validation kind: {kind}");
            if (kind == "required")
                throw new InvalidOperationException($"{id}: Required validation is derived from field.required");
            if (kind == "unique")
                throw new InvalidOperationException($"{id}: Unique validation is derived from field.unique");

            var fieldId = OptionalString(rule, "fieldId");
            JsonElement? field = null;
            if (fieldId is not null)
            {
                var matches = ReadArray(entity, "fields")
                    .Where(candidate => (OptionalString(candidate, "id") ?? $"{entityId}.{RequiredString(candidate, "name")}") == fieldId)
                    .ToArray();
                if (matches.Length == 0)
                    throw new InvalidOperationException($"{id}: Unknown validation field: {fieldId}");
                if (matches.Length > 1)
                    throw new InvalidOperationException($"{id}: Ambiguous validation field: {fieldId}");
                field = matches[0];
            }
            else if (kind is "minimum" or "maximum")
            {
                throw new InvalidOperationException($"{id}: {kind} validation requires fieldId");
            }

            JsonElement? operand = rule.TryGetProperty("operand", out var operandValue)
                ? operandValue.Clone()
                : null;
            if (kind is "minimum" or "maximum")
            {
                if (field is null)
                    throw new InvalidOperationException($"{id}: {kind} validation requires a field");
                var fieldType = RequiredString(field.Value, "type");
                if (!NumericTypes.Contains(fieldType))
                    throw new InvalidOperationException($"{id}: {kind} requires a numeric field, found {fieldType}");
                if (operand is null || operand.Value.ValueKind != JsonValueKind.Number)
                    throw new InvalidOperationException($"{id}: {kind} requires a numeric operand");
            }
            else if (operand is not null)
            {
                throw new InvalidOperationException($"{id}: custom validation does not accept operand");
            }

            var isAsync = GetBoolean(rule, "isAsync");
            var fixtureId = OptionalString(rule, "fixtureId");
            if (isAsync && kind != "custom")
                throw new InvalidOperationException($"{id}: only custom validation can be asynchronous");
            if (isAsync && string.IsNullOrWhiteSpace(fixtureId))
                throw new InvalidOperationException($"{id}: async custom rule requires fixtureId");
            if (fixtureId is not null && !Regex.IsMatch(fixtureId, @"^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.CultureInvariant))
                throw new InvalidOperationException($"{id}: Invalid fixtureId: {fixtureId}");

            var errorCode = RequiredString(rule, "errorCode");
            if (!Regex.IsMatch(errorCode, @"^[A-Z][A-Z0-9_]*$", RegexOptions.CultureInvariant))
                throw new InvalidOperationException($"{id}: Invalid errorCode: {errorCode}");
            var message = RequiredString(rule, "message");
            var validatorTarget = kind == "custom"
                ? (isAsync ? "customAsync" : "customSync")
                : "fluentValidation";

            var examples = ReadExamples(rule, id);
            Add(rules, new RuleContract(
                id, entityId, featureId, fieldId, kind, operand, isAsync,
                errorCode, message, validatorTarget, null, isAsync, examples));
        }

        return rules.Values
            .OrderBy(rule => rule.EntityId, StringComparer.Ordinal)
            .ThenBy(rule => rule.Id, StringComparer.Ordinal)
            .ToArray();
    }

    private static IReadOnlyList<ValidationExample> ReadExamples(JsonElement rule, string ruleId)
    {
        var examples = new List<ValidationExample>();
        foreach (var item in ReadArray(rule, "examples"))
        {
            if (!item.TryGetProperty("given", out var given) ||
                !item.TryGetProperty("expectedValid", out var expected) ||
                expected.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidOperationException($"{ruleId}: examples require given and boolean expectedValid");
            examples.Add(new ValidationExample(given.Clone(), expected.GetBoolean()));
        }
        return examples;
    }

    private static void Add(IDictionary<string, RuleContract> rules, RuleContract rule)
    {
        if (!rules.TryAdd(rule.Id, rule))
            throw new InvalidOperationException($"Duplicate validation rule id: {rule.Id}");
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

    private static bool GetBoolean(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;
}

internal sealed record RuleContract(
    string Id,
    string EntityId,
    string? FeatureId,
    string? FieldId,
    string Kind,
    JsonElement? Operand,
    bool IsAsync,
    string ErrorCode,
    string Message,
    string ValidatorTarget,
    string? ConstraintName,
    bool RequiresFixture,
    IReadOnlyList<ValidationExample> Examples);

internal sealed record ValidationExample(JsonElement Given, bool ExpectedValid);

internal sealed record ManifestSemanticContracts(
    string Project,
    IReadOnlyList<WorkflowContract> Workflows,
    IReadOnlyList<PermissionMatrix> PermissionMatrices,
    IReadOnlyList<RuleContract> Rules);
