using System.Text.Json;

internal static class FlowScalarValue
{
    // Callable contracts can also use model types that the scoped callable adapter owns.
    internal static bool? Matches(JsonElement value, string type) => type switch
    {
        "bool" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "string" => value.ValueKind == JsonValueKind.String,
        "uuid" => value.ValueKind == JsonValueKind.String && value.TryGetGuid(out _),
        "int" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _),
        _ => null
    };
}
