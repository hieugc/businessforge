using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Quality;

internal static class DevOpsChecks
{
    private static readonly Regex Script = new(@"(?<![\w./-])(?:\./)?(scripts/[A-Za-z0-9_./-]+\.(?:sh|ps1))\b");
    private static readonly Regex Wrapper = new(@"\$(?:\{script_dir\}|script_dir)/([A-Za-z0-9_./-]+\.sh)\b");
    private const string WorkflowReader = "puts JSON.generate(Psych.safe_load(File.read(ARGV.fetch(0)), aliases: true))";

    internal static int Run(string[] args)
    {
        if (args.Length != 0) throw new ArgumentException("Usage: devops-check");
        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        var errors = Inspect(root);
        foreach (var error in errors) Console.Error.WriteLine(error);
        if (errors.Count == 0)
            Console.WriteLine("DevOps checks passed: shell syntax and ownership, workflow graph, MSBuild targets and literal script references.");
        return errors.Count == 0 ? 0 : 1;
    }

    internal static List<string> Inspect(string root)
    {
        var errors = CheckMsBuild(root);
        var scripts = Path.Combine(root, "scripts");
        var hooks = new[] { "pre-commit", "pre-push" }.Select(p => Path.Combine(root, ".githooks", p));
        var shellScripts = Directory.GetFiles(scripts, "*.sh", SearchOption.AllDirectories);
        errors.AddRange(CheckScriptOwnership(scripts, shellScripts));
        foreach (var path in shellScripts.Concat(hooks).Order())
        {
            var label = Path.GetRelativePath(root, path);
            var syntax = LocalToolProcess.Run("bash", ["-n", path], root);
            if (syntax.ExitCode != 0) errors.Add($"{label}: {syntax.Stderr.Trim()}");
            else errors.AddRange(CheckCommands(root, File.ReadAllText(path), label, Path.GetDirectoryName(path)));
        }
        foreach (var path in Directory.EnumerateFiles(scripts, "*.ps1", SearchOption.AllDirectories))
            errors.AddRange(CheckCommands(root, File.ReadAllText(path), Path.GetRelativePath(root, path)));
        var workflows = Path.Combine(root, ".github/workflows");
        foreach (var path in Directory.EnumerateFiles(workflows).Where(p => Path.GetExtension(p) is ".yaml" or ".yml").Order())
        {
            // Reuse the same system YAML parser as the existing Git fast check; never execute workflow steps.
            var parsed = LocalToolProcess.Run("ruby", ["-rpsych", "-rjson", "-e", WorkflowReader, path], root);
            var label = Path.GetRelativePath(root, path);
            if (parsed.ExitCode != 0) { errors.Add($"{label}: {parsed.Stderr.Trim()}"); continue; }
            using var workflow = JsonDocument.Parse(parsed.Stdout);
            errors.AddRange(CheckWorkflow(root, workflow.RootElement, label));
        }
        return errors;
    }

    internal static IEnumerable<string> CheckScriptOwnership(string scriptsRoot, IReadOnlyCollection<string> paths)
    {
        // A single command name must resolve to one Bash implementation on every supported filesystem.
        foreach (var group in paths.GroupBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase))
            if (group.Count() > 1)
                yield return $"Duplicate Bash command {group.Key}: {string.Join(", ", group.Select(p => Path.GetRelativePath(scriptsRoot, p)).Order())}";

        foreach (var path in paths.Where(p => Path.GetDirectoryName(p) == scriptsRoot))
            if (Wrapper.IsMatch(File.ReadAllText(path)))
                yield return $"Remove forwarding-only root script {Path.GetFileName(path)}; call its implementation directly.";
    }

    internal static string[] CheckCommands(string root, string text, string label, string? parent = null)
    {
        var references = Script.Matches(text).Select(m => Path.Combine(root, m.Groups[1].Value));
        if (parent is not null)
            references = references.Concat(Wrapper.Matches(text).Select(m => Path.Combine(parent, m.Groups[1].Value)));
        return references.Where(p => !Inside(root, p) || !File.Exists(p))
            .Select(p => $"{label}: missing or outside repository: {p}").Distinct().ToArray();
    }

    private static bool Inside(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || Path.IsPathRooted(relative)) return false;
        try { _ = AgentPipelineState.Safe(root, relative.Split(Path.DirectorySeparatorChar)); return true; }
        catch (InvalidOperationException) { return false; }
    }

    internal static List<string> CheckWorkflow(string root, JsonElement workflow, string label)
    {
        var errors = new List<string>();
        if (workflow.ValueKind != JsonValueKind.Object || !workflow.TryGetProperty("jobs", out var jobs)
            || jobs.ValueKind != JsonValueKind.Object || !jobs.EnumerateObject().Any())
            return [$"{label}: workflow has no jobs"];
        var parents = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var job in jobs.EnumerateObject())
        {
            var needed = job.Value.TryGetProperty("needs", out var needs) ? needs : default;
            parents[job.Name] = needed.ValueKind switch
            {
                JsonValueKind.String => [needed.GetString()!],
                JsonValueKind.Array => needed.EnumerateArray().Select(e => e.GetString()!).ToArray(),
                JsonValueKind.Undefined => [],
                _ => throw new InvalidDataException($"{label}:{job.Name}: invalid job prerequisites")
            };
            errors.AddRange(parents[job.Name].Where(d => !jobs.TryGetProperty(d, out _))
                .Select(d => $"{label}:{job.Name}: unknown job in needs: {d}"));
            if (!job.Value.TryGetProperty("steps", out var steps)) continue;
            foreach (var step in steps.EnumerateArray())
                if (step.TryGetProperty("run", out var run))
                    errors.AddRange(CheckCommands(root, run.GetString()!, $"{label}:{job.Name}"));
        }
        var remaining = parents.Keys.ToHashSet(StringComparer.Ordinal);
        while (remaining.Count > 0)
        {
            var available = remaining.Where(p => !parents[p].Any(remaining.Contains)).ToArray();
            if (available.Length == 0) { errors.Add($"{label}: cycle in job prerequisites"); break; }
            remaining.ExceptWith(available);
        }
        return errors;
    }

    internal static List<string> CheckMsBuild(string root)
    {
        const string file = "BusinessForge.Build.proj";
        var document = XDocument.Load(Path.Combine(root, file));
        var targets = document.Root!.Elements("Target").ToArray();
        var names = targets.Select(t => (string?)t.Attribute("Name")).ToHashSet(StringComparer.Ordinal);
        var errors = new List<string>();
        foreach (var target in targets)
        {
            var needs = ((string?)target.Attribute("DependsOnTargets") ?? "")
                .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            errors.AddRange(needs.Where(d => !d.Contains('$') && !names.Contains(d))
                .Select(d => $"{file}:{target.Attribute("Name")?.Value}: unknown target {d}"));
        }
        foreach (var element in document.Descendants())
        {
            errors.AddRange(CheckCommands(root, (string?)element.Attribute("Command") ?? "", file));
            if (!element.HasElements) errors.AddRange(CheckCommands(root, element.Value, file));
        }
        return errors;
    }
}
