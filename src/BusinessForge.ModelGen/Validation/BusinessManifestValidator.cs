using BusinessForge.ModelGen.Validation;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Business-specific semantic validation beyond the versioned JSON Schema.
/// The manifest remains the canonical model input; EF persistence generation is a later task.
/// </summary>
internal static class BusinessManifestValidator
{
    private static readonly HashSet<string> Primitives = new(StringComparer.Ordinal)
    {
        "uuid", "string", "short", "int", "long", "byte", "float", "double",
        "decimal", "bool", "date", "time", "datetime", "binary"
    };

    internal static ManifestSemanticContracts ValidateSemantics(JsonElement root, string file, HashSet<string> seenProjects)
    {
        var project = GetString(root, "project");
        RequireIdentifier(project, "project");

        if (!string.Equals(project, Path.GetFileNameWithoutExtension(file), StringComparison.Ordinal))
            throw new InvalidOperationException($"{Path.GetFileName(file)}: project does not match filename: {project}");
        if (!seenProjects.Add(project))
            throw new InvalidOperationException($"Duplicate project: {project}");

        var typeDefinitions = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var type in ReadArray(root, "types"))
        {
            var name = GetString(type, "name");
            RequireIdentifier(name, "type");
            if (!typeDefinitions.TryAdd(name, type))
                throw new InvalidOperationException($"{project}: Duplicate custom type: {name}");
        }

