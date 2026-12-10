using System.Text.RegularExpressions;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Quality;

internal sealed class AgentPipelineCli(string root)
{
    private static readonly string[] Common = ["task-contract.md", "reuse-decision.md", "test-spec.md"];
    private static readonly string[] Detailed = [.. Common, "architecture-spec.md", "interface-contract.md"];
    private static readonly Dictionary<string, string[]> Templates = new(StringComparer.Ordinal)
    {
        ["backend"] = [.. Detailed, "backend-spec.md"], ["frontend"] = [.. Detailed, "frontend-spec.md"],
        ["fullstack"] = [.. Detailed, "backend-spec.md", "frontend-spec.md"],
        ["devops"] = [.. Common, "architecture-spec.md"], ["docs"] = Common
    };
    private static readonly Dictionary<string, string[]> Checks = new(StringComparer.Ordinal)
    {
        ["backend"] = ["scripts/quality/architecture-check.sh", "backend"],
        ["devops"] = ["scripts/quality/architecture-check.sh", "devops"],
        ["studio"] = ["scripts/quality/frontend-lint.sh"],
        ["docs-links"] = []
    };
    private static readonly string[] Agents = ["dot", "codex", "antigravity"];
    private readonly AgentPipelineState state = new(root);

    internal sealed record Receipt(string Task, string Agent, string Check, string[] Command,
        DateTimeOffset Started, DateTimeOffset Finished, int ExitCode, string OutputDigest, string ErrorDigest,
        AgentPipelineState.Candidate Candidate, bool Stable);
    internal sealed record Validation(string Status, string Task, string[] Errors, bool ReleaseEligible = false);
    private sealed record RegistryTask(string Id, string Title);
    private sealed record Registry(RegistryTask[] Tasks);

