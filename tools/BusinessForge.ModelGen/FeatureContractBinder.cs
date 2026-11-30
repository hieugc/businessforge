using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Converts the v1 manifest feature shape into a typed, immutable contract.
/// This binder is pure: it does not read files, invoke tools, or write generated output.
/// </summary>
internal static class FeatureContractBinder
{
    private static readonly HashSet<string> PrimitiveTypes = new(StringComparer.Ordinal)
    {
        "uuid", "string", "short", "int", "long", "byte", "float", "double",
        "decimal", "bool", "date", "time", "datetime", "binary"
    };

    internal static FeatureContract Bind(
        JsonElement feature,
        IReadOnlyDictionary<string, JsonElement> entities,
        IReadOnlyDictionary<string, JsonElement> symbols)
    {
        var id = RequiredString(feature, "id");
        var name = RequiredString(feature, "name");
        var entityId = OptionalString(feature, "entityId");
        if (entityId is not null && !entities.ContainsKey(entityId))
            throw new InvalidOperationException($"{id}: Unknown feature entity: {entityId}");

        var kind = OptionalString(feature, "kind") ?? (entityId is null ? "action" : "crud");
        var implementation = RequiredString(feature, "implementation");
        var input = ReadParameters(feature, "input", symbols, id);
        var output = ReadOutput(feature, symbols, id);
        var errors = ReadErrors(feature, id);
        var api = ProjectApi(feature, id, name);

        var steps = ReadSteps(feature, id);
        var version = OptionalString(feature, "version") ?? "1.0.0";
        var isAsync = OptionalBoolean(feature, "isAsync") ?? true;
        var sideEffect = OptionalString(feature, "sideEffect") ?? (kind switch
        {
            "query" or "crud" => "read",
            "action" => "write",
            _ => "pure"
        });
        var scope = OptionalString(feature, "scope") ?? "workspace";
        var handlerKey = OptionalString(feature, "handlerKey") ?? "features." + id;
        var sourcePath = OptionalString(feature, "sourcePath") ?? "features/" + id;
        return new FeatureContract(
            id, name, entityId, kind, implementation, input, output, errors, api, steps,
            version, isAsync, sideEffect, scope, handlerKey, sourcePath);
    }

