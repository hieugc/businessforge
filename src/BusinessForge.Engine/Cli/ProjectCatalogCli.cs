using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Cli;

/// <summary>
/// Local BusinessForge project catalog and manifest import/creation CLI.
/// Replaces scripts/project_catalog_cli.py.
/// </summary>
public static partial class ProjectCatalogCli
{
    private const int MaxManifestBytes = 4 * 1024 * 1024;

    [GeneratedRegex(@"\A[a-z][a-z0-9_]{0,62}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SlugRegex();

    public static string ValidateSlug(string? value)
    {
        if (string.IsNullOrEmpty(value) || !SlugRegex().IsMatch(value))
            throw new InvalidOperationException("Project slug must match [a-z][a-z0-9_]{0,62}");
        return value;
    }

    public static (string Name, string Description) ValidateProjectText(string name, string description)
    {
        var n = (name ?? "").Trim();
        var d = (description ?? "").Trim();
        if (n.Length < 2 || n.Length > 80 || n.Any(char.IsControl))
            throw new InvalidOperationException("Project name must contain 2-80 printable characters");
        if (d.Length > 500)
            throw new InvalidOperationException("Project description cannot exceed 500 characters");
        return (n, d);
    }

    public static string CreateProjectManifest(string catalogRoot, string slug, string name, string description = "")
    {
        var s = ValidateSlug(slug);
        var (n, d) = ValidateProjectText(name, description);
        var manifest = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["project"] = s,
            ["name"] = n,
            ["description"] = d,
            ["types"] = new JsonArray(),
            ["entities"] = new JsonArray(),
            ["relationships"] = new JsonArray(),
            ["features"] = new JsonArray(),
            ["workflows"] = new JsonArray(),
            ["rules"] = new JsonArray(),
            ["permissions"] = new JsonArray()
        };
        var bytes = Encoding.UTF8.GetBytes(manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        return SaveImportBytes(catalogRoot, s, bytes);
    }

    public static (byte[] Raw, string Slug, JsonObject Manifest) ReadManifestForImport(string sourcePath)
    {
        if (!File.Exists(sourcePath) || (File.GetAttributes(sourcePath) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Import source must be a regular manifest file");
        var info = new FileInfo(sourcePath);
        if (info.Length > MaxManifestBytes)
            throw new InvalidOperationException("Manifest exceeds the 4 MiB import limit");
        var raw = File.ReadAllBytes(sourcePath);
        var manifest = JsonNode.Parse(raw)?.AsObject()
            ?? throw new InvalidOperationException("Import source is not valid UTF-8 JSON");
        if (manifest["schemaVersion"]?.GetValue<string>() != "1.0")
            throw new InvalidOperationException("Unsupported manifest schema version");
        var slug = ValidateSlug(manifest["project"]?.GetValue<string>());
        if (manifest["entities"] is not JsonArray)
            throw new InvalidOperationException("Manifest entities must be an array");
        return (raw, slug, manifest);
    }

    public static string ImportManifest(string sourcePath, string catalogRoot, string? expectedSha256 = null)
    {
        var (raw, slug, _) = ReadManifestForImport(sourcePath);
        var actual = Convert.ToHexStringLower(SHA256.HashData(raw));
        if (expectedSha256 is not null && !CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(actual), Encoding.ASCII.GetBytes(expectedSha256.ToLowerInvariant())))
            throw new InvalidOperationException("Reviewed manifest changed before apply");
        return SaveImportBytes(catalogRoot, slug, raw);
    }

    public static string SaveImportBytes(string catalogRoot, string slug, byte[] raw)
    {
        Directory.CreateDirectory(catalogRoot);
        var target = Path.Combine(Path.GetFullPath(catalogRoot), ValidateSlug(slug) + ".json");
        var tmp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllBytes(tmp, raw);
        File.Move(tmp, target, overwrite: true);
        return target;
    }

    public static List<(string Project, string Path, int EntityCount, string Sha256)> ListProjects(string catalogRoot)
    {
        if (!Directory.Exists(catalogRoot)) return [];
        var list = new List<(string, string, int, string)>();
        foreach (var file in Directory.EnumerateFiles(catalogRoot, "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            var slug = Path.GetFileNameWithoutExtension(file);
            if (!SlugRegex().IsMatch(slug)) continue;
            var raw = File.ReadAllBytes(file);
            var doc = JsonNode.Parse(raw)?.AsObject();
            if (doc is null) continue;
            var count = (doc["entities"] as JsonArray)?.Count ?? 0;
            list.Add((slug, file, count, Convert.ToHexStringLower(SHA256.HashData(raw))));
        }
        return list;
    }
}
