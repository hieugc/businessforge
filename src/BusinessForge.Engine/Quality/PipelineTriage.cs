using System.Text.Json.Nodes;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Quality;

/// <summary>Read-only pipeline routing. Shape checks are not contract review or authorization.</summary>
internal static class PipelineTriage
{
    internal sealed record Review(string Id, string Path, int CheckedFiles, string[] Errors);
    internal sealed record SpecEntry(string Id, string Path, string DeclaredStatus);
    internal sealed record SpecIndex(int Total, int Omitted, SpecEntry[] Items);
    internal sealed record Result(string Status, TaskQueue Queue, Review? Spec, string Next,
        SpecIndex SpecReviews, PipelineGitStatus.Summary Git);

    internal static Result Read(string root, string? selectedSpec = null)
    {
        var registryPath = AgentPipelineState.Safe(root, "tasks", "tasks.json");
        var tasks = JsonNode.Parse(File.ReadAllText(registryPath))?["tasks"]?.AsArray()
            ?? throw new InvalidDataException("Missing task registry.");
        var queue = TaskQueue.Read(tasks, 5);
        var git = PipelineGitStatus.Read(root);
        var configPath = AgentPipelineState.Safe(root, "config", "agent-pipeline", "tool-registry.json");
        var drafts = File.Exists(configPath)
            ? JsonNode.Parse(File.ReadAllText(configPath))?["specReviews"]?.AsArray() ?? []
            : new JsonArray();
        var visible = drafts.Take(8).Select(draft => ReadSpecEntry(root, draft)).ToArray();
        var index = new SpecIndex(drafts.Count, drafts.Count - visible.Length, visible);
        Result Outcome(string status, Review? spec, string next) => new(status, queue, spec, next, index, git);
        if (selectedSpec is null && queue.Candidates.Length != 0)
            return Outcome("CHECK_TASK_APPROVAL", null,
                $"bash scripts/operations/task-status.sh show {AgentPipelineState.TaskId(queue.Candidates[0].Id)}");

        var selected = drafts.FirstOrDefault(draft => selectedSpec is null || draft?["id"]?.GetValue<string>() == selectedSpec);
        if (selected is null)
        {
            if (selectedSpec is not null) throw new ArgumentException("Unknown review spec. Use the configured spec ID.");
            if (git.Dirty == true || git.AheadOfCachedUpstream > 0)
                return Outcome("LOCAL_WORK_REVIEW", null, "Report local work separately; do not infer ownership or push.");
            return Outcome("NO_ACTIONABLE_TASK", null, "Report dependency blockers and Git visibility; do not reopen DONE tasks.");
        }

        var (id, path, _) = ReadSpecEntry(root, selected);
        var kind = selected["kind"]!.GetValue<string>();
        var directory = AgentPipelineState.Safe(root, path.Split('/'));
        var templateDir = AgentPipelineState.Safe(root, "config", "agent-pipeline", "templates");

        var errors = new List<string>();
        var files = AgentPipelineCli.RequiredTemplates(kind);
        foreach (var file in files)
        {
            var draft = ReadOutline(AgentPipelineState.Safe(directory, file));
            var template = ReadOutline(AgentPipelineState.Safe(templateDir, file));
            if (draft is null || template is null)
            {
                errors.Add($"{file}: missing or exceeds the outline check size limit");
                continue;
            }
            if (draft.HasPlaceholder || template.Headings.Length == 0 ||
                !template.Headings.Select(heading => heading.Replace("{{TASK_ID}}", id, StringComparison.Ordinal))
                    .SequenceEqual(draft.Headings))
                errors.Add($"{file}: missing required headings or contains an unfilled placeholder");
        }

        var review = new Review(id, path, files.Count, errors.ToArray());
        return errors.Count == 0
            ? Outcome("NEEDS_SPEC_REVIEW", review, "Read the named spec and verify one concrete issue against source; do not implement.")
            : Outcome("SPEC_STRUCTURE_BLOCKED", review, "Report the affected spec files; do not implement.");
    }

    private static SpecEntry ReadSpecEntry(string root, JsonNode? node)
    {
        var id = AgentPipelineState.TaskId(node!["id"]!.GetValue<string>());
        var path = node["directory"]!.GetValue<string>();
        if (!path.StartsWith("docs/", StringComparison.Ordinal))
            throw new InvalidDataException("A review bundle must live under docs.");
        var current = AgentPipelineState.Safe(root, path.Split('/'));
        var candidates = ReadSpecLines(AgentPipelineState.Safe(current, "task-contract.md")) ?? [];
        var marker = candidates.Select(line => line.TrimEnd())
            .FirstOrDefault(line => line is "Status: DRAFT" or "Status: APPROVED");
        return new(id, path, marker is null ? "UNDECLARED" : marker["Status: ".Length..]);
    }

    private sealed record Outline(string[] Headings, bool HasPlaceholder);
    private static Outline? ReadOutline(string path)
    {
        var lines = ReadSpecLines(path);
        if (lines is null) return null;
        return new(lines.Where(line => line.StartsWith("# ", StringComparison.Ordinal) ||
            line.StartsWith("## ", StringComparison.Ordinal)).Select(line => line.TrimEnd()).ToArray(),
            lines.Any(line => line.Contains("[TODO]", StringComparison.Ordinal) ||
                line.Contains("{{TASK_", StringComparison.Ordinal)));
    }
    private static string[]? ReadSpecLines(string path)
    {
        var file = new FileInfo(path);
        return !file.Exists || file.Length > 64 * 1024 ? null : File.ReadAllLines(path);
    }
}