    internal static FeatureApiProjection ProjectApi(JsonElement feature, string id, string name)
    {
        if (!feature.TryGetProperty("api", out var api) || api.ValueKind == JsonValueKind.Null)
        {
            var fallbackOperationId = StableOperationId(id);
            var route = "/api/features/" + Regex.Replace(id.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
            return new FeatureApiProjection("POST", route, fallbackOperationId);
        }

        if (api.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException($"{id}: api must be an object");

        var method = RequiredString(api, "method").ToUpperInvariant();
        if (method is not ("GET" or "POST" or "PUT" or "PATCH" or "DELETE"))
            throw new InvalidOperationException($"{id}: Unsupported API method: {method}");

        var path = RequiredString(api, "path");
        if (!path.StartsWith("/", StringComparison.Ordinal) || path.Contains("..", StringComparison.Ordinal))
            throw new InvalidOperationException($"{id}: API path must be an absolute application path without traversal");

        var operationId = RequiredString(api, "operationId");
        if (!Regex.IsMatch(operationId, @"^[A-Za-z][A-Za-z0-9_.-]*$", RegexOptions.CultureInvariant))
            throw new InvalidOperationException($"{id}: Invalid API operationId: {operationId}");

        return new FeatureApiProjection(method, path, operationId);
    }

    internal static IReadOnlyList<FeatureParameter> ReadParameters(
        JsonElement feature,
        string property,
        IReadOnlyDictionary<string, JsonElement> symbols,
        string featureId)
    {
        if (!feature.TryGetProperty(property, out var value))
            return [];
        if (value.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{featureId}: feature {property} must be an array");

        var result = new List<FeatureParameter>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in value.EnumerateArray())
        {
            var id = RequiredString(item, "id");
            if (!ids.Add(id))
                throw new InvalidOperationException($"{featureId}: Duplicate {property} parameter id: {id}");
            var name = RequiredString(item, "name");
            var typeRef = RequiredString(item, "typeRef");
            EnsureKnownType(typeRef, symbols, $"{featureId}.{property}.{name}", property);
            var required = item.TryGetProperty("required", out var requiredValue) &&
                requiredValue.ValueKind == JsonValueKind.True;
            var collection = item.TryGetProperty("collection", out var collectionValue) &&
                collectionValue.ValueKind == JsonValueKind.True;
            result.Add(new FeatureParameter(id, name, typeRef, required, collection));
        }
        return result;
    }

    internal static IReadOnlyList<FeatureParameter> ReadOutput(
        JsonElement feature,
        IReadOnlyDictionary<string, JsonElement> symbols,
        string featureId)
    {
        if (!feature.TryGetProperty("output", out var output) || output.ValueKind == JsonValueKind.Null)
            return [];
        if (output.ValueKind == JsonValueKind.Array)
            return ReadParameters(feature, "output", symbols, featureId);
        if (output.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException($"{featureId}: feature output must be an object or array");

        var typeRef = RequiredString(output, "typeRef");
        EnsureKnownType(typeRef, symbols, $"{featureId}.output", "output");
        return [new FeatureParameter(
            RequiredString(output, "id"),
            RequiredString(output, "name"),
            typeRef,
            output.TryGetProperty("required", out var required) && required.ValueKind == JsonValueKind.True,
            output.TryGetProperty("collection", out var collection) && collection.ValueKind == JsonValueKind.True)];
    }

    private static IReadOnlyList<string> ReadSteps(JsonElement feature, string featureId)
    {
        if (!feature.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{featureId}: steps must be an array");
        var result = new List<string>();
        foreach (var step in steps.EnumerateArray())
        {
            if (step.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(step.GetString()))
                throw new InvalidOperationException($"{featureId}: execution steps must be non-empty strings");
            result.Add(step.GetString()!);
        }
        // Execution order and repeated steps are business semantics, not set membership.
        return result.AsReadOnly();
    }

    private static IReadOnlyList<string> ReadErrors(JsonElement feature, string featureId)
    {
        if (!feature.TryGetProperty("errors", out var errors))
            return [];
        if (errors.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{featureId}: errors must be an array");
        var result = new List<string>();
        foreach (var error in errors.EnumerateArray())
        {
            if (error.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(error.GetString()))
                throw new InvalidOperationException($"{featureId}: error references must be non-empty strings");
            result.Add(error.GetString()!);
        }
        if (result.Distinct(StringComparer.Ordinal).Count() != result.Count)
            throw new InvalidOperationException($"{featureId}: duplicate error reference");
        return result;
    }

    private static void EnsureKnownType(string typeRef, IReadOnlyDictionary<string, JsonElement> symbols, string context, string contractPart)
    {
        if (!PrimitiveTypes.Contains(typeRef) && !symbols.ContainsKey(typeRef))
            throw new InvalidOperationException($"{context}: Unknown feature {contractPart} type: {typeRef}");
    }

    private static string StableOperationId(string featureId) =>
        Regex.Replace(featureId, @"[^A-Za-z0-9]+", "_").Trim('_').ToLowerInvariant();

    private static string RequiredString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new InvalidOperationException($"Missing or invalid {property}");

    private static string? OptionalString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool? OptionalBoolean(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
            return null;
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidOperationException($"Feature {property} must be a boolean");
        return value.GetBoolean();
    }
}

internal sealed record FeatureParameter(
    string Id,
    string Name,
    string TypeRef,
    bool Required,
    bool Collection);

internal sealed record FeatureApiProjection(
    string Method,
    string Path,
    string OperationId);

internal sealed record FeatureContract(
    string Id,
    string Name,
    string? EntityId,
    string Kind,
    string Implementation,
    IReadOnlyList<FeatureParameter> Input,
    IReadOnlyList<FeatureParameter> Output,
    IReadOnlyList<string> Errors,
    FeatureApiProjection Api,
    IReadOnlyList<string> Steps,
    string Version,
    bool IsAsync,
    string SideEffect,
    string Scope,
    string HandlerKey,
    string SourcePath);
