using System.Diagnostics;
using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Generation;

/// <summary>
/// Deterministic execution DAG, versioned adapter registry, and bounded process execution.
/// Replaces scripts/execution_graph.py.
/// </summary>
public static class ExecutionGraph
{
    public static List<JsonObject> TopologicalOrder(JsonArray steps)
    {
        var byId = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var node in steps)
        {
            if (node is not JsonObject step) continue;
            var stepId = step["id"]?.GetValue<string>();
            if (string.IsNullOrEmpty(stepId))
                throw new InvalidOperationException("Invalid execution step ID");
            if (!byId.TryAdd(stepId, step))
                throw new InvalidOperationException($"Duplicate step ID: {stepId}");
        }

        var indegree = byId.Keys.ToDictionary(k => k, _ => 0, StringComparer.Ordinal);
        var outgoing = byId.Keys.ToDictionary(k => k, _ => new List<string>(), StringComparer.Ordinal);

        foreach (var (stepId, step) in byId)
        {
            var deps = (step["dependsOn"] as JsonArray)?
                .Select(d => d?.GetValue<string>() ?? "")
                .ToList() ?? [];
            if (deps.Distinct(StringComparer.Ordinal).Count() != deps.Count)
                throw new InvalidOperationException($"Duplicate dependency in step: {stepId}");
            foreach (var dep in deps)
            {
                if (!byId.ContainsKey(dep))
                    throw new InvalidOperationException($"Missing dependency {dep} for step {stepId}");
                indegree[stepId]++;
                outgoing[dep].Add(stepId);
            }
        }

        var ready = new PriorityQueue<string, string>(StringComparer.Ordinal);
        foreach (var (stepId, count) in indegree)
        {
            if (count == 0) ready.Enqueue(stepId, stepId);
        }

        var ordered = new List<JsonObject>();
        while (ready.Count > 0)
        {
            var stepId = ready.Dequeue();
            ordered.Add(byId[stepId]);
            foreach (var dep in outgoing[stepId].OrderBy(s => s, StringComparer.Ordinal))
            {
                indegree[dep]--;
                if (indegree[dep] == 0)
                    ready.Enqueue(dep, dep);
            }
        }

