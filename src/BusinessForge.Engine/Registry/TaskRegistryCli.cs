using System.Text.Json;
using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Registry;

/// <summary>
/// Manages task statuses and dependency preconditions in tasks/tasks.json.
/// Replaces scripts/taskctl.py.
/// </summary>
public static class TaskRegistryCli
{
    private static readonly HashSet<string> ValidStatuses =
        new(["TODO", "IN_PROGRESS", "BLOCKED", "DONE"], StringComparer.Ordinal);

    public static Task<int> RunAsync(string[] args)
    {
        var root = FindRepositoryRoot(Directory.GetCurrentDirectory());
        var tasksPath = Path.Combine(root, "tasks", "tasks.json");
        var rootNode = JsonNode.Parse(File.ReadAllText(tasksPath))?.AsObject()
            ?? throw new InvalidDataException("Invalid tasks/tasks.json");
        var tasks = rootNode["tasks"]?.AsArray()
            ?? throw new InvalidDataException("Missing tasks array in tasks/tasks.json");

        if (args is ["summary"])
        {
            var counts = ValidStatuses.ToDictionary(s => s, _ => 0, StringComparer.Ordinal);
            foreach (var item in tasks)
            {
                var status = item?["status"]?.GetValue<string>() ?? "TODO";
                counts[status] = counts.GetValueOrDefault(status) + 1;
            }
            Console.WriteLine(
                $"Total: {tasks.Count} | TODO: {counts["TODO"]} | IN_PROGRESS: {counts["IN_PROGRESS"]} | BLOCKED: {counts["BLOCKED"]} | DONE: {counts["DONE"]}");
            return Task.FromResult(0);
        }

        if (args is ["list"])
        {
            foreach (var item in tasks)
            {
                if (item is null) continue;
                Console.WriteLine($"{item["id"]?.GetValue<string>(),-6} | {item["status"]?.GetValue<string>(),-11} | {item["title"]?.GetValue<string>()}");
            }
            return Task.FromResult(0);
        }

        if (args is ["queue"] or ["queue", "--limit", _])
        {
            var limit = 5;
            if (args.Length == 3 && (!int.TryParse(args[2], out limit) || limit is < 1 or > 25))
                throw new ArgumentException("Queue limit must be between 1 and 25.");
            Console.WriteLine(JsonSerializer.Serialize(TaskQueue.Read(tasks, limit), new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            return Task.FromResult(0);
        }

        if (args is ["show", var selectedId])
        {
            var selected = tasks.FirstOrDefault(task => task?["id"]?.GetValue<string>() == selectedId)
                ?? throw new ArgumentException($"Unknown task: {selectedId}");
            Console.WriteLine(selected.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return Task.FromResult(0);
        }

        if (args is ["set", var taskId, var newStatus])
        {
            if (!ValidStatuses.Contains(newStatus))
                throw new ArgumentException($"Invalid status: {newStatus}");

            var byId = tasks
                .Where(t => t?["id"]?.GetValue<string>() is not null)
                .ToDictionary(t => t!["id"]!.GetValue<string>(), t => t!, StringComparer.Ordinal);

            if (!byId.TryGetValue(taskId, out var target))
                throw new ArgumentException($"Unknown task: {taskId}");

            if (newStatus == "DONE" && target["depends_on"] is JsonArray deps)
            {
                var pending = deps
                    .Select(d => d?.GetValue<string>())
                    .Where(d => d is not null && byId.TryGetValue(d, out var dep) && dep["status"]?.GetValue<string>() != "DONE")
                    .ToList();
                if (pending.Count > 0)
                    throw new InvalidOperationException($"Cannot mark {taskId} DONE before dependencies: {string.Join(", ", pending)}");
            }

            target["status"] = newStatus;
            File.WriteAllText(tasksPath, rootNode.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Console.WriteLine($"{taskId} -> {newStatus}");
            return Task.FromResult(0);
        }

        throw new ArgumentException("Usage: taskctl <list|summary|queue [--limit N]|show <TASK_ID>|set <TASK_ID> <STATUS>>");
    }

    internal static string FindRepositoryRoot(string startDir)
    {
        var dir = new DirectoryInfo(Path.GetFullPath(startDir));
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BusinessForge.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate BusinessForge.slnx from working directory.");
    }
}
