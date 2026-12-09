using System.Text.Json;

namespace BusinessForge.ModelGen.Parsing;

internal static class ManifestJson
{
    internal static string GetString(JsonElement obj, string name) => obj.GetProperty(name).GetString() ?? throw new InvalidOperationException($"Missing {name}");
    internal static JsonElement[] ReadArray(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) ? value.EnumerateArray().ToArray() : [];
}
