using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Binds validation metadata into deterministic contracts and emits source fragments for
/// FluentValidation, EF unique indexes, and DI-owned custom rules. This stage performs no I/O.
/// </summary>
internal static class RuleBinder
{
    private static readonly HashSet<string> NumericTypes = new(StringComparer.Ordinal)
    {
        "short", "int", "long", "byte", "float", "double", "decimal"
    };

    private static readonly HashSet<string> SupportedKinds = new(StringComparer.Ordinal)
    {
        "minimum", "maximum", "required", "email", "custom"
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
                var fieldId = FieldStableId(entityPair.Value, entityId, field);
                if (GetBoolean(field, "required"))
                {
                    var id = $"{entityId}_{fieldName}_REQUIRED";
                    AddEmitted(rules, new RuleContract(
                        id, entityId, null, fieldId, fieldName, fieldType, "required", null, false,
                        $"{entityId}_{fieldName}_REQUIRED",
                        $"{fieldName} is required",
                        "fluentValidation", null, null, false, []));
                }

                if (GetBoolean(field, "unique"))
                {
                    var id = $"{entityId}_{fieldName}_UNIQUE";
                    AddEmitted(rules, new RuleContract(
                        id, entityId, null, fieldId, fieldName, fieldType, "unique", null, false,
                        $"{entityId}_{fieldName}_DUPLICATE",
                        $"{fieldName} must be unique",
                        "databaseUnique", $"UX_{entityId}_{fieldName}", null, false, []));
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
            if (fieldId is null)
                throw new InvalidOperationException($"{id}: Validation rule requires fieldId");
            var matches = ReadArray(entity, "fields")
                .Where(candidate => FieldStableId(entity, entityId, candidate) == fieldId ||
                    (OptionalString(candidate, "id") is null && $"{entityId}.{RequiredString(candidate, "name")}" == fieldId))
                .ToArray();
            if (matches.Length == 0)
                throw new InvalidOperationException($"{id}: Unknown validation field: {fieldId}");
            if (matches.Length > 1)
                throw new InvalidOperationException($"{id}: Ambiguous validation field: {fieldId}");
            var field = matches[0];
            fieldId = FieldStableId(entity, entityId, field);
            var fieldName = RequiredString(field, "name");
            var fieldType = RequiredString(field, "type");

            JsonElement? operand = rule.TryGetProperty("operand", out var operandValue)
                ? operandValue.Clone()
                : null;
            if (kind is "minimum" or "maximum")
            {
                if (!NumericTypes.Contains(fieldType))
                    throw new InvalidOperationException($"{id}: {kind} requires a numeric field, found {fieldType}");
                if (operand is null || operand.Value.ValueKind != JsonValueKind.Number)
                    throw new InvalidOperationException($"{id}: {kind} requires a numeric operand");
            }
            else
            {
                if (kind == "email" && fieldType != "string")
                    throw new InvalidOperationException($"{id}: email validation requires a string field");
                if (operand is not null)
                    throw new InvalidOperationException($"{id}: {kind} validation does not accept operand");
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
            AddEmitted(rules, new RuleContract(
                id, entityId, featureId, fieldId, fieldName, fieldType, kind, operand, isAsync,
                errorCode, message, validatorTarget, null, fixtureId, isAsync, examples));
        }

        return rules.Values
            .OrderBy(rule => rule.EntityId, StringComparer.Ordinal)
            .ThenBy(rule => rule.Id, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// Emits a C# fragment for the selected target. The caller owns class/DI/template placement.
    /// </summary>
    internal static string Emit(RuleContract contract, string template = "default")
    {
        if (template != "default")
            throw new ArgumentException($"Unknown validation template: {template}");
        if (string.IsNullOrWhiteSpace(contract.FieldName))
            throw new InvalidOperationException($"{contract.Id}: Source emission requires a field");

        var property = $"x => x.{contract.FieldName}";
        var errorCode = JsonSerializer.Serialize(contract.ErrorCode);
        var message = JsonSerializer.Serialize(contract.Message);

        if (contract.ValidatorTarget == "databaseUnique")
            return $"builder.HasIndex({property}).IsUnique().HasDatabaseName({JsonSerializer.Serialize(contract.ConstraintName)});";

        if (contract.ValidatorTarget == "customAsync")
            return $"RuleFor({property}).MustAsync((value, cancellationToken) => businessRuleExecutor.ValidateAsync({JsonSerializer.Serialize(contract.Id)}, value, cancellationToken)).WithErrorCode({errorCode}).WithMessage({message});";

        if (contract.ValidatorTarget == "customSync")
            return $"RuleFor({property}).Must(value => businessRuleExecutor.Validate({JsonSerializer.Serialize(contract.Id)}, value)).WithErrorCode({errorCode}).WithMessage({message});";

        var rule = contract.Kind switch
        {
            "required" => RequiredRule(contract.FieldType),
            "email" => $"EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.{contract.FieldName}), ApplyConditionTo.CurrentValidator)",
            "minimum" => $"GreaterThanOrEqualTo({FormatOperand(contract)})",
            "maximum" => $"LessThanOrEqualTo({FormatOperand(contract)})",
            _ => throw new InvalidOperationException($"{contract.Id}: No FluentValidation emitter for {contract.Kind}")
        };
        return $"RuleFor({property}).{rule}.WithErrorCode({errorCode}).WithMessage({message});";
    }

    private static string RequiredRule(string? fieldType) => fieldType switch
    {
        // Presence validation must not reject valid default values such as 0 or false.
        "short" or "int" or "long" or "byte" or "float" or "double" or "decimal" or
        "bool" or "date" or "time" or "datetime" => "NotNull()",
        _ => "NotEmpty()"
    };

    private static string FormatOperand(RuleContract contract)
    {
        var raw = contract.Operand?.GetRawText()
            ?? throw new InvalidOperationException($"{contract.Id}: Missing numeric operand");
        return contract.FieldType switch
        {
            "decimal" => raw + "m",
            "float" => raw + "f",
            "long" => raw + "L",
            _ => raw
        };
    }

    private static void AddEmitted(IDictionary<string, RuleContract> rules, RuleContract contract)
    {
        var emitted = contract with { GeneratedFragment = Emit(contract) };
        if (!rules.TryAdd(emitted.Id, emitted))
            throw new InvalidOperationException($"Duplicate validation rule id: {emitted.Id}");
    }

    private static string FieldStableId(JsonElement entity, string entityName, JsonElement field) =>
        OptionalString(field, "id") ?? $"{OptionalString(entity, "id") ?? entityName}.{RequiredString(field, "name")}";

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
    string? FieldName,
    string? FieldType,
    string Kind,
    JsonElement? Operand,
    bool IsAsync,
    string ErrorCode,
    string Message,
    string ValidatorTarget,
    string? ConstraintName,
    string? FixtureId,
    bool RequiresFixture,
    IReadOnlyList<ValidationExample> Examples)
{
    public string GeneratedFragment { get; init; } = string.Empty;
}

internal sealed record ValidationExample(JsonElement Given, bool ExpectedValid);

internal sealed record ManifestSemanticContracts(
    string Project,
    IReadOnlyList<StatusContract> Statuses,
    IReadOnlyList<FeatureContract> Features,
    IReadOnlyList<WorkflowContract> Workflows,
    IReadOnlyList<PermissionMatrix> PermissionMatrices,
    IReadOnlyList<RuleContract> Rules,
    IReadOnlyList<CallableDescriptor> Callables,
    IReadOnlyList<BusinessFlow>? BusinessFlows);
