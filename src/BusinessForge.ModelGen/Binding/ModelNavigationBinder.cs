using System.Text.Json;
using static BusinessForge.ModelGen.Parsing.ManifestJson;

namespace BusinessForge.ModelGen.Binding;

internal static class ModelNavigationBinder
{
    // A singular inverse takes the FK nullability of the dependent entity.
    internal static Dictionary<string, List<NavigationProperty>> Bind(
        JsonElement[] entities, JsonElement[] relationships)
    {
        var result = entities.ToDictionary(
            entity => GetString(entity, "name"),
            _ => new List<NavigationProperty>(),
            StringComparer.Ordinal);

        foreach (var relationship in relationships)
        {
            var from = GetString(relationship, "from");
            var to = GetString(relationship, "to");
            var name = GetString(relationship, "name");
            var cardinality = GetString(relationship, "cardinality");
            var inverseName = relationship.TryGetProperty("inverseName", out var inverse)
                ? inverse.GetString()
                : null;
            var foreignKeyRequired = true;

            if (cardinality != "manyToMany")
            {
                var foreignKeyName = GetString(relationship, "foreignKey");
                var dependentName = cardinality == "manyToOne" ? from : to;
                var dependent = entities.Single(entity => GetString(entity, "name") == dependentName);
                var foreignKey = ReadArray(dependent, "fields")
                    .Single(field => GetString(field, "name") == foreignKeyName);
                foreignKeyRequired = foreignKey.GetProperty("required").GetBoolean();
            }

            switch (cardinality)
            {
                case "oneToOne":
                    result[from].Add(new NavigationProperty(name, to, false, false));
                    if (!string.IsNullOrWhiteSpace(inverseName))
                        result[to].Add(new NavigationProperty(inverseName, from, false, foreignKeyRequired));
                    break;
                case "oneToMany":
                    result[from].Add(new NavigationProperty(name, to, true, true));
                    if (!string.IsNullOrWhiteSpace(inverseName))
                        result[to].Add(new NavigationProperty(inverseName, from, false, foreignKeyRequired));
                    break;
                case "manyToOne":
                    result[from].Add(new NavigationProperty(name, to, false, foreignKeyRequired));
                    if (!string.IsNullOrWhiteSpace(inverseName))
                        result[to].Add(new NavigationProperty(inverseName, from, true, true));
                    break;
                case "manyToMany":
                    result[from].Add(new NavigationProperty(name, to, true, true));
                    if (!string.IsNullOrWhiteSpace(inverseName))
                        result[to].Add(new NavigationProperty(inverseName, from, true, true));
                    break;
                default:
                    throw new InvalidOperationException("Unsupported relationship cardinality: " + cardinality);
            }
        }

        return result;
    }
}

internal sealed record NavigationProperty(string Name, string TargetEntity, bool IsCollection, bool Required);
