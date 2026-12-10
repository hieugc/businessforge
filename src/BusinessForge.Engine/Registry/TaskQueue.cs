using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Registry;

internal sealed record TaskQueueItem(string Id, string Status, string Title, string? Contract);
internal sealed record TaskQueue(int Total, int Open, int Blocked, int WaitingForDependencies,
    int DependencyReady, int More, TaskQueueItem[] Candidates)
{
    internal static TaskQueue Read(JsonArray tasks, int limit, IReadOnlySet<string>? skipped = null)
    {
        if (limit is < 1 or > 25) throw new ArgumentOutOfRangeException(nameof(limit));
        var entries = tasks.Select(value =>
        {
            var task = value?.AsObject() ?? throw new InvalidDataException("Invalid task entry.");
            var item = new TaskQueueItem(ReadRequired(task, "id"), ReadRequired(task, "status"), ReadRequired(task, "title"),
                task["implementation"]?["contract"]?.GetValue<string>());
            if (item.Status is not ("TODO" or "IN_PROGRESS" or "BLOCKED" or "DONE"))
                throw new InvalidDataException($"Invalid status for {item.Id}.");
            return (Item: item, Dependencies: task["depends_on"]?.AsArray());
        }).ToArray();
        var statuses = entries.ToDictionary(entry => entry.Item.Id, entry => entry.Item.Status, StringComparer.Ordinal);

        var open = entries.Where(entry => entry.Item.Status != "DONE").ToArray();
        var blocked = open.Count(entry => entry.Item.Status == "BLOCKED");
        var waiting = 0;
        var candidates = new List<TaskQueueItem>();
        foreach (var (item, dependencies) in open)
        {
            if (item.Status == "BLOCKED") continue;
            if (dependencies?.Any(dependency => dependency?.GetValue<string>() is not { } id ||
                !statuses.TryGetValue(id, out var state) || state != "DONE") == true)
            {
                waiting++;
                continue;
            }
            candidates.Add(item);
        }

        // Preserve registry order within each stage; this does not grant approval, ownership, or a claim.
        var remaining = candidates.Where(item => skipped?.Contains(item.Id) != true)
            .OrderBy(item => item.Status == "IN_PROGRESS" ? 0 : 1).ToArray();
        var visible = remaining.Take(limit).ToArray();
        return new(tasks.Count, open.Length, blocked, waiting, candidates.Count, remaining.Length - visible.Length, visible);
    }

    private static string ReadRequired(JsonObject task, string property) =>
        task[property]?.GetValue<string>() ?? throw new InvalidDataException($"Task is missing {property}.");
}