        var entityElements = ReadArray(root, "entities");
        var entities = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var fieldsByEntity = new Dictionary<string, Dictionary<string, JsonElement>>(StringComparer.Ordinal);
        var navigationNames = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var entity in entityElements)
        {
            var name = GetString(entity, "name");
            RequireIdentifier(name, "entity");
            if (typeDefinitions.ContainsKey(name) || !entities.TryAdd(name, entity))
                throw new InvalidOperationException($"{project}: Duplicate entity/type: {name}");

            var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var field in ReadArray(entity, "fields"))
            {
                var fieldName = GetString(field, "name");
                RequireIdentifier(fieldName, "field");
                if (!fields.TryAdd(fieldName, field))
                    throw new InvalidOperationException($"{project}.{name}: Duplicate field: {fieldName}");

                var fieldType = GetString(field, "type");
                if (!Primitives.Contains(fieldType) && !typeDefinitions.ContainsKey(fieldType))
                    throw new InvalidOperationException($"{project}.{name}.{fieldName}: Unknown field type: {fieldType}");

                ValidateFieldMetadata(project, name, fieldName, field, fieldType);
            }

            var primaryKeyName = GetPrimaryKeyName(entity);
            if (!fields.TryGetValue(primaryKeyName, out var primaryKey))
                throw new InvalidOperationException($"{project}.{name}: Primary key field not found: {primaryKeyName}");
            if (!GetBoolean(primaryKey, "required"))
                throw new InvalidOperationException($"{project}.{name}: Primary key must be required: {primaryKeyName}");
            _ = EffectiveStorageType(primaryKey, typeDefinitions, $"{project}.{name}.{primaryKeyName}");

            fieldsByEntity.Add(name, fields);
            navigationNames.Add(name, new HashSet<string>(fields.Keys, StringComparer.Ordinal));
        }

        var symbols = new Dictionary<string, JsonElement>(typeDefinitions, StringComparer.Ordinal);
        foreach (var entity in entities)
            symbols.Add(entity.Key, entity.Value);
        var statusContracts = typeDefinitions.ToDictionary(
            item => item.Key,
            item => StatusRepresentationEmitter.Bind(item.Value, symbols),
            StringComparer.Ordinal);

        ValidateRelationships(project, root, entities, fieldsByEntity, typeDefinitions, symbols, navigationNames);

        var seenFeatures = new HashSet<string>(StringComparer.Ordinal);
        var seenOperationIds = new HashSet<string>(StringComparer.Ordinal);
        var featureContracts = new Dictionary<string, FeatureContract>(StringComparer.Ordinal);
        foreach (var feature in ReadArray(root, "features"))
        {
            var id = GetString(feature, "id");
            RequireIdentifier(GetString(feature, "name"), "feature");
            if (!seenFeatures.Add(id))
                throw new InvalidOperationException($"{project}: Duplicate feature id: {id}");

            var contract = FeatureContractBinder.Bind(feature, entities, symbols);
            if (!featureContracts.TryAdd(contract.Id, contract))
                throw new InvalidOperationException($"{project}: Duplicate feature id: {contract.Id}");
            if (!seenOperationIds.Add(contract.Api.OperationId))
                throw new InvalidOperationException($"{project}: Duplicate feature operationId: {contract.Api.OperationId}");
        }

        var methods = ReadArray(root, "methods")
            .Select(method => MethodContractBinder.Bind(method, symbols))
            .OrderBy(method => method.Id, StringComparer.Ordinal)
            .ThenBy(method => method.Version, StringComparer.Ordinal)
            .ToArray();
        var callableRegistry = FeatureMethodRegistry.BuildFromContracts(featureContracts.Values, methods);
        ValidateCallableReferences(featureContracts.Values, callableRegistry);

        var workflows = ReadArray(root, "workflows")
            .Select(workflow => WorkflowBinder.Bind(workflow, entities, statusContracts, featureContracts))
            .ToArray();
        var permissionMatrices = PermissionBinder.Bind(root, entities, featureContracts);
        var rules = RuleBinder.Bind(root, entities, featureContracts);
        return new ManifestSemanticContracts(
            project,
            statusContracts.Values.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray(),
            featureContracts.Values.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray(),
            workflows,
            permissionMatrices,
            rules,
            callableRegistry.Descriptors,
            FlowContractBinder.Bind(root, callableRegistry));
    }

    
    private static void ValidateCallableReferences(
        IEnumerable<FeatureContract> features,
        FeatureMethodRegistry registry)
    {
        foreach (var feature in features)
        {
            foreach (var step in feature.Steps)
            {
                var prefix = step.StartsWith("call-feature:", StringComparison.Ordinal)
                    ? "call-feature:"
                    : step.StartsWith("call-method:", StringComparison.Ordinal)
                        ? "call-method:"
                        : null;
                if (prefix is null)
                    continue;

                var reference = step[prefix.Length..];
                var separator = reference.LastIndexOf('@');
                var id = separator > 0 ? reference[..separator] : reference;
                var version = separator > 0 ? reference[(separator + 1)..] : "1.0.0";
                var expectedInput = feature.Input.Select(parameter => new CallableParameterDescriptor(
                    parameter.Id, parameter.Name, parameter.TypeRef, parameter.Required, parameter.Collection)).ToArray();
                registry.ResolveCall(id, version, expectedInput, feature.Scope, requireAsync: true);
            }
        }
    }

    private static void ValidateFieldMetadata(
        string project, string entity, string fieldName, JsonElement field, string fieldType)
    {
        var hasPrecision = field.TryGetProperty("precision", out var precisionElement);
        var hasScale = field.TryGetProperty("scale", out var scaleElement);
        if (hasPrecision != hasScale)
            throw new InvalidOperationException($"{project}.{entity}.{fieldName}: decimal precision and scale must be specified together");

        if (hasPrecision)
        {
            if (fieldType != "decimal")
                throw new InvalidOperationException($"{project}.{entity}.{fieldName}: precision/scale are only valid for decimal fields");
            var precision = precisionElement.GetInt32();
            var scale = scaleElement.GetInt32();
            if (precision is < 1 or > 38)
                throw new InvalidOperationException($"{project}.{entity}.{fieldName}: decimal precision must be between 1 and 38");
            if (scale < 0 || scale > precision)
                throw new InvalidOperationException($"{project}.{entity}.{fieldName}: decimal scale cannot exceed precision");
        }
    }

    private static void ValidateRelationships(
        string project,
        JsonElement root,
        Dictionary<string, JsonElement> entities,
        Dictionary<string, Dictionary<string, JsonElement>> fieldsByEntity,
        Dictionary<string, JsonElement> typeDefinitions,
        Dictionary<string, JsonElement> symbols,
        Dictionary<string, HashSet<string>> navigationNames)
    {
        var joinTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var relationship in ReadArray(root, "relationships"))
        {
            var name = GetString(relationship, "name");
            var fromName = GetString(relationship, "from");
            var toName = GetString(relationship, "to");
            var cardinality = GetString(relationship, "cardinality");
            RequireIdentifier(name, "relationship");

            if (!entities.TryGetValue(fromName, out var fromEntity))
                throw new InvalidOperationException($"{project}.{name}: Unknown relationship source: {fromName}");
            if (!entities.TryGetValue(toName, out var toEntity))
                throw new InvalidOperationException($"{project}.{name}: Unknown relationship target: {toName}");

            AddNavigationName(project, fromName, name, navigationNames);
            var inverseName = relationship.TryGetProperty("inverseName", out var inverse)
                ? inverse.GetString()
                : null;
            if (!string.IsNullOrWhiteSpace(inverseName))
            {
                RequireIdentifier(inverseName, "inverse navigation");
                AddNavigationName(project, toName, inverseName, navigationNames);
            }

            if (cardinality == "manyToMany")
            {
                if (!relationship.TryGetProperty("joinTable", out var joinTableElement) ||
                    joinTableElement.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(joinTableElement.GetString()))
                    throw new InvalidOperationException($"{project}.{name}: joinTable is required for manyToMany");
                var joinTable = joinTableElement.GetString()!;
                if (!Regex.IsMatch(joinTable, @"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant))
                    throw new InvalidOperationException($"{project}.{name}: Invalid joinTable identifier: {joinTable}");
                if (!joinTables.Add(joinTable))
                    throw new InvalidOperationException($"{project}.{name}: Duplicate joinTable: {joinTable}");
                if (relationship.TryGetProperty("onDelete", out _))
                    throw new InvalidOperationException($"{project}.{name}: onDelete is configured on foreign-key relationships, not manyToMany");
                continue;
            }

            if (!relationship.TryGetProperty("foreignKey", out var foreignKeyElement) ||
                foreignKeyElement.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(foreignKeyElement.GetString()))
                throw new InvalidOperationException($"{project}.{name}: foreignKey is required for {cardinality}");
            var foreignKeyName = foreignKeyElement.GetString()!;
            var isManyToOne = cardinality == "manyToOne";
            var dependentName = isManyToOne ? fromName : toName;
            var principalName = isManyToOne ? toName : fromName;
            var dependentFields = fieldsByEntity[dependentName];
            if (!dependentFields.TryGetValue(foreignKeyName, out var foreignKey))
                throw new InvalidOperationException($"{project}.{name}: Unknown foreign key: {dependentName}.{foreignKeyName}");

            var principalEntity = entities[principalName];
            var principalKeyName = GetPrimaryKeyName(principalEntity);
            var principalKey = fieldsByEntity[principalName][principalKeyName];
            var expectedType = EffectiveStorageType(principalKey, typeDefinitions, $"{project}.{principalName}.{principalKeyName}", symbols);
            var actualType = EffectiveStorageType(foreignKey, typeDefinitions, $"{project}.{dependentName}.{foreignKeyName}", symbols);
            if (!string.Equals(expectedType, actualType, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"{project}.{name}: Foreign key type {actualType} does not match primary key type {expectedType}");

            var foreignKeyRequired = GetBoolean(foreignKey, "required");
            var foreignKeyUnique = foreignKey.TryGetProperty("unique", out var unique) && unique.GetBoolean();
            if (cardinality == "oneToOne" && !foreignKeyUnique)
                throw new InvalidOperationException($"{project}.{name}: oneToOne foreign key must be unique");
            if (cardinality != "oneToOne" && foreignKeyUnique)
                throw new InvalidOperationException($"{project}.{name}: unique foreign key is only valid for oneToOne relationships");

            var onDelete = relationship.TryGetProperty("onDelete", out var deleteRule)
                ? deleteRule.GetString()
                : "restrict";
            if (onDelete == "setNull" && foreignKeyRequired)
                throw new InvalidOperationException($"{project}.{name}: SET NULL requires an optional foreign key");
        }
    }

    private static void AddNavigationName(
        string project, string entity, string navigation, Dictionary<string, HashSet<string>> navigationNames)
    {
        if (!navigationNames[entity].Add(navigation))
            throw new InvalidOperationException($"{project}.{entity}: Navigation name collides with an existing field/navigation: {navigation}");
    }

    private static string EffectiveStorageType(
        JsonElement field,
        Dictionary<string, JsonElement> typeDefinitions,
        string context,
        IReadOnlyDictionary<string, JsonElement>? symbols = null)
    {
        var type = GetString(field, "type");
        if (!typeDefinitions.TryGetValue(type, out var definition))
            return type;

        var kind = GetString(definition, "kind");
        if (kind is "recordStruct" or "class")
            return GetString(definition, "baseType");
        if (kind == "lookup" && symbols is not null)
            return StatusRepresentationEmitter.Bind(definition, symbols).BaseType!;

        throw new InvalidOperationException($"{context}: Entity keys and foreign keys must use primitive, recordStruct, class or lookup types");
    }

    private static string GetPrimaryKeyName(JsonElement entity) =>
        entity.TryGetProperty("primaryKey", out var primaryKey) ? primaryKey.GetString()! : "Id";

    private static bool GetBoolean(JsonElement element, string name) =>
        element.GetProperty(name).GetBoolean();

    private static string GetString(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new InvalidOperationException($"Missing {name}");

    private static JsonElement[] ReadArray(JsonElement root, string name) =>
        root.TryGetProperty(name, out var element) ? element.EnumerateArray().ToArray() : [];

    private static void RequireIdentifier(string name, string context)
    {
        if (!Regex.IsMatch(name, @"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant) ||
            LanguageIdentifiers.IsReserved(name))
            throw new InvalidOperationException($"Invalid {context} identifier: {name}");
    }
}