    public static int Run(string[] args) =>
        new AgentPipelineCli(TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory())).Execute(args);

    internal static IReadOnlyList<string> RequiredTemplates(string kind) =>
        Templates.TryGetValue(kind, out var names) ? names : throw new ArgumentException("Unknown task kind");

    internal int Execute(string[] args)
    {
        if (args.Length == 0 || args is ["--help"])
        {
            Console.WriteLine("Usage: bf-pipeline.sh doctor|init-task|claim|reserve-paths|discover|triage|ready|run|validate|release|docs-links");
            return 0;
        }
        var verb = args[0];
        if (verb is "doctor" or "docs-links")
        {
            if (args.Length != 1) throw new ArgumentException("This command takes no flags");
            return verb == "doctor" ? Doctor() : DocsLinks();
        }

        var opts = Parse(args[1..], verb);
        string Value(string key) => opts.TryGetValue(key, out var value) && value.Length == 1
            ? value[0] : throw new ArgumentException($"--{key} is required");
        if (verb == "triage")
        {
            var selected = opts.ContainsKey("spec") ? Value("spec") : null;
            var mode = opts.ContainsKey("mode") ? Value("mode") : "review";
            if (mode is not ("review" or "auto")) throw new ArgumentException("Unknown triage mode");
            var auto = mode == "auto";
            if ((!auto && opts.ContainsKey("skip")) || (auto && selected is not null))
                throw new ArgumentException("Use --skip only with triage --mode auto, without --spec.");
            var skip = opts.ContainsKey("skip") ? Value("skip").Split(',') : [];
            var triage = PipelineTriage.Read(root, selected, auto, skip);
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(triage,
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
            return triage.Status == "SPEC_STRUCTURE_BLOCKED" ? 2 : 0;
        }

        var task = AgentPipelineState.TaskId(Value("task"));
        string Agent(string key) => Agents.Contains(Value(key), StringComparer.Ordinal)
            ? Value(key) : throw new ArgumentException($"Unknown --{key}");

        switch (verb)
        {
            case "init-task":
                Console.WriteLine(Initialize(task, Value("kind"), Agent("owner"), opts.GetValueOrDefault("title")?.Single()));
                return 0;
            case "claim":
            case "reserve-paths":
            case "release":
                state.SetClaim(task, Agent("agent"), verb, opts.GetValueOrDefault("paths") ?? []);
                return 0;
            case "discover":
                var limit = 12;
                if (opts.ContainsKey("limit") && (!int.TryParse(Value("limit"), out limit) || limit is < 1 or > 50))
                    throw new ArgumentException("Discovery limit must be between 1 and 50.");
                Console.WriteLine(Discover(task, Value("query"), limit));
                return 0;
            case "run":
                return RunCheck(task, Agent("agent"), Value("check"));
            case "ready":
            case "validate":
                var result = Validate(task, verb == "ready");
                Console.WriteLine(AgentPipelineState.ToJson(result));
                return result.Errors.Length == 0 ? 0 : 2;
            default: throw new ArgumentException("Unknown pipeline command");
        }
    }

    internal string Initialize(string task, string kind, string owner, string? title)
    {
        if (!Templates.TryGetValue(kind, out var names)) throw new ArgumentException("Unknown task kind");
        if (!Agents.Contains(owner, StringComparer.Ordinal)) throw new ArgumentException("Unknown task owner");
        var registry = AgentPipelineState.Read<Registry>(Path.Combine(root, "tasks/tasks.json"));
        title ??= registry.Tasks.FirstOrDefault(x => x.Id == task)?.Title
            ?? throw new ArgumentException("Unknown task: use --title for a local draft");
        var dest = state.TaskPath(task);
        state.Locked<object?>(_ =>
        {
            Directory.CreateDirectory(dest);
            var meta = AgentPipelineState.Safe(dest, "task.json");
            var previous = File.Exists(meta) ? state.ReadMeta(task) : null;
            if (previous is not null && (previous.Kind != kind || previous.Owner != owner))
                throw new InvalidOperationException("Existing task has a different kind or owner");
            foreach (var name in names)
            {
                var path = AgentPipelineState.Safe(dest, name);
                if (File.Exists(path)) continue;
                var body = File.ReadAllText(Path.Combine(root, "config/agent-pipeline/templates", name))
                    .Replace("{{TASK_ID}}", task).Replace("{{TASK_KIND}}", kind)
                    .Replace("{{TASK_TITLE}}", title).Replace("{{TASK_OWNER}}", owner);
                using var stream = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write));
                stream.Write(body);
            }
            if (previous is null)
                AgentPipelineState.Write(meta, new AgentPipelineState.Meta(task, kind, owner, DateTimeOffset.UtcNow));
            return null;
        }, persist: false);
        return Path.GetRelativePath(root, dest);
    }

    internal string Discover(string task, string query, int limit = 12)
    {
        _ = state.ReadMeta(task);
        if (limit is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(limit));
        if (string.IsNullOrWhiteSpace(query) || query.Length > 200)
            throw new ArgumentException("Search for a non-empty symbol or literal of at most 200 characters.");
        var result = LocalToolProcess.Run("git", ["grep", "-ilz", "-F", "-e", query, "--", "src", "tests", "tools", "business", "docs"], root);
        if (result.ExitCode is not (0 or 1)) throw new InvalidOperationException("Git discovery failed");
        var matches = result.Stdout.Split((char)0, StringSplitOptions.RemoveEmptyEntries);
        var evidence = new
        {
            query, matched = matches.Length, omitted = Math.Max(0, matches.Length - limit), paths = matches.Take(limit).ToArray(),
            recordedAt = DateTimeOffset.UtcNow, method = "literal git grep; semantic/MCP searches not verified"
        };
        AgentPipelineState.Write(AgentPipelineState.Safe(state.TaskPath(task), "discovery.json"), evidence);
        return AgentPipelineState.ToJson(evidence);
    }

    internal int RunCheck(string task, string agent, string check)
    {
        _ = state.ReadMeta(task);
        if (!state.IsClaimed(task, agent)) throw new InvalidOperationException("Claim the task before running a check");
        if (!Checks.TryGetValue(check, out var command)) throw new ArgumentException("Unknown check");
        var before = state.Snapshot(task);
        var started = DateTimeOffset.UtcNow;
        var stdout = "";
        var stderr = "";
        int exit;
        if (check == "docs-links") exit = DocsLinks();
        else
        {
            var process = LocalToolProcess.Run("bash", command, root, timeout: 900);
            (exit, stdout, stderr) = (process.ExitCode, process.Stdout, process.Stderr);
        }
        var stable = before == state.Snapshot(task);
        var path = AgentPipelineState.Safe(state.TaskPath(task), $"check-{check}.json");
        AgentPipelineState.Write(path, new Receipt(task, agent, check, command, started, DateTimeOffset.UtcNow,
            exit, AgentPipelineState.Hash(stdout), AgentPipelineState.Hash(stderr), before, stable));
        Console.Write(stdout);
        Console.Error.Write(stderr);
        Console.WriteLine($"Local check receipt: {Path.GetRelativePath(root, path)}");
        return exit != 0 || !stable ? 1 : 0;
    }

    internal Validation Validate(string task, bool readyOnly = false)
    {
        var meta = state.ReadMeta(task);
        var dest = state.TaskPath(task);
        var errors = new List<string>();
        string ReadFile(string name)
        {
            var path = AgentPipelineState.Safe(dest, name);
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }
        foreach (var name in Templates[meta.Kind])
        {
            var content = ReadFile(name);
            if (content.Length == 0 || content.Contains("[TODO]", StringComparison.Ordinal))
                errors.Add($"Spec missing or incomplete: {name}");
        }
        if (!File.Exists(AgentPipelineState.Safe(dest, "discovery.json"))) errors.Add("Run discover first");
        if (!Regex.IsMatch(ReadFile("reuse-decision.md"), @"^Decision:\s*(REUSE|EXTEND|GENERATE|NEW)\b", RegexOptions.Multiline))
            errors.Add("Record a reuse decision");
        if (!Regex.IsMatch(ReadFile("task-contract.md"), @"^Status:[ \t]*APPROVED[ \t]*\r?$", RegexOptions.Multiline))
            errors.Add("Record the approved contract before implementation");
        if (!state.IsClaimed(task, meta.Owner, requirePaths: true)) errors.Add("Claim the task and reserve files");
        if (readyOnly || errors.Count > 0)
            return new(errors.Count == 0 ? "READY_FOR_IMPLEMENTATION" : "BLOCKED", task, errors.ToArray());

        var required = meta.Kind switch
        {
            "backend" => new[] { "backend" }, "frontend" => ["studio"], "fullstack" => ["backend", "studio"],
            "devops" => ["devops"], _ => ["docs-links"]
        };
        var candidate = state.Snapshot(task);
        foreach (var check in required)
        {
            var path = AgentPipelineState.Safe(dest, $"check-{check}.json");
            var receipt = File.Exists(path) ? AgentPipelineState.Read<Receipt>(path) : null;
            if (receipt is null || receipt.Task != task || receipt.Agent != meta.Owner || receipt.Check != check ||
                !receipt.Command.SequenceEqual(Checks[check]) || receipt.ExitCode != 0 || !receipt.Stable ||
                receipt.Candidate != candidate)
                errors.Add($"Missing, failed or stale local check: {check}");
        }
        return new(errors.Count == 0 ? "LOCAL_CHECKS_PASS" : "BLOCKED", task, errors.ToArray());
    }

    private int DocsLinks()
    {
        var docs = Directory.EnumerateFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories)
            .Append(Path.Combine(root, "README.md"));
        var failed = false;
        foreach (var path in docs)
            foreach (Match match in Regex.Matches(File.ReadAllText(path), @"\]\(([^)\s]+)\)"))
            {
                var target = match.Groups[1].Value.Split('#')[0];
                if (target.Length == 0 || target.StartsWith('/') || Uri.IsWellFormedUriString(target, UriKind.Absolute)) continue;
                var destination = Path.Combine(Path.GetDirectoryName(path)!, Uri.UnescapeDataString(target));
                if (!File.Exists(destination) && !Directory.Exists(destination))
                {
                    failed = true;
                    Console.Error.WriteLine($"{Path.GetRelativePath(root, path)}: {target}");
                }
            }
        return failed ? 1 : 0;
    }

    private int Doctor()
    {
        var required = Checks.Values.Where(x => x.Length > 0).Select(x => x[0])
            .Concat(["AGENTS.md", "tasks/tasks.json", "docs/contracts/README.md", "config/agent-pipeline/tool-registry.json"]);
        var missing = required.Where(p => !File.Exists(Path.Combine(root, p))).Order().ToArray();
        Console.WriteLine(AgentPipelineState.ToJson(new
        {
            status = missing.Length == 0 ? "READY" : "BLOCKED", missing, checks = Checks.Keys.Order(), mode = "local-only"
        }));
        return missing.Length == 0 ? 0 : 2;
    }

    private static Dictionary<string, string[]> Parse(string[] args, string verb)
    {
        var switches = verb switch
        {
            "init-task" => new[] { "task", "kind", "title", "owner" }, "discover" => ["task", "query", "limit"],
            "triage" => ["spec", "mode", "skip"],
            "claim" or "release" => ["task", "agent"], "reserve-paths" => ["task", "agent", "paths"],
            "run" => ["task", "agent", "check"], "ready" or "validate" => ["task"],
            _ => throw new ArgumentException($"Unknown pipeline command: {verb}")
        };
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length;)
        {
            var token = args[i++];
            if (!token.StartsWith("--", StringComparison.Ordinal) || !switches.Contains(token[2..], StringComparer.Ordinal))
                throw new ArgumentException($"Unknown option: {token}");
            var key = token[2..];
            if (i >= args.Length || args[i].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Missing value for {token}");
            var start = i++;
            if (key == "paths")
                while (i < args.Length && !args[i].StartsWith("--", StringComparison.Ordinal)) i++;
            if (!result.TryAdd(key, args[start..i])) throw new ArgumentException($"Duplicate option: {token}");
        }
        return result;
    }
}
