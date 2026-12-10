using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Mcp;

internal sealed class ProjectIntelligenceService(string repoRoot, string? tasksFile)
{
    private const int MaxTextBytes = 32 * 1024;

    internal static string ValidateTokenId(string? value, string fieldName)
    {
        var trimmed = (value ?? "").Trim();
        if (trimmed.Length == 0 || trimmed.Length > 128 || trimmed.Contains("..", StringComparison.Ordinal) ||
            trimmed.Contains('/') || trimmed.Contains('\\') || trimmed.Contains('\0'))
        {
            throw new FactoryMcpServer.McpToolException("InvalidInput", $"Invalid {fieldName}.");
        }
        return trimmed;
    }

    internal List<JsonObject> LoadAllTasks()
    {
        if (tasksFile is null || !File.Exists(tasksFile)) return [];
        var root = JsonNode.Parse(File.ReadAllText(tasksFile))?.AsObject();
        var arr = root?["tasks"] as JsonArray ?? [];
        var list = new List<JsonObject>(arr.Count);
        foreach (var n in arr)
        {
            if (n is JsonObject obj) list.Add(obj);
        }
        return list;
    }

    internal JsonObject ListProjectTasks(string projectId, string? status, string? category, int? limit, string? cursor)
    {
        var pageSize = Math.Clamp(limit ?? 20, 1, 50);
        var offset = 0;
        if (!string.IsNullOrWhiteSpace(cursor) && (!int.TryParse(cursor, out offset) || offset < 0))
            throw new FactoryMcpServer.McpToolException("InvalidInput", "Invalid pagination cursor.");

        var tasks = LoadAllTasks().Where(t =>
        {
            var st = t["status"]?.GetValue<string>() ?? "";
            var ph = t["phase"]?.GetValue<string>() ?? "";
            var id = t["id"]?.GetValue<string>() ?? "";
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(st, status.Trim(), StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrWhiteSpace(category))
            {
                var cat = category.Trim();
                if (!ph.Equals(cat, StringComparison.OrdinalIgnoreCase) && !id.StartsWith(cat, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }).ToList();

        var slice = tasks.Skip(offset).Take(pageSize).Select(t => new JsonObject
        {
            ["id"] = t["id"]?.GetValue<string>() ?? "",
            ["title"] = t["title"]?.GetValue<string>() ?? "",
            ["description"] = t["notes"]?.GetValue<string>() ?? "",
            ["status"] = t["status"]?.GetValue<string>() ?? "",
            ["priority"] = t["phase"]?.GetValue<string>() ?? "",
            ["dependencies"] = t["depends_on"]?.DeepClone() ?? new JsonArray(),
            ["owner"] = t["remediation"]?["skills"]?.GetValue<string>() ?? t["phase"]?.GetValue<string>() ?? "engine",
            ["acceptance_criteria"] = t["acceptance"]?.GetValue<string>() ?? ""
        }).ToList();

        var items = new JsonArray();
        foreach (var item in slice) items.Add(item);
        var nextCursor = offset + slice.Count < tasks.Count ? (offset + slice.Count).ToString() : null;
        return new JsonObject
        {
            ["project_id"] = projectId,
            ["total_matching"] = tasks.Count,
            ["limit"] = pageSize,
            ["next_cursor"] = nextCursor,
            ["items"] = items
        };
    }

    internal JsonObject GetTask(string projectId, string taskId)
    {
        var id = ValidateTokenId(taskId, "taskId");
        var t = LoadAllTasks().FirstOrDefault(x => string.Equals(x["id"]?.GetValue<string>(), id, StringComparison.OrdinalIgnoreCase))
            ?? throw new FactoryMcpServer.McpToolException("TaskNotFound", $"Task '{id}' was not found.");

        return new JsonObject
        {
            ["project_id"] = projectId,
            ["id"] = t["id"]?.GetValue<string>() ?? "",
            ["title"] = t["title"]?.GetValue<string>() ?? "",
            ["status"] = t["status"]?.GetValue<string>() ?? "",
            ["phase"] = t["phase"]?.GetValue<string>() ?? "",
            ["business_requirements"] = t["remediation"]?["businessRequirements"]?.GetValue<string>() ?? t["acceptance"]?.GetValue<string>() ?? "",
            ["technical_requirements"] = t["notes"]?.GetValue<string>() ?? "",
            ["dependencies"] = t["depends_on"]?.DeepClone() ?? new JsonArray(),
            ["input_contracts"] = t["implementation"]?["contract"]?.GetValue<string>() ?? "",
            ["output_contracts"] = t["remediation"]?["interfaces"]?.GetValue<string>() ?? "",
            ["files_owned"] = t["remediation"]?["ownedPathsToReserve"]?.DeepClone() ?? new JsonArray(),
            ["required_tests"] = t["remediation"]?["testCases"]?.GetValue<string>() ?? "",
            ["acceptance_criteria"] = t["acceptance"]?.GetValue<string>() ?? "",
            ["verification_commands"] = t["remediation"]?["verificationCommands"]?.GetValue<string>() ?? ""
        };
    }

    internal JsonObject GetSpec(string projectId, string specId)
    {
        var id = ValidateTokenId(specId, "specId");
        var specDir = Path.GetFullPath(Path.Combine(repoRoot, "docs/specs", id));
        var specsRoot = Path.GetFullPath(Path.Combine(repoRoot, "docs/specs"));
        if (!specDir.StartsWith(specsRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new FactoryMcpServer.McpToolException("InvalidInput", "Invalid specification path.");

        var readme = Directory.Exists(specDir) ? Path.Combine(specDir, "README.md") : Path.Combine(specsRoot, $"{id}.md");
        if (!File.Exists(readme))
            throw new FactoryMcpServer.McpToolException("SpecNotFound", $"Specification '{id}' does not exist.");

        var bytes = File.ReadAllBytes(readme);
        var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var text = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, MaxTextBytes));
        var files = Directory.Exists(specDir)
            ? Directory.GetFiles(specDir, "*.md").Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToArray()
            : [Path.GetFileName(readme)];

        var fileArr = new JsonArray();
        foreach (var f in files) if (f is not null) fileArr.Add(f);

        return new JsonObject
        {
            ["project_id"] = projectId,
            ["spec_id"] = id,
            ["version"] = "1.0",
            ["content_sha256"] = sha,
            ["files"] = fileArr,
            ["truncated"] = bytes.Length > MaxTextBytes,
            ["summary_markdown"] = text
        };
    }

    internal JsonObject GetDependencies(string projectId, string? taskId)
    {
        var tasks = LoadAllTasks();
        var byId = tasks.Where(t => t["id"]?.GetValue<string>() is not null)
            .ToDictionary(t => t["id"]!.GetValue<string>(), t => t, StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(taskId))
        {
            var tid = ValidateTokenId(taskId, "taskId");
            if (!byId.TryGetValue(tid, out var node))
                throw new FactoryMcpServer.McpToolException("DependencyNotFound", $"Task '{tid}' was not found.");

            var parents = (node["depends_on"] as JsonArray ?? []).Select(d => d?.GetValue<string>() ?? "").Where(s => s.Length > 0).ToList();
            var children = tasks.Where(t => (t["depends_on"] as JsonArray ?? []).Any(d => string.Equals(d?.GetValue<string>(), tid, StringComparison.OrdinalIgnoreCase)))
                .Select(t => t["id"]!.GetValue<string>()).ToList();
            var blocking = parents.Where(p => !byId.TryGetValue(p, out var pt) || pt["status"]?.GetValue<string>() != "DONE").ToList();
            return new JsonObject
            {
                ["project_id"] = projectId,
                ["task_id"] = tid,
                ["status"] = node["status"]?.GetValue<string>() ?? "",
                ["parent_tasks"] = ToArray(parents),
                ["child_tasks"] = ToArray(children),
                ["blocking_tasks"] = ToArray(blocking),
                ["downstream_tasks"] = ToArray(children),
                ["has_cycle"] = HasCycle(byId)
            };
        }

        var edges = new JsonArray();
        foreach (var t in tasks.Take(200))
        {
            var id = t["id"]?.GetValue<string>() ?? "";
            foreach (var d in t["depends_on"] as JsonArray ?? [])
                edges.Add(new JsonObject { ["from"] = d?.GetValue<string>() ?? "", ["to"] = id });
        }
        return new JsonObject
        {
            ["project_id"] = projectId,
            ["node_count"] = byId.Count,
            ["edge_count"] = edges.Count,
            ["has_cycle"] = HasCycle(byId),
            ["edges"] = edges
        };
    }

    internal JsonObject GetContract(string projectId, string contractId)
    {
        var id = ValidateTokenId(contractId, "contractId");
        var contractsDir = Path.GetFullPath(Path.Combine(repoRoot, "docs/contracts"));
        var mdPath = Path.Combine(contractsDir, id.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || id.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? id : $"{id}.md");
        if (!File.Exists(mdPath))
            mdPath = Path.Combine(contractsDir, $"{id}.json");

        if (File.Exists(mdPath))
        {
            var bytes = File.ReadAllBytes(mdPath);
            var preview = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, MaxTextBytes));
            return new JsonObject
            {
                ["project_id"] = projectId,
                ["contract_id"] = id,
                ["kind"] = Path.GetExtension(mdPath).TrimStart('.'),
                ["source_path"] = Path.GetRelativePath(repoRoot, mdPath),
                ["content_sha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                ["content_preview"] = preview
            };
        }

        var srcRoot = Path.Combine(repoRoot, "src");
        if (Directory.Exists(srcRoot))
        {
            foreach (var file in Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(file);
                if (text.Contains($"interface {id}", StringComparison.Ordinal))
                {
                    var nsLine = text.Split('\n').FirstOrDefault(l => l.TrimStart().StartsWith("namespace ", StringComparison.Ordinal))?.Trim() ?? "";
                    var sigs = new JsonArray();
                    foreach (var line in text.Split('\n').Where(l => l.Contains('(') && l.TrimEnd().EndsWith(';')).Take(30))
                        sigs.Add(line.Trim());
                    return new JsonObject
                    {
                        ["project_id"] = projectId,
                        ["contract_id"] = id,
                        ["kind"] = "csharp-interface",
                        ["namespace"] = nsLine.Replace("namespace ", "").TrimEnd(';'),
                        ["source_path"] = Path.GetRelativePath(repoRoot, file),
                        ["method_signatures"] = sigs
                    };
                }
            }
        }
        throw new FactoryMcpServer.McpToolException("ContractNotFound", $"Contract '{id}' was not found.");
    }

    internal JsonObject GetArtifact(string projectId, string artifactId, bool includeContent)
    {
        var id = ValidateTokenId(artifactId, "artifactId");
        var artifactsRoot = Path.GetFullPath(Path.Combine(repoRoot, ".businessforge/generation-artifacts"));
        if (Directory.Exists(artifactsRoot))
        {
            foreach (var manifest in Directory.EnumerateFiles(artifactsRoot, "manifest.json", SearchOption.AllDirectories))
            {
                var doc = JsonNode.Parse(File.ReadAllText(manifest))?.AsObject();
                var dirName = Path.GetFileName(Path.GetDirectoryName(manifest) ?? "");
                if (string.Equals(dirName, id, StringComparison.OrdinalIgnoreCase) ||
                    (doc?["artifactId"]?.GetValue<string>()?.Equals(id, StringComparison.OrdinalIgnoreCase) ?? false))
                {
                    var bytes = File.ReadAllBytes(manifest);
                    if (includeContent && bytes.Length > MaxTextBytes)
                        throw new FactoryMcpServer.McpToolException("ContentTooLarge", "Artifact manifest exceeds 32 KB text limit.");
                    var obj = new JsonObject
                    {
                        ["project_id"] = projectId,
                        ["artifact_id"] = id,
                        ["artifact_type"] = "generation-manifest",
                        ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                        ["size_bytes"] = bytes.Length,
                        ["relative_path"] = Path.GetRelativePath(repoRoot, manifest),
                        ["status"] = "Available"
                    };
                    if (includeContent) obj["content"] = Encoding.UTF8.GetString(bytes);
                    return obj;
                }
            }
        }
        throw new FactoryMcpServer.McpToolException("ArtifactNotFound", $"Artifact '{id}' was not found.");
    }

    internal JsonObject GetProjectStatus(string projectId)
    {
        var tasks = LoadAllTasks();
        int todo = 0, inProgress = 0, blocked = 0, done = 0, pendingDeps = 0;
        var outstanding = new JsonArray();
        var doneSet = new HashSet<string>(
            tasks.Where(t => t["status"]?.GetValue<string>() == "DONE").Select(t => t["id"]?.GetValue<string>() ?? ""),
            StringComparer.OrdinalIgnoreCase);

        foreach (var t in tasks)
        {
            var st = t["status"]?.GetValue<string>() ?? "TODO";
            if (st == "DONE") done++;
            else if (st == "IN_PROGRESS") inProgress++;
            else if (st == "BLOCKED") blocked++;
            else todo++;

            if (st != "DONE")
            {
                outstanding.Add($"{t["id"]?.GetValue<string>()}: {t["acceptance"]?.GetValue<string>() ?? ""}");
                if ((t["depends_on"] as JsonArray ?? []).Any(d => !doneSet.Contains(d?.GetValue<string>() ?? "")))
                    pendingDeps++;
            }
        }

        return new JsonObject
        {
            ["project_id"] = projectId,
            ["total_tasks"] = tasks.Count,
            ["todo"] = todo,
            ["in_progress"] = inProgress,
            ["blocked"] = blocked,
            ["done"] = done,
            ["failed_tasks"] = 0,
            ["pending_dependencies"] = pendingDeps,
            ["generation_status"] = done == tasks.Count && tasks.Count > 0 ? "Ready" : "Active",
            ["outstanding_acceptance_criteria"] = outstanding
        };
    }

    private static JsonArray ToArray(IEnumerable<string> values)
    {
        var arr = new JsonArray();
        foreach (var v in values) arr.Add(v);
        return arr;
    }

    private static bool HasCycle(IReadOnlyDictionary<string, JsonObject> byId)
    {
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        bool Visit(string id)
        {
            if (state.TryGetValue(id, out var s)) return s == 1;
            state[id] = 1;
            if (byId.TryGetValue(id, out var node))
            {
                foreach (var d in node["depends_on"] as JsonArray ?? [])
                {
                    var dep = d?.GetValue<string>() ?? "";
                    if (dep.Length > 0 && Visit(dep)) return true;
                }
            }
            state[id] = 2;
            return false;
        }
        return byId.Keys.Any(Visit);
    }
}
