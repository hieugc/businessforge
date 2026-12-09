using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BusinessForge.Engine.Generation;

/// <summary>
/// Generation artifact contracts: reference seeds, source inventory, layout conformance, and custom source carry-forward.
/// Replaces scripts/generation_artifacts.py.
/// </summary>
public static partial class GenerationArtifacts
{
    public const string InventoryPath = "reports/source-inventory.json";

    private static readonly string[] CustomRoots =
    [
        "src/App.Domain/Custom/",
        "src/App.Application/Custom/",
        "src/App.Infrastructure/Custom/",
        "src/App.Web/Custom/",
        "frontend/src/Custom/"
    ];

    [GeneratedRegex(@"\A\.bf-applied-[0-9a-f]{64}\.json\z", RegexOptions.CultureInvariant)]
    private static partial Regex AppliedReceiptRegex();

    [GeneratedRegex(@"\bnew\s+[A-Za-z_]\w*DbContext\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex EndpointDbContextRegex();

    public static JsonObject Inventory(string rootDir)
    {
        var root = Path.GetFullPath(rootDir);
        var files = new JsonObject();
        foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Symlinks are forbidden in generated source");
            var rel = Path.GetRelativePath(root, path).Replace('\\', '/');
            if (rel == InventoryPath) continue;
            var sha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
            files[rel] = sha;
        }
        return new JsonObject { ["version"] = 1, ["files"] = files };
    }

    public static List<string> VerifyInventory(string rootDir, JsonObject record)
    {
        var expected = record["files"]!.AsObject().ToDictionary(k => k.Key, v => v.Value!.GetValue<string>(), StringComparer.Ordinal);
        var actual = Inventory(rootDir)["files"]!.AsObject().ToDictionary(k => k.Key, v => v.Value!.GetValue<string>(), StringComparer.Ordinal);
        var diffs = new List<string>();
        diffs.AddRange(expected.Keys.Except(actual.Keys).OrderBy(k => k, StringComparer.Ordinal).Select(p => "missing:" + p));
        diffs.AddRange(actual.Keys.Except(expected.Keys).OrderBy(k => k, StringComparer.Ordinal).Select(p => "added:" + p));
        diffs.AddRange(expected.Keys.Intersect(actual.Keys).OrderBy(k => k, StringComparer.Ordinal)
            .Where(p => expected[p] != actual[p]).Select(p => "modified:" + p));
        return diffs;
    }

    public static bool IsCustomSource(string? relative)
    {
        if (string.IsNullOrEmpty(relative) || relative.Contains('\\')) return false;
        var parts = relative.Split('/');
        var lower = relative.ToLowerInvariant();
        return CustomRoots.Any(r => relative.StartsWith(r, StringComparison.Ordinal))
            && parts.All(p => p.Length > 0 && !p.StartsWith('.') && p is not ("bin" or "obj"))
            && (relative.EndsWith(".cs", StringComparison.Ordinal) || relative.EndsWith(".ts", StringComparison.Ordinal)
                || relative.EndsWith(".tsx", StringComparison.Ordinal) || relative.EndsWith(".css", StringComparison.Ordinal))
            && !lower.EndsWith(".g.cs", StringComparison.Ordinal)
            && !lower.EndsWith(".g.ts", StringComparison.Ordinal)
            && !lower.EndsWith(".generated.ts", StringComparison.Ordinal)
            && !lower.EndsWith(".d.ts", StringComparison.Ordinal);
    }

    public static string SafePath(string rootDir, string relative)
    {
        if (string.IsNullOrEmpty(relative) || relative.Contains('\\') || Path.IsPathRooted(relative))
            throw new InvalidOperationException("Invalid output path");
        var parts = relative.Split('/');
        if (parts.Any(p => p is "" or "." or ".."))
            throw new InvalidOperationException("Output path must remain inside staging");
        var current = Path.GetFullPath(rootDir);
        foreach (var part in parts)
        {
            current = Path.Combine(current, part);
            if ((File.Exists(current) || Directory.Exists(current))
                && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Symlink in output path");
        }
        return current;
    }

    public static string Write(string rootDir, string relative, string content)
    {
        var target = SafePath(rootDir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, content, new UTF8Encoding(false));
        return target;
    }

    public static void CreateSolutionFile(string stageDir)
    {
        var solution = Path.Combine(stageDir, "App.slnx");
        if (File.Exists(solution) || Directory.Exists(solution))
            throw new IOException($"Refusing to overwrite generated solution: {solution}");
        new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("Solution")).Save(solution);
    }

    public static void ValidateTarget(string targetDir)
    {
        if (File.Exists(targetDir) || Directory.Exists(targetDir))
            throw new IOException($"Refusing to overwrite: {targetDir}");
    }

    public static void AddPackage(string projectPath, string name, string version)
    {
        var doc = XDocument.Load(projectPath);
        doc.Root!.Add(new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", name), new XAttribute("Version", version))));
        doc.Save(projectPath);
    }

    public static void AddEmbeddedResource(string projectPath, string include, string logicalName)
    {
        var doc = XDocument.Load(projectPath);
        if (doc.Descendants("EmbeddedResource").Any(e => e.Attribute("Include")?.Value == include))
            throw new InvalidOperationException($"Embedded seed resource already declared: {include}");
        doc.Root!.Add(new XElement("ItemGroup",
            new XElement("EmbeddedResource", new XAttribute("Include", include), new XAttribute("LogicalName", logicalName))));
        doc.Save(projectPath);
    }

    public static string PlannedOutput(JsonObject plan, string generatorId, string pathSuffix)
    {
        if (string.IsNullOrEmpty(pathSuffix) || pathSuffix.Contains('\\') || Path.IsPathRooted(pathSuffix) || pathSuffix.Contains(".."))
            throw new InvalidOperationException("Invalid planned output suffix");
        var suffixParts = pathSuffix.Split('/');
        var matches = new List<string>();
        foreach (var node in plan["outputs"] as JsonArray ?? [])
        {
            if (node is not JsonObject output) continue;
            if (output["generatorId"]?.GetValue<string>() != generatorId || output["required"]?.GetValue<bool>() != true)
                continue;
            var rel = output["relativePath"]?.GetValue<string>();
            if (string.IsNullOrEmpty(rel) || rel.Contains('\\') || Path.IsPathRooted(rel) || rel.Contains(".."))
                throw new InvalidOperationException("Invalid planned output path");
            var relParts = rel.Split('/');
            if (relParts.Length >= suffixParts.Length
                && relParts[^suffixParts.Length..].SequenceEqual(suffixParts, StringComparer.Ordinal))
                matches.Add(rel);
        }
        if (matches.Count == 0) throw new InvalidOperationException($"Missing planned output: {generatorId}/{pathSuffix}");
        if (matches.Count > 1) throw new InvalidOperationException($"Ambiguous planned output: {generatorId}/{pathSuffix}");
        return matches[0];
    }

    public static List<string> CarryCustomSource(string previousDir, string stageDir, string projectId)
    {
        var prevFull = Path.GetFullPath(previousDir);
        var stageFull = Path.GetFullPath(stageDir);
        if (!Directory.Exists(prevFull) || (File.GetAttributes(prevFull) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Previous source must be a trusted generated directory");
        if (!Directory.Exists(stageFull) || (File.GetAttributes(stageFull) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Staging must be a regular directory");
        if (stageFull == prevFull || stageFull.StartsWith(prevFull + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Staging must be outside previous source");

        var actual = Inventory(prevFull)["files"]!.AsObject()
            .Where(kv => !AppliedReceiptRegex().IsMatch(kv.Key))
            .ToDictionary(kv => kv.Key, kv => kv.Value!.GetValue<string>(), StringComparer.Ordinal);
        var plan = JsonNode.Parse(File.ReadAllText(Path.Combine(prevFull, "generation-plan.json")))!["plan"]!.AsObject();
        if (plan["projectId"]?.GetValue<string>() != projectId)
            throw new InvalidOperationException("Previous source project mismatch");
        var record = JsonNode.Parse(File.ReadAllText(Path.Combine(prevFull, InventoryPath)))!.AsObject();
        if (record["version"]?.GetValue<int>() != 1 || record["files"] is not JsonObject expectedObj)
            throw new InvalidOperationException("Unsupported source inventory");
        var expected = expectedObj.ToDictionary(kv => kv.Key, kv => kv.Value!.GetValue<string>(), StringComparer.Ordinal);
        var generated = (plan["outputs"] as JsonArray ?? [])
            .Where(o => o?["owner"]?.GetValue<string>() == "Generated")
            .Select(o => o!["relativePath"]!.GetValue<string>())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool CustomOwned(string p) => !generated.Contains(p) && IsCustomSource(p);

        var actualGen = actual.Where(kv => !CustomOwned(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal);
        var expectedGen = expected.Where(kv => !CustomOwned(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal);
        if (!actualGen.SequenceEqual(expectedGen))
            throw new InvalidOperationException("Previous generated source differs from its inventory");

        var paths = actual.Keys.Where(CustomOwned).OrderBy(p => p, StringComparer.Ordinal).ToList();
        var occupied = Inventory(stageFull)["files"]!.AsObject().Select(kv => kv.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var rel in paths)
        {
            var dest = Path.Combine(stageFull, rel);
            if (occupied.Contains(rel) || File.Exists(dest) || Directory.Exists(dest))
                throw new InvalidOperationException($"Custom source collision: {rel}");
            occupied.Add(rel);
        }

        foreach (var rel in paths)
        {
            var bytes = File.ReadAllBytes(Path.Combine(prevFull, rel));
            if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != actual[rel])
                throw new InvalidOperationException($"Custom source changed while staging: {rel}");
            var dest = Path.Combine(stageFull, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.WriteAllBytes(dest, bytes);
        }
        return paths;
    }

    public static JsonObject CheckLayout(string rootDir, IReadOnlyDictionary<string, string> projects, JsonArray references)
    {
        var root = Path.GetFullPath(rootDir);
        var known = projects.ToDictionary(kv => Path.GetFullPath(kv.Value), kv => kv.Key, StringComparer.Ordinal);
        var expected = references
            .Select(r => (r!["fromProject"]!.GetValue<string>(), r["toProject"]!.GetValue<string>()))
            .ToHashSet();
        var actual = new HashSet<(string, string)>();
        var diagnostics = new List<string>();
        var runner = new BoundedProcessRunner();

        foreach (var (name, path) in projects)
        {
            var full = Path.GetFullPath(path);
            if (!full.StartsWith(root, StringComparison.Ordinal) || !File.Exists(full)
                || (File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0)
            {
                diagnostics.Add("unsafe-project:" + name);
                continue;
            }
            var res = runner.Run("dotnet", ["msbuild", full, "-nologo", "-nodeReuse:false", "-p:Configuration=Release",
                "-getItem:ProjectReference,PackageReference,Compile"], root, root, 30);
            if (res.ExitCode != 0)
            {
                diagnostics.Add("msbuild-evaluation-failed:" + name);
                continue;
            }
            using var itemsDoc = JsonDocument.Parse(res.Stdout);
            var items = itemsDoc.RootElement.GetProperty("Items");
            foreach (var pr in items.GetProperty("ProjectReference").EnumerateArray())
            {
                var target = Path.GetFullPath(pr.GetProperty("FullPath").GetString()!);
                if (!known.TryGetValue(target, out var targetName)) { diagnostics.Add("unresolved-reference:" + name); continue; }
                if (!actual.Add((name, targetName))) diagnostics.Add($"duplicate-reference:{name}:{targetName}");
            }
            var projectRoot = Path.GetDirectoryName(full)!;
            foreach (var comp in items.GetProperty("Compile").EnumerateArray())
            {
                if (!Path.GetFullPath(comp.GetProperty("FullPath").GetString()!).StartsWith(projectRoot, StringComparison.Ordinal))
                    diagnostics.Add("compile-source-outside-project:" + name);
            }
            foreach (var cs in Directory.EnumerateFiles(projectRoot, "*.cs", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
            {
                var rel = Path.GetRelativePath(root, cs).Replace('\\', '/');
                if (rel.Contains("/bin/", StringComparison.Ordinal) || rel.Contains("/obj/", StringComparison.Ordinal)) continue;
                var lines = File.ReadAllLines(cs);
                for (var ln = 1; ln <= lines.Length; ln++)
                {
                    if (name == "Web" && Path.GetFileName(cs) == "BusinessQueryEndpoints.g.cs" && EndpointDbContextRegex().IsMatch(lines[ln - 1]))
                        diagnostics.Add($"endpoint-constructs-dbcontext:{Path.GetFileName(cs)}:{ln}");
                }
            }
        }

        foreach (var p in actual.Except(expected).OrderBy(x => x)) diagnostics.Add($"unexpected-reference:{p.Item1}:{p.Item2}");
        foreach (var p in expected.Except(actual).OrderBy(x => x)) diagnostics.Add($"missing-reference:{p.Item1}:{p.Item2}");

        return new JsonObject
        {
            ["status"] = diagnostics.Count > 0 ? "Failed" : "Passed",
            ["scope"] = "project-reference-and-source-boundary",
            ["checkedProjects"] = new JsonArray(projects.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => JsonValue.Create(k)).ToArray()),
            ["diagnostics"] = new JsonArray(diagnostics.Distinct(StringComparer.Ordinal).OrderBy(d => d, StringComparer.Ordinal).Select(d => JsonValue.Create(d)).ToArray())
        };
    }
}
