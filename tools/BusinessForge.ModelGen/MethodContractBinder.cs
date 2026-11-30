using System.Text.Json;

/// <summary>Typed manifest declaration for a reusable business method.</summary>
internal sealed record MethodContract(
    string Id,
    string Version,
    IReadOnlyList<FeatureParameter> Input,
    IReadOnlyList<FeatureParameter> Output,
    bool IsAsync,
    string SideEffect,
    string Scope,
    string Implementation,
    string HandlerKey,
    string SourcePath);

/// <summary>Converts explicit v1 method declarations into validated callable contracts.</summary>
internal static class MethodContractBinder
{
    internal static MethodContract Bind(
        JsonElement method,
        IReadOnlyDictionary<string, JsonElement> symbols)
    {
        var id = RequiredString(method, "id");
        var version = RequiredString(method, "version");
        var input = FeatureContractBinder.ReadParameters(method, "input", symbols, id);
        var output = FeatureContractBinder.ReadOutput(method, symbols, id);
        var isAsync = RequiredBoolean(method, "isAsync");
        var sideEffect = RequiredString(method, "sideEffect");
        var scope = RequiredString(method, "scope");
        var implementation = RequiredString(method, "implementation");
        var handlerKey = OptionalString(method, "handlerKey") ?? "methods." + id;
        var sourcePath = OptionalString(method, "sourcePath") ?? "methods/" + id;
        return new MethodContract(
            id, version, input, output, isAsync, sideEffect, scope,
            implementation, handlerKey, sourcePath);
    }

    private static string RequiredString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new InvalidOperationException("Method declaration has missing or invalid " + property);

    private static string? OptionalString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool RequiredBoolean(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) &&
        value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : throw new InvalidOperationException("Method declaration has missing or invalid " + property);
}