        if (ordered.Count != byId.Count)
        {
            var cyclic = indegree.Where(kv => kv.Value > 0).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal);
            throw new InvalidOperationException("Execution graph contains a cycle: " + string.Join(", ", cyclic));
        }

        return ordered;
    }

    public static List<string> ValidateGenerationPlan(JsonObject plan)
    {
        var outputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (plan["outputs"] is JsonArray outArr)
        {
            foreach (var item in outArr)
            {
                var rel = item?["relativePath"]?.GetValue<string>();
                if (string.IsNullOrEmpty(rel) || rel.Contains('\\') || Path.IsPathRooted(rel))
                    throw new InvalidOperationException($"Unsafe output path: {rel}");
                var parts = rel.Split('/');
                if (parts.Any(p => p is "" or "." or ".."))
                    throw new InvalidOperationException($"Unsafe output path: {rel}");
                if (!outputs.TryAdd(rel, rel))
                    throw new InvalidOperationException($"Duplicate output path: {rel}");
            }
        }

        var ordered = TopologicalOrder(plan["steps"] as JsonArray ?? new JsonArray());
        foreach (var step in ordered)
        {
            if (step["outputRefs"] is not JsonArray refs) continue;
            foreach (var outRef in refs)
            {
                var r = outRef?.GetValue<string>();
                if (string.IsNullOrEmpty(r) || !outputs.ContainsKey(r))
                    throw new InvalidOperationException($"Step references undeclared output: {r}");
            }
        }
        return ordered.Select(s => s["id"]!.GetValue<string>()).ToList();
    }

    public static string SafeWorkspacePath(string root, string relative)
    {
        if (string.IsNullOrEmpty(relative) || relative.Contains('\\') || Path.IsPathRooted(relative))
            throw new InvalidOperationException("Unsafe output path");
        var parts = relative.Split('/');
        if (parts.Any(p => p is "" or "." or ".."))
            throw new InvalidOperationException("Unsafe output path");

        var rootFull = Path.GetFullPath(root);
        var current = rootFull;
        foreach (var part in parts)
        {
            current = Path.Combine(current, part);
            if (File.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Symlink in output path");
            if (Directory.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Symlink in output path");
        }
        if (!Path.GetFullPath(current).StartsWith(rootFull, StringComparison.Ordinal))
            throw new InvalidOperationException("Output path escapes workspace");
        return current;
    }
}

public sealed class AdapterRegistry
{
    private readonly Dictionary<(string Id, string Version), Func<AdapterContext, object?>> _adapters = new();

    public void Register(string adapterId, string version, Func<AdapterContext, object?> callback)
    {
        if (string.IsNullOrEmpty(adapterId) || string.IsNullOrEmpty(version) || callback is null)
            throw new InvalidOperationException("Adapter registration requires ID, version and callback");
        if (!_adapters.TryAdd((adapterId, version), callback))
            throw new InvalidOperationException($"Duplicate adapter registration: {adapterId}@{version}");
    }

    public Func<AdapterContext, object?> Resolve(string adapterId, string version) =>
        _adapters.TryGetValue((adapterId, version), out var cb)
            ? cb
            : throw new InvalidOperationException($"Unavailable adapter: {adapterId}@{version}");
}

public sealed record AdapterContext(
    string Workspace,
    JsonObject Plan,
    JsonObject Step,
    IReadOnlyList<string> DeclaredOutputs);

public sealed class GenerationOrchestrator(AdapterRegistry registry)
{
    public List<(string StepId, object? Result)> Execute(JsonObject plan, string workspace)
    {
        ExecutionGraph.ValidateGenerationPlan(plan);
        var ordered = ExecutionGraph.TopologicalOrder(plan["steps"] as JsonArray ?? new JsonArray());
        var callbacks = new List<Func<AdapterContext, object?>>(ordered.Count);

        foreach (var step in ordered)
        {
            if (step["implemented"]?.GetValue<bool>() != true)
                throw new InvalidOperationException($"Unimplemented generation step: {step["id"]}");
            callbacks.Add(registry.Resolve(
                step["adapterId"]!.GetValue<string>(),
                step["adapterVersion"]!.GetValue<string>()));
        }

        var root = Path.GetFullPath(workspace);
        var results = new List<(string, object?)>();
        for (var i = 0; i < ordered.Count; i++)
        {
            var step = ordered[i];
            var declared = (step["outputRefs"] as JsonArray)?
                .Select(o => o!.GetValue<string>())
                .ToArray() ?? [];
            var ctx = new AdapterContext(root, plan, step, declared);
            var result = callbacks[i](ctx);
            foreach (var rel in declared)
            {
                var path = ExecutionGraph.SafeWorkspacePath(root, rel);
                if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException($"Adapter did not produce declared output: {rel}");
            }
            results.Add((step["id"]!.GetValue<string>(), result));
        }
        return results;
    }
}

public sealed record BoundedProcessResult(int ExitCode, string Stdout, string Stderr);

public sealed class BoundedProcessRunner(int maxOutputBytes = 2_000_000)
{
    private static readonly HashSet<string> Allowlisted = new(["dotnet", "pnpm", "node", "git"], StringComparer.Ordinal);

    public BoundedProcessResult Run(string commandId, IReadOnlyList<string> arguments, string cwd, string workspace, int timeoutSeconds = 600)
    {
        if (!Allowlisted.Contains(commandId))
            throw new InvalidOperationException($"Command is not allowlisted: {commandId}");
        var root = Path.GetFullPath(workspace);
        var working = Path.GetFullPath(cwd);
        if (!working.StartsWith(root, StringComparison.Ordinal))
            throw new InvalidOperationException("Process working directory is outside workspace");
        foreach (var arg in arguments)
        {
            if (arg.Contains('\0'))
                throw new InvalidOperationException("Process arguments must not contain NUL");
        }

        var psi = new ProcessStartInfo(commandId)
        {
            WorkingDirectory = working,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var arg in arguments) psi.ArgumentList.Add(arg);

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {commandId}");
        var stdoutTask = proc.StandardOutput.ReadToEndAsync();
        var stderrTask = proc.StandardError.ReadToEndAsync();
        if (!proc.WaitForExit(timeoutSeconds * 1000))
        {
            proc.Kill(entireProcessTree: true);
            throw new TimeoutException($"Process {commandId} timed out after {timeoutSeconds}s");
        }
        var stdout = stdoutTask.GetAwaiter().GetResult();
        var stderr = stderrTask.GetAwaiter().GetResult();
        if (stdout.Length + stderr.Length > maxOutputBytes)
            throw new InvalidOperationException("Process output exceeded configured byte limit");
        return new BoundedProcessResult(proc.ExitCode, stdout, stderr);
    }
}
