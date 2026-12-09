using System.Text.Json;
using BusinessForge.ModelGen.Execution.Contracts;
using static BusinessForge.ModelGen.Execution.ExternalApi.ExternalClientEmitter;

namespace BusinessForge.ModelGen.Execution.ExternalApi;

internal sealed record BoundExternalOperation(ExternalClientBinding Binding, string Method, string Path, string? IdempotencyHeader);

internal sealed class ExternalClientBinder : IExternalClientBinder
{
    private static readonly string[] Methods = ["get", "head", "options", "post", "patch", "put", "delete"];

    public ExternalClientBindingResult Bind(ExternalOperationRef operation, ApiSpecSnapshot spec)
    {
        try { return new(Resolve(operation, spec).Binding, []); }
        catch (InvalidOperationException error)
        {
            return new(null, [new CompilerDiagnostic("EXTERNAL_BINDING_REJECTED", operation.OperationId, null, error.Message)]);
        }
    }

    internal static BoundExternalOperation Resolve(ExternalOperationRef operation, ApiSpecSnapshot spec)
    {
        if (string.IsNullOrWhiteSpace(operation.OperationId) || string.IsNullOrWhiteSpace(operation.CredentialRef) ||
            operation.Timeout <= TimeSpan.Zero || operation.Timeout > TimeSpan.FromMinutes(2) ||
            operation.MaxAttempts is < 1 or > 5 || !Enum.IsDefined(operation.RetrySafety) ||
            (operation.RetrySafety == ExternalRetrySafety.NoRetry && operation.MaxAttempts != 1))
            throw Invalid("EXTERNAL_POLICY_INVALID", operation.OperationId);

        var root = spec.Specification;
        if (root.ValueKind != JsonValueKind.Object || !string.Equals(Digest(root), spec.Digest, StringComparison.OrdinalIgnoreCase))
            throw Invalid("EXTERNAL_SPEC_DIGEST_MISMATCH", operation.OperationId);
        if (!Text(root, "openapi").StartsWith("3.0.", StringComparison.Ordinal) || !HasOnlyLocalReferences(root) ||
            !root.TryGetProperty("paths", out var paths) || paths.ValueKind != JsonValueKind.Object)
            throw Invalid("EXTERNAL_SPEC_UNSUPPORTED", operation.OperationId);

        var matches = (from path in paths.EnumerateObject()
                       where path.Value.ValueKind == JsonValueKind.Object
                       from endpoint in path.Value.EnumerateObject()
                       where Methods.Contains(endpoint.Name, StringComparer.Ordinal) &&
                           Text(endpoint.Value, "operationId") == operation.OperationId
                       select (Path: path, Endpoint: endpoint)).ToArray();
        if (matches.Length != 1)
            throw Invalid("EXTERNAL_OPERATION_MISMATCH", operation.OperationId);

        var (selectedPath, selectedOperation) = matches[0];
        if (!selectedPath.Name.StartsWith('/') || selectedPath.Name.StartsWith("//", StringComparison.Ordinal) ||
            selectedPath.Name.Contains('\\') || selectedPath.Name.Contains('?') || selectedPath.Name.Contains('#') ||
            selectedPath.Name.Split('/').Any(part => part is "." or ".."))
            throw Invalid("EXTERNAL_OPERATION_PATH_INVALID", operation.OperationId);
        var endpointSpec = selectedOperation.Value;
        var requestType = endpointSpec.TryGetProperty("requestBody", out var body)
            ? SchemaType(root, Expand(root, body), operation.OperationId) : "void";
        if (!endpointSpec.TryGetProperty("responses", out var responses) || responses.ValueKind != JsonValueKind.Object)
            throw Invalid("EXTERNAL_RESPONSE_SCHEMA_REQUIRED", operation.OperationId);
        var success = responses.EnumerateObject().Where(response => response.Name.Length == 3 &&
            response.Name[0] == '2' && response.Name.All(char.IsAsciiDigit)).ToArray();
        if (success.Length != 1)
            throw Invalid("EXTERNAL_SINGLE_SUCCESS_SCHEMA_REQUIRED", operation.OperationId);
        var response = Expand(root, success[0].Value);
        var responseType = success[0].Name == "204" && !response.TryGetProperty("content", out _)
            ? "void" : SchemaType(root, response, operation.OperationId);

        var method = selectedOperation.Name.ToUpperInvariant();
        var header = ReadIdempotencyHeader(root, selectedPath.Value, endpointSpec, operation, method);
        return new(new(operation.OperationId, spec.Digest.ToLowerInvariant(), requestType, responseType,
            operation.CredentialRef, operation.Timeout, operation.MaxAttempts, operation.RetrySafety), method, selectedPath.Name, header);
    }

