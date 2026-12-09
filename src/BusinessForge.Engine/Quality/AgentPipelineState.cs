using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Quality;

internal sealed class AgentPipelineState(string root)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private static readonly string[] InputRoots =
        ["src", "scripts", "tools", "tests", "business", "architecture", "config", "docs", ".agents", ".github", ".githooks",
         "quality", ".editorconfig", "AGENTS.md", "README.md", "global.json", "tasks", "Directory.Build.props",
         "Directory.Packages.props", "BusinessForge.Build.proj", "BusinessForge.slnx"];
    internal sealed record Meta(string Id, string Kind, string Owner, DateTimeOffset CreatedAt);
    internal sealed record Claim(string Agent, string[] Paths);
    internal sealed record Candidate(string Head, string InputDiff, string UntrackedInput, string Spec);

    internal string Root => root;
    internal string Local => Safe(root, ".businessforge", "pipeline-runs");
    internal string TaskPath(string task) => Safe(Local, TaskId(task));
    internal Meta ReadMeta(string task) => Read<Meta>(Safe(TaskPath(task), "task.json"));

    internal static string TaskId(string value) => Regex.IsMatch(value, @"\A[A-Za-z0-9][A-Za-z0-9._-]{1,63}\z")
        ? value : throw new ArgumentException("Invalid task ID");

    internal static string Safe(string basePath, params string[] components)
    {
        var current = basePath;
        foreach (var item in components)
        {
            if (item is "." or ".." || item.Length == 0 || item.Contains('/') || item.Contains('\\'))
                throw new ArgumentException("Unsafe local path component");
            current = Path.Combine(current, item);
            if (new FileInfo(current).LinkTarget is not null || new DirectoryInfo(current).LinkTarget is not null)
                throw new InvalidOperationException("Refusing symbolic link: " + current);
        }
        return current;
    }

    internal static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json)
        ?? throw new InvalidDataException($"Missing JSON in {path}");

    internal static void Write<T>(string path, T value)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                JsonSerializer.Serialize(stream, value, Json);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    internal static string ToJson<T>(T value) => JsonSerializer.Serialize(value, Json);
    internal static string Hash(string value) => Hash(Encoding.UTF8.GetBytes(value));
    internal static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));

    internal static FileStream ExclusiveFile(string path)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (attempt < 49) { Thread.Sleep(30); }
        }
    }

    internal T Locked<T>(Func<Dictionary<string, Claim>, T> action, bool persist = true)
    {
        Directory.CreateDirectory(Local);
        using var guard = ExclusiveFile(Safe(Local, "claims.lock"));
        var path = Safe(Local, "claims.json");
        var claims = File.Exists(path) ? Read<Dictionary<string, Claim>>(path) : [];
        var result = action(claims);
        if (persist) Write(path, claims);
        return result;
    }

    internal bool IsClaimed(string task, string agent, bool requirePaths = false) =>
        Locked(claims => claims.TryGetValue(task, out var row) && row.Agent == agent &&
            (!requirePaths || row.Paths.Length > 0), persist: false);

    internal void SetClaim(string task, string agent, string verb, string[] paths)
    {
        if (ReadMeta(task).Owner != agent) throw new InvalidOperationException("Task owner differs from agent");
        if (verb == "reserve-paths" && paths.Length == 0) throw new ArgumentException("Supply --paths");
        foreach (var path in paths)
        {
            var parts = path.Split('/');
            if (!InputRoots.Contains(parts[0], StringComparer.Ordinal))
                throw new ArgumentException($"Path is outside the product inputs: {path}");
            _ = Safe(root, parts);
        }

        Locked<object?>(claims =>
        {
            claims.TryGetValue(task, out var prior);
            if (prior is not null && prior.Agent != agent) throw new InvalidOperationException("Claim belongs to another agent");
            switch (verb)
            {
                case "claim": claims.TryAdd(task, new Claim(agent, [])); break;
                case "release": claims.Remove(task); break;
                case "reserve-paths":
                    if (prior is null) throw new InvalidOperationException("Claim the task before reserving paths");
                    foreach (var other in claims.Where(x => x.Key != task))
                        foreach (var item in other.Value.Paths)
                            if (paths.Any(path => Overlaps(path, item)))
                                throw new InvalidOperationException($"Overlapping reservation from {other.Key}: {item}");
                    claims[task] = prior with { Paths = prior.Paths.Concat(paths).Distinct().Order(StringComparer.Ordinal).ToArray() };
                    break;
                default: throw new ArgumentException("Unknown claim operation");
            }
            return null;
        });
    }

    private static bool Overlaps(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase) ||
        a.StartsWith(b + "/", StringComparison.OrdinalIgnoreCase) || b.StartsWith(a + "/", StringComparison.OrdinalIgnoreCase);

    internal string Git(params string[] args)
    {
        var result = LocalToolProcess.Run("git", args, root);
        return result.ExitCode == 0 ? result.Stdout : throw new InvalidOperationException($"Git {args[0]} failed: {result.Stderr}");
    }

    internal Candidate Snapshot(string task)
    {
        var head = Git("rev-parse", "HEAD").Trim();
        var patch = Git(["diff", "--no-ext-diff", "--no-textconv", "--binary", "HEAD", "--", .. InputRoots]);
        var paths = Git(["ls-files", "--others", "--exclude-standard", "-z", "--", .. InputRoots])
            .Split('\0', StringSplitOptions.RemoveEmptyEntries);
        var extras = paths.Select(p =>
        {
            var path = Safe(root, p.Split('/'));
            return new { p, sha = Hash(File.ReadAllBytes(path)) };
        }).ToArray();
        var spec = TaskPath(task);
        var specs = Directory.EnumerateFiles(spec, "*.md").Append(Safe(spec, "task.json"))
            .Order(StringComparer.Ordinal).Select(path => Hash(File.ReadAllBytes(Safe(spec, Path.GetFileName(path))))).ToArray();
        return new Candidate(head, Hash(patch), Hash(ToJson(extras)), Hash(ToJson(specs)));
    }
}
