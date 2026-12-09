using System.Text.Json;
using System.Xml.Linq;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Quality;

/// <summary>
/// Audits pinned direct and resolved NuGet/npm dependency licenses against config/dependencies/dependency-policy.json.
/// Replaces scripts/audit_dependencies.py.
/// </summary>
public static class DependencyAuditor
{
    private static readonly string[] NpmWorkspaces = ["src/BusinessForge.Studio", "quality/frontend"];

    public static int Run(string[] args)
    {
        var reportMode = args.Contains("--report", StringComparer.Ordinal);
        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        try
        {
            using var policyDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "config", "dependencies", "dependency-policy.json")));
            var policy = policyDoc.RootElement;
            var direct = CollectDirectDependencies(root);
            var nuget = CollectResolvedNuget(root, policy);
            var npm = CollectResolvedNpm(root);
            var errors = Audit(root, policy, direct, nuget, npm);

            if (errors.Count > 0)
            {
                Console.WriteLine("Dependency policy audit failed:");
                foreach (var error in errors)
                    Console.WriteLine($"- {error}");
                return 1;
            }

            if (reportMode)
            {
                var report = BuildReport(policy, direct, nuget, npm);
                Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            }
            else
            {
                Console.WriteLine($"Dependency policy audit passed: {direct.Count} direct decisions; {nuget.Count} resolved NuGet and {npm.Count} resolved npm licenses reviewed.");
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Dependency audit could not complete: {ex.Message}");
            return 2;
        }
    }

    private static Dictionary<(string Ecosystem, string Name), string> CollectDirectDependencies(string root)
    {
        var deps = new Dictionary<(string, string), string>();
        var centralFile = Path.Combine(root, "Directory.Packages.props");
        var central = new Dictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(centralFile))
        {
            var cdoc = XDocument.Load(centralFile);
            foreach (var node in cdoc.Descendants("PackageVersion"))
            {
                var name = node.Attribute("Include")?.Value ?? "";
                var version = node.Attribute("Version")?.Value ?? "";
                if (!central.TryAdd(name, version))
                    throw new InvalidDataException($"Duplicate central NuGet pin: {name}");
            }
        }

        foreach (var dirName in new[] { "src", "tools", "tests" })
        {
            var baseDir = Path.Combine(root, dirName);
            if (!Directory.Exists(baseDir)) continue;
            foreach (var csproj in Directory.EnumerateFiles(baseDir, "*.csproj", SearchOption.AllDirectories))
            {
                var xdoc = XDocument.Load(csproj);
                var parentDir = Path.GetDirectoryName(csproj)!;
                var grandParent = Path.GetDirectoryName(parentDir)!;
                var owned = grandParent == Path.Combine(root, "src") || grandParent == Path.Combine(root, "tests");
                var projName = Path.GetFileName(parentDir);

                foreach (var node in xdoc.Descendants("PackageReference"))
                {
                    var name = node.Attribute("Include")?.Value;
                    if (string.IsNullOrEmpty(name)) continue;
                    var inline = node.Attribute("Version")?.Value ?? node.Element("Version")?.Value;
                    string? version;
                    if (central.Count > 0 && owned && projName.StartsWith("BusinessForge.", StringComparison.Ordinal))
                    {
                        if (inline is not null || node.Attribute("VersionOverride") is not null || node.Element("VersionOverride") is not null)
                            throw new InvalidDataException($"BusinessForge project overrides central NuGet pin: {Path.GetFileName(csproj)}: {name}");
                        if (!central.TryGetValue(name, out version))
                            throw new InvalidDataException($"Missing central NuGet pin: {name}");
                    }
                    else
                    {
                        version = inline;
                    }

                    if (!string.IsNullOrEmpty(version))
                    {
                        var key = ("nuget", name);
                        if (deps.TryGetValue(key, out var prev) && prev != version)
                            throw new InvalidDataException($"Conflicting direct NuGet versions for {name}: {prev}, {version}");
                        deps[key] = version;
                    }
                }
            }
        }

        foreach (var ws in NpmWorkspaces)
        {
            using var pkgDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, ws, "package.json")));
            foreach (var scope in new[] { "dependencies", "devDependencies", "optionalDependencies" })
            {
                if (!pkgDoc.RootElement.TryGetProperty(scope, out var obj)) continue;
                foreach (var prop in obj.EnumerateObject())
                {
                    var ver = prop.Value.GetString() ?? "";
                    var key = ("npm", prop.Name);
                    if (deps.TryGetValue(key, out var prev) && prev != ver)
                        throw new InvalidDataException($"Conflicting direct npm versions for {prop.Name}: {prev}, {ver}");
                    deps[key] = ver;
                }
            }
        }
        return deps;
    }

    private static Dictionary<(string Name, string Version), string?> CollectResolvedNuget(string root, JsonElement policy)
    {
        var found = new Dictionary<(string, string), string?>();
        var overrides = policy.TryGetProperty("legacyNugetLicenseOverrides", out var ov) ? ov : default;
        foreach (var assets in Directory.EnumerateFiles(root, "project.assets.json", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(root, assets);
            var parts = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (parts.Contains("node_modules") || parts.Contains(".git") || !parts.Contains("obj")) continue;

            using var doc = JsonDocument.Parse(File.ReadAllText(assets));
            var folders = doc.RootElement.TryGetProperty("packageFolders", out var pf)
                ? pf.EnumerateObject().Select(p => p.Name).ToList()
                : [];
            if (!doc.RootElement.TryGetProperty("libraries", out var libs)) continue;
            foreach (var lib in libs.EnumerateObject())
            {
                if (lib.Value.GetProperty("type").GetString() != "package") continue;
                var slash = lib.Name.LastIndexOf('/');
                if (slash <= 0) continue;
                var name = lib.Name[..slash];
                var ver = lib.Name[(slash + 1)..];
                found[(name, ver)] = ResolveNugetLicense(name, ver, folders, overrides);
            }
        }
        return found;
    }

    private static string? ResolveNugetLicense(string id, string version, List<string> folders, JsonElement overrides)
    {
        foreach (var folder in folders)
        {
            var dir = Path.Combine(folder, id.ToLowerInvariant(), version.ToLowerInvariant());
            if (!Directory.Exists(dir)) continue;
            var nuspec = Directory.EnumerateFiles(dir, "*.nuspec").FirstOrDefault();
            if (nuspec is null) continue;
            var xdoc = XDocument.Load(nuspec);
            var lic = xdoc.Descendants().FirstOrDefault(e => e.Name.LocalName == "license");
            if (lic?.Attribute("type")?.Value == "expression")
                return lic.Value.Trim();
            var licUrl = xdoc.Descendants().FirstOrDefault(e => e.Name.LocalName == "licenseUrl")?.Value;
            if (overrides.ValueKind == JsonValueKind.Object && overrides.TryGetProperty($"{id}@{version}", out var ov))
            {
                var ovUrl = ov.TryGetProperty("licenseUrl", out var u) ? u.GetString() : null;
                var ovSrc = ov.TryGetProperty("source", out var s) ? s.GetString() : null;
                if (licUrl == ovUrl && !string.IsNullOrEmpty(ovSrc))
                    return ov.GetProperty("license").GetString();
            }
            return null;
        }
        return null;
    }

    private static Dictionary<(string Name, string Version), string?> CollectResolvedNpm(string root)
    {
        var found = new Dictionary<(string Name, string Version), string?>();
        foreach (var ws in NpmWorkspaces)
        {
            var wsRoot = Path.Combine(root, ws);
            if (!File.Exists(Path.Combine(wsRoot, "pnpm-lock.yaml")) ||
                !File.Exists(Path.Combine(wsRoot, "node_modules", ".modules.yaml")))
                throw new InvalidDataException($"Run a frozen pnpm install before auditing {ws}.");

            // pnpm reports the actual installed tree, including compatible optional packages.
            var result = LocalToolProcess.Run("pnpm", ["licenses", "list", "--json"], wsRoot);
            if (result.ExitCode != 0)
                throw new InvalidDataException($"pnpm license inventory failed: {ws}");
            using var report = JsonDocument.Parse(result.Stdout);
            var reviewed = new HashSet<(string Name, string Version)>();
            foreach (var group in report.RootElement.EnumerateObject())
            foreach (var package in group.Value.EnumerateArray())
            {
                var name = package.GetProperty("name").GetString()!;
                var license = package.TryGetProperty("license", out var value) ? value.GetString() : null;
                foreach (var version in package.GetProperty("versions").EnumerateArray())
                {
                    var key = (Name: name, Version: version.GetString()!);
                    if (found.TryGetValue(key, out var previous) && previous != license)
                        throw new InvalidDataException($"Conflicting resolved npm-registry licenses for {key.Name}@{key.Version}");
                    found[key] = license;
                    reviewed.Add(key);
                }
            }

            // An empty or partial report is not evidence for the pinned direct packages.
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(wsRoot, "package.json")));
            foreach (var scope in new[] { "dependencies", "devDependencies" })
                if (manifest.RootElement.TryGetProperty(scope, out var declared))
                    foreach (var entry in declared.EnumerateObject())
                        if (!reviewed.Contains((entry.Name, entry.Value.GetString()!)))
                            throw new InvalidDataException($"Missing installed license evidence for {ws}: {entry.Name}");
        }
        return found;
    }

    private static List<string> Audit(
        string root,
        JsonElement policy,
        Dictionary<(string Ecosystem, string Name), string> direct,
        Dictionary<(string Name, string Version), string?> nuget,
        Dictionary<(string Name, string Version), string?> npm)
    {
        var errors = new List<string>();
        if (!policy.TryGetProperty("schemaVersion", out var sv) || sv.GetInt32() != 1)
            errors.Add("Unsupported dependency policy schema version");

        var decisions = new Dictionary<(string, string), JsonElement>();
        if (policy.TryGetProperty("decisions", out var decArr))
        {
            foreach (var item in decArr.EnumerateArray())
            {
                var key = (item.GetProperty("ecosystem").GetString() ?? "", item.GetProperty("name").GetString() ?? "");
                if (!decisions.TryAdd(key, item))
                    errors.Add($"Duplicate direct dependency decision: {key.Item1} {key.Item2}");
            }
        }

        var allowed = policy.GetProperty("allowedLicenses").EnumerateArray().Select(e => e.GetString()!).ToHashSet(StringComparer.Ordinal);
        var template = policy.GetProperty("template");
        var templateVer = template.GetProperty("version").GetString();
        // Validate the pin in the canonical bootstrap command, not a second copy.
        const string bootstrapScript = "scripts/init.sh";
        var initScript = File.ReadAllText(Path.Combine(root, bootstrapScript));
        if (!initScript.Contains($"Clean.Architecture.Solution.Template@{templateVer}", StringComparison.Ordinal))
            errors.Add($"Template policy pin does not match {bootstrapScript}");

        var evidence = policy.GetProperty("templateDependencyEvidence");
        if (evidence.GetProperty("templateVersion").GetString() != templateVer)
            errors.Add("Template dependency evidence version does not match template pin");

        var nugetByName = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var ((name, _), lic) in nuget) nugetByName[name] = lic;
        var npmByName = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var ((name, _), lic) in npm) npmByName[name] = lic;

        foreach (var (key, version) in direct.OrderBy(k => k.Key))
        {
            if (!decisions.TryGetValue(key, out var dec))
            {
                errors.Add($"Missing policy decision: {key.Ecosystem} {key.Name}");
                continue;
            }
            var decLicense = dec.GetProperty("license").GetString();
            if (dec.GetProperty("decision").GetString() != "approved" || string.IsNullOrEmpty(dec.GetProperty("rationale").GetString()))
                errors.Add($"Unapproved or rationale-less direct dependency: {key.Ecosystem} {key.Name}");
            if (dec.GetProperty("version").GetString() != version)
                errors.Add($"Version not pinned in policy: {key.Ecosystem} {key.Name} manifest={version} policy={dec.GetProperty("version").GetString()}");
            if (decLicense is null || !allowed.Contains(decLicense))
                errors.Add($"Direct dependency license not allowed: {key.Ecosystem} {key.Name} license={decLicense}");
            var resolvedLic = key.Ecosystem == "nuget"
                ? nugetByName.GetValueOrDefault(key.Name)
                : npmByName.GetValueOrDefault(key.Name);
            if (!string.IsNullOrEmpty(resolvedLic) && resolvedLic != decLicense)
                errors.Add($"Direct dependency license mismatch: {key.Ecosystem} {key.Name} policy={decLicense} resolved={resolvedLic}");
        }

        foreach (var key in decisions.Keys.Where(k => !direct.ContainsKey(k)))
            errors.Add($"Stale direct dependency decision: {key.Item1} {key.Item2}");

        var exceptions = policy.TryGetProperty("resolvedLicenseExceptions", out var excEl) ? excEl : default;
        foreach (var (eco, pkgs) in new[] { ("nuget", nuget), ("npm", npm) })
        {
            foreach (var ((name, ver), lic) in pkgs.OrderBy(k => k.Key))
            {
                var excKey = $"{eco}:{name}@{ver}";
                if (exceptions.ValueKind == JsonValueKind.Object && exceptions.TryGetProperty(excKey, out var exc))
                {
                    var src = exc.TryGetProperty("source", out var s) ? s.GetString() ?? "" : "";
                    if (exc.GetProperty("license").GetString() != lic
                        || string.IsNullOrEmpty(exc.GetProperty("rationale").GetString())
                        || !src.StartsWith("https://", StringComparison.Ordinal))
                        errors.Add($"Invalid resolved license exception: {excKey}");
                }
                else if (string.IsNullOrEmpty(lic) || !allowed.Contains(lic))
                {
                    errors.Add($"Unknown or disallowed resolved license: {eco} {name}@{ver} license={lic}");
                }
            }
        }
        return errors;
    }

    private static object BuildReport(
        JsonElement policy,
        Dictionary<(string Ecosystem, string Name), string> direct,
        Dictionary<(string Name, string Version), string?> nuget,
        Dictionary<(string Name, string Version), string?> npm)
    {
        var resolved = nuget.Select(kv => new { ecosystem = "nuget", name = kv.Key.Name, version = kv.Key.Version, license = kv.Value })
            .Concat(npm.Select(kv => new { ecosystem = "npm", name = kv.Key.Name, version = kv.Key.Version, license = kv.Value }))
            .ToList();
        return new
        {
            policySchemaVersion = policy.GetProperty("schemaVersion").GetInt32(),
            directCount = direct.Count,
            resolvedCount = resolved.Count
        };
    }
}
