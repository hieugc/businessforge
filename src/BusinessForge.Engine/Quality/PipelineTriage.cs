using System.Text.Json.Nodes;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Quality;

/// <summary>Read-only routing. Candidate discovery neither grants ownership nor approves an implementation.</summary>
internal static class PipelineTriage
{
    internal sealed record Review(string Id, string Path, int CheckedFiles, string[] Errors);
    internal sealed record SpecEntry(string Id, string Path, string DeclaredStatus, string? Kind = null);
    internal sealed record SpecIndex(int Total, int Omitted, SpecEntry[] Items);
    internal sealed record Result(string Status, TaskQueue Queue, Review? Spec, string Next,
        SpecIndex SpecReviews, PipelineGitStatus.Summary Git);

    internal static Result Read(string root, string? selectedSpec = null, bool auto = false, string[]? skip = null)
    {
        var registryPath = AgentPipelineState.Safe(root, "tasks", "tasks.json");
        var tasks = JsonNode.Parse(File.ReadAllText(registryPath))?["tasks"]?.AsArray()
            ?? throw new InvalidDataException("Missing task registry.");
        var skipped = (skip ?? []).Select(AgentPipelineState.TaskId).ToHashSet(StringComparer.Ordinal);
        var queue = TaskQueue.Read(tasks, 5, skipped);
        var git = PipelineGitStatus.Read(root);
        var entries = ReadSpecs(root, auto);
        var visible = entries.Take(8).ToArray();
        var index = new SpecIndex(entries.Length, entries.Length - visible.Length, visible);
        Result Outcome(string status, Review? spec, string next) => new(status, queue, spec, next, index, git);
        if (selectedSpec is null && queue.Candidates.Length != 0)
            return Outcome(auto ? "AUTO_TASK" : "CHECK_TASK_APPROVAL", null,
                $"bash scripts/operations/task-status.sh show {AgentPipelineState.TaskId(queue.Candidates[0].Id)}");

        // A registered task's dependency/terminal status cannot be bypassed by opening its spec.
        var taskIds = tasks.Select(task => task!["id"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        var selected = selectedSpec is not null
            ? entries.FirstOrDefault(entry => entry.Id == selectedSpec)
            : entries.FirstOrDefault(entry => !skipped.Contains(entry.Id) &&
                (auto ? !taskIds.Contains(entry.Id) && IsUnfinished(entry) : IsUnfinished(entry) || entry.DeclaredStatus == "UNDECLARED"));
        if (selected is null)
        {
            if (selectedSpec is not null) throw new ArgumentException("Unknown review spec. Use the configured spec ID.");
            if (git.Dirty == true || git.AheadOfCachedUpstream > 0)
                return Outcome("LOCAL_WORK_REVIEW", null, "Report local work separately; do not infer ownership or push.");
            return Outcome("NO_ACTIONABLE_TASK", null, "Report dependency blockers and Git visibility; do not reopen DONE tasks.");
        }

        if (selected.Kind is null)
            return Outcome("AUTO_SPEC", new Review(selected.Id, selected.Path, 0, []),
                "Inspect this unfinished bundle. Confirm the kind, bounded scope and acceptance criteria before starting a local run.");

        var review = ValidateSpec(root, selected, selected.Kind);
        if (auto)
            return Outcome("AUTO_SPEC", review, review.Errors.Length == 0
                ? "Check the owning source and standing local scope; for eligible work drive ready through focused checks and handoff."
                : "Prepare the missing spec evidence without editing runtime; if blocked, report it and rescan with --skip.");
        return review.Errors.Length == 0
            ? Outcome("NEEDS_SPEC_REVIEW", review, "Read the named spec and verify one concrete issue against source; do not implement.")
            : Outcome("SPEC_STRUCTURE_BLOCKED", review, "Report the affected spec files; do not implement.");
    }

    private static bool IsUnfinished(SpecEntry entry) =>
        entry.DeclaredStatus is "DRAFT" or "APPROVED" or "PARTIAL" or "TODO" or "IN_PROGRESS";

    private static SpecEntry[] ReadSpecs(string root, bool auto)
    {
        var configPath = AgentPipelineState.Safe(root, "config", "agent-pipeline", "tool-registry.json");
        var configured = File.Exists(configPath)
            ? JsonNode.Parse(File.ReadAllText(configPath))?["specReviews"]?.AsArray() ?? [] : [];
        var entries = configured.Select(node =>
        {
            var id = AgentPipelineState.TaskId(node!["id"]!.GetValue<string>());
            var path = node["directory"]!.GetValue<string>();
            if (!path.StartsWith("docs/", StringComparison.Ordinal))
                throw new InvalidDataException("A review bundle must live under docs.");
            return ReadSpecEntry(root, id, path, node["kind"]!.GetValue<string>());
        }).ToList();
        var specRoot = AgentPipelineState.Safe(root, "docs", "specs");
        if (!auto || !Directory.Exists(specRoot)) return entries.ToArray();

        var known = entries.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var directory in Directory.EnumerateDirectories(specRoot).Order(StringComparer.Ordinal))
        {
            // No recursion, linked bundles, or arbitrary Markdown are considered by the auto selector.
            if (new DirectoryInfo(directory).LinkTarget is not null) continue;
            var id = Path.GetFileName(directory);
            if (!File.Exists(Path.Combine(directory, "task-contract.md")) || !known.Add(id)) continue;
            entries.Add(ReadSpecEntry(root, AgentPipelineState.TaskId(id), $"docs/specs/{id}", null));
        }

        return entries.ToArray();
    }

    private static Review ValidateSpec(string root, SpecEntry selected, string kind)
    {
        var directory = AgentPipelineState.Safe(root, selected.Path.Split('/'));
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
                !template.Headings.Select(heading => heading.Replace("{{TASK_ID}}", selected.Id, StringComparison.Ordinal))
                    .SequenceEqual(draft.Headings))
                errors.Add($"{file}: missing required headings or contains an unfilled placeholder");
        }
        return new Review(selected.Id, selected.Path, files.Count, errors.ToArray());
    }

    private static SpecEntry ReadSpecEntry(string root, string id, string path, string? kind)
    {
        var current = AgentPipelineState.Safe(root, path.Split('/'));
        var candidates = ReadSpecLines(AgentPipelineState.Safe(current, "task-contract.md")) ?? [];
        var status = candidates.Select(line => line.TrimEnd()).FirstOrDefault(line =>
            line is "Status: DRAFT" or "Status: APPROVED" or "Status: DONE" or "Status: BLOCKED"
                or "Status: TODO" or "Status: IN_PROGRESS" or "Status: PARTIAL");
        return new(id, path, status is null ? "UNDECLARED" : status["Status: ".Length..], kind);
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
