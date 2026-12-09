using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Registry;

/// <summary>
/// Edits project manifests deterministically without an LLM.
/// Replaces scripts/modelctl.py.
/// </summary>
public static partial class ModelRegistryCli
{
    private static readonly HashSet<string> Primitives = new(
        ["uuid", "string", "short", "int", "long", "byte", "float", "double", "decimal", "bool", "date", "time", "datetime", "binary"],
        StringComparer.Ordinal);

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z_0-9]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierRegex();

    public static int Run(string[] args)
    {
        if (args.Length < 2)
            throw new ArgumentException("Usage: modelctl <init-project|add-entity|add-field|add-relationship|add-enum|add-value-type|show> <project> ...");

        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        var schemaDir = Path.Combine(root, "business", "projects");
        var cmd = args[0];
        var project = Identifier(args[1]);
        var path = Path.Combine(schemaDir, $"{project}.json");

        if (cmd == "init-project")
        {
            Directory.CreateDirectory(schemaDir);
            if (File.Exists(path)) throw new InvalidOperationException($"Project already exists: {project}");
            var initObj = new JsonObject
            {
                ["schemaVersion"] = "1.0",
                ["project"] = project,
                ["types"] = new JsonArray(),
                ["entities"] = new JsonArray()
            };
            Save(path, initObj);
            Console.WriteLine($"Updated: {path}");
            return 0;
        }

        if (!File.Exists(path))
            throw new InvalidOperationException($"Project {project} not found; run init-project");

        var manifest = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        switch (cmd)
        {
            case "show":
                Console.WriteLine(manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                return 0;
            case "add-entity" when args.Length >= 3:
                AddEntity(manifest, args[2]);
                break;
            case "add-field" when args.Length >= 5:
                AddField(manifest, args[2], args[3], args[4], args.Contains("--required"),
                    args.Contains("--unique"), ParseOptInt(args, "--precision"), ParseOptInt(args, "--scale"));
                break;
            case "add-enum" when args.Length >= 4:
                var kind = ParseOptString(args, "--kind") ?? "enum";
                var vals = args[3..].Where(a => !a.StartsWith("--", StringComparison.Ordinal) && a != kind).ToArray();
                AddEnum(manifest, args[2], vals, kind);
                break;
            case "add-value-type" when args.Length >= 4:
                AddValueType(manifest, args[2], args[3]);
                break;
            default:
                throw new ArgumentException($"Unsupported modelctl command or arguments: {cmd}");
        }

        Save(path, manifest);
        Console.WriteLine($"Updated: {path}");
        return 0;
    }

    public static void AddEntity(JsonObject manifest, string name)
    {
        Identifier(name);
        var entities = manifest["entities"]!.AsArray();
        if (entities.Any(e => e?["name"]?.GetValue<string>() == name))
            throw new InvalidOperationException($"Entity already exists: {name}");
        entities.Add(new JsonObject
        {
            ["name"] = name,
            ["fields"] = new JsonArray
            {
                new JsonObject { ["name"] = "Id", ["type"] = "uuid", ["required"] = true }
            }
        });
    }

    public static void AddField(
        JsonObject manifest,
        string entity,
        string name,
        string fieldType,
        bool required,
        bool unique = false,
        int? precision = null,
        int? scale = null)
    {
        Identifier(entity);
        Identifier(name);
        var target = manifest["entities"]!.AsArray().FirstOrDefault(e => e?["name"]?.GetValue<string>() == entity)?.AsObject()
            ?? throw new InvalidOperationException($"Entity not found: {entity}");
        var customTypes = (manifest["types"]?.AsArray() ?? [])
            .Select(t => t?["name"]?.GetValue<string>())
            .Where(s => s is not null)
            .ToHashSet(StringComparer.Ordinal);
        if (!Primitives.Contains(fieldType) && !customTypes.Contains(fieldType))
            throw new InvalidOperationException($"Unknown field type: {fieldType}");
        var fields = target["fields"]!.AsArray();
        if (fields.Any(f => f?["name"]?.GetValue<string>() == name))
            throw new InvalidOperationException($"Field already exists: {entity}.{name}");
        if (precision is not null || scale is not null)
        {
            if (fieldType != "decimal") throw new InvalidOperationException("Precision and scale are only valid for decimal fields");
            if (precision is null || scale is null || precision < 1 || precision > 38 || scale < 0 || scale > precision)
                throw new InvalidOperationException("Decimal precision must be 1..38 and scale must be 0..precision");
        }
        var field = new JsonObject { ["name"] = name, ["type"] = fieldType, ["required"] = required };
        if (unique) field["unique"] = true;
        if (precision is not null) { field["precision"] = precision; field["scale"] = scale; }
        fields.Add(field);
    }

    public static void AddEnum(JsonObject manifest, string name, string[] values, string kind)
    {
        Identifier(name);
        var types = (manifest["types"] ??= new JsonArray()).AsArray();
        if (types.Any(t => t?["name"]?.GetValue<string>() == name))
            throw new InvalidOperationException($"Type already exists: {name}");
        if (values.Length == 0 || values.Distinct(StringComparer.Ordinal).Count() != values.Length)
            throw new InvalidOperationException("Values must be non-empty and unique");
        var arr = new JsonArray();
        foreach (var v in values) { Identifier(v); arr.Add(v); }
        types.Add(new JsonObject { ["name"] = name, ["kind"] = kind, ["values"] = arr });
    }

    public static void AddValueType(JsonObject manifest, string name, string baseType)
    {
        Identifier(name);
        if (baseType is not ("uuid" or "string" or "int"))
            throw new InvalidOperationException("Value type base must be uuid, string, or int");
        var types = (manifest["types"] ??= new JsonArray()).AsArray();
        if (types.Any(t => t?["name"]?.GetValue<string>() == name))
            throw new InvalidOperationException($"Type already exists: {name}");
        types.Add(new JsonObject { ["name"] = name, ["kind"] = "recordStruct", ["baseType"] = baseType });
    }

    private static string Identifier(string value) =>
        IdentifierRegex().IsMatch(value) ? value : throw new InvalidOperationException($"Invalid identifier: {value}");

    private static int? ParseOptInt(string[] args, string flag)
    {
        var idx = Array.IndexOf(args, flag);
        return idx >= 0 && idx + 1 < args.Length ? int.Parse(args[idx + 1]) : null;
    }

    private static string? ParseOptString(string[] args, string flag)
    {
        var idx = Array.IndexOf(args, flag);
        return idx >= 0 && idx + 1 < args.Length ? args[idx + 1] : null;
    }

    private static void Save(string path, JsonNode manifest) =>
        File.WriteAllText(path, manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
}
