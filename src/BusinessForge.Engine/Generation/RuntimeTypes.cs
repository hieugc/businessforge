using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Generation;

/// <summary>
/// Shared naming and C# type mapping for generated runtime code.
/// Replaces scripts/runtime_types.py.
/// </summary>
public static partial class RuntimeTypes
{
    private static readonly Dictionary<string, string> PrimitiveMap = new(StringComparer.Ordinal)
    {
        ["uuid"] = "Guid",
        ["string"] = "string",
        ["bool"] = "bool",
        ["byte"] = "byte",
        ["short"] = "short",
        ["int"] = "int",
        ["long"] = "long",
        ["float"] = "float",
        ["double"] = "double",
        ["decimal"] = "decimal",
        ["date"] = "DateOnly",
        ["time"] = "TimeOnly",
        ["datetime"] = "DateTimeOffset",
        ["bytes"] = "byte[]"
    };

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierRegex();

    public static string Identifier(string value)
    {
        if (string.IsNullOrEmpty(value) || !IdentifierRegex().IsMatch(value))
            throw new InvalidOperationException("Invalid generated identifier");
        return value;
    }

    public static string Literal(string value) =>
        JsonSerializer.Serialize(value);

    public static string Pascal(string value)
    {
        Identifier(value);
        return char.ToUpperInvariant(value[0]) + value[1..];
    }

    public static string CSharpType(string typeRef, JsonObject ir)
    {
        if (PrimitiveMap.TryGetValue(typeRef, out var csharp))
            return csharp;

        var known = new HashSet<string>(StringComparer.Ordinal);
        if (ir["types"] is JsonArray types)
        {
            foreach (var t in types)
                if (t?["name"]?.GetValue<string>() is { } n) known.Add(n);
        }
        if (ir["entities"] is JsonArray entities)
        {
            foreach (var e in entities)
                if (e?["name"]?.GetValue<string>() is { } n) known.Add(n);
        }

        if (known.Contains(typeRef))
        {
            var projectId = ir["projectId"]?.GetValue<string>()
                ?? throw new InvalidOperationException("IR missing projectId");
            return Pascal(projectId) + Identifier(typeRef);
        }

        throw new InvalidOperationException($"Unknown generated type: {typeRef}");
    }
}