    private static string? ReadIdempotencyHeader(JsonElement root, JsonElement path, JsonElement endpoint,
        ExternalOperationRef operation, string method)
    {
        if (operation.RetrySafety == ExternalRetrySafety.IdempotentOperation && method is not ("GET" or "HEAD" or "OPTIONS"))
            throw Invalid("EXTERNAL_WRITE_IDEMPOTENCY_REQUIRED", operation.OperationId);
        if (operation.RetrySafety != ExternalRetrySafety.RequiresIdempotencyKey) return null;

        // A request header declaration alone does not guarantee that the remote service deduplicates writes.
        const string headerName = "Idempotency-Key";
        if (Text(endpoint, "x-businessforge-idempotency-key") != headerName ||
            !Parameters(endpoint).Concat(Parameters(path)).Select(item => Expand(root, item)).Any(item =>
                Text(item, "in") == "header" && Text(item, "name") == headerName &&
                item.TryGetProperty("required", out var required) && required.ValueKind == JsonValueKind.True &&
                item.TryGetProperty("schema", out var schema) && Text(Expand(root, schema), "type") == "string"))
            throw Invalid("EXTERNAL_IDEMPOTENCY_CONTRACT_MISSING", operation.OperationId);
        return headerName;
    }

    private static IEnumerable<JsonElement> Parameters(JsonElement component) =>
        component.TryGetProperty("parameters", out var parameters) && parameters.ValueKind == JsonValueKind.Array
            ? parameters.EnumerateArray().ToArray() : [];

    private static string SchemaType(JsonElement root, JsonElement component, string id)
    {
        if (component.ValueKind != JsonValueKind.Object || !component.TryGetProperty("content", out var content) ||
            content.ValueKind != JsonValueKind.Object || !content.TryGetProperty("application/json", out var media) ||
            media.ValueKind != JsonValueKind.Object || !media.TryGetProperty("schema", out var schema) ||
            Expand(root, schema).ValueKind != JsonValueKind.Object)
            throw Invalid("EXTERNAL_JSON_SCHEMA_REQUIRED", id);
        var reference = Text(schema, "$ref");
        var type = Text(schema, "type");
        if (reference.Length != 0) return reference[(reference.LastIndexOf('/') + 1)..];
        if (type.Length != 0) return type;
        throw Invalid("EXTERNAL_JSON_SCHEMA_REQUIRED", id);
    }

    private static JsonElement Expand(JsonElement root, JsonElement component)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (Text(component, "$ref") is { Length: > 0 } reference)
        {
            if (!seen.Add(reference)) throw Invalid("EXTERNAL_REFERENCE_CYCLE", reference);
            component = root;
            foreach (var segment in reference[2..].Split('/'))
            {
                var property = segment.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
                if (component.ValueKind != JsonValueKind.Object || !component.TryGetProperty(property, out component))
                    throw Invalid("EXTERNAL_REFERENCE_NOT_FOUND", reference);
            }
        }
        return component;
    }

    private static bool HasOnlyLocalReferences(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.Array) return item.EnumerateArray().All(HasOnlyLocalReferences);
        if (item.ValueKind != JsonValueKind.Object) return true;
        var names = new HashSet<string>(StringComparer.Ordinal);
        return item.EnumerateObject().All(property => names.Add(property.Name) &&
            (property.Name == "$ref" ? property.Value.ValueKind == JsonValueKind.String &&
                property.Value.GetString()!.StartsWith("#/", StringComparison.Ordinal) : HasOnlyLocalReferences(property.Value)));
    }

    private static string Text(JsonElement item, string property) => item.ValueKind == JsonValueKind.Object &&
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
}
