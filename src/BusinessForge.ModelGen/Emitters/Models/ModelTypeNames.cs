using System.Text.Json;
using static BusinessForge.ModelGen.Parsing.ManifestJson;

namespace BusinessForge.ModelGen.Emitters.Models;

internal static class ModelTypeNames
{
    internal static string Pascal(string value) => char.ToUpperInvariant(value[0]) + value[1..];
    internal static string CsPrimitive(string type) => type switch
    {
        "string" => "string", "uuid" => "System.Guid", "short" => "short", "int" => "int",
        "long" => "long", "byte" => "byte", "float" => "float", "double" => "double",
        "decimal" => "decimal", "bool" => "bool", "date" => "System.DateOnly",
        "time" => "System.TimeOnly", "datetime" => "System.DateTimeOffset", "binary" => "byte[]",
        _ => throw new InvalidOperationException("Unsupported primitive: " + type)
    };
    internal static string TsPrimitive(string type) => type switch
    {
        "string" or "uuid" or "date" or "time" or "datetime" => "string",
        "short" or "int" or "long" or "byte" or "float" or "double" or "decimal" => "number",
        "bool" => "boolean", "binary" => "Uint8Array",
        _ => throw new InvalidOperationException("Unsupported primitive: " + type)
    };

    internal static string CsFieldType(string type, Dictionary<string, JsonElement> definitions, string prefix)
    {
        if (definitions.TryGetValue(type, out var definition))
            return GetString(definition, "kind") == "constants" ? "string" : prefix + type;
        return CsPrimitive(type);
    }
    internal static string TsFieldType(string type, Dictionary<string, JsonElement> definitions, string prefix) =>
        definitions.ContainsKey(type) ? prefix + type : TsPrimitive(type);
}
