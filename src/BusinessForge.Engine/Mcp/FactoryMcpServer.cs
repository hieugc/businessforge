using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using BusinessForge.Engine.Generation;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Mcp;

/// <summary>
/// Scoped, allowlisted local MCP stdio adapter implementing Phase 2 read-only Project Intelligence tools.
/// </summary>
public sealed class FactoryMcpServer(
    IReadOnlyDictionary<string, string> workspaceCatalogs,
    string outputRoot,
    string? tasksFile = null)
{
    private static readonly HashSet<string> Phase2ReadTools = new(StringComparer.Ordinal)
    {
        "describe_project", "list_project_tasks", "get_task", "get_spec",
        "get_dependencies", "get_contract", "get_artifact", "get_project_status"
    };

    private readonly string _outputRoot = Path.GetFullPath(outputRoot);
    private readonly string _repoRoot = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
    private readonly Dictionary<string, JsonObject> _jobs = new(StringComparer.Ordinal);
    private readonly Dictionary<(string WorkspaceId, string Key), string> _idempotency = new();
    private int _seq;

    public sealed class McpToolException(string code, string message) : Exception(message)
    {
        public string Code { get; } = code;
    }

    private ProjectIntelligenceService Intelligence() => new(_repoRoot, tasksFile);

    private string RequireProject(string projectId, string workspaceId, string actorId)
    {
        var ws = workspaceId.Trim();
        var actor = actorId.Trim();
        if (ws.Length == 0 || actor.Length == 0 || !workspaceCatalogs.TryGetValue(ws, out var catalog))
            throw new McpToolException("AccessDenied", "Workspace or actor is not authorized for this MCP session");

        var slug = Cli.ProjectCatalogCli.ValidateSlug(projectId);
        var entries = Cli.ProjectCatalogCli.ListProjects(catalog).ToDictionary(e => e.Project, StringComparer.Ordinal);
        if (!entries.ContainsKey(slug))
            throw new McpToolException("ProjectNotFound", $"Project '{slug}' was not found in workspace");
        return slug;
    }

    public JsonObject DescribeProject(string projectId, string workspaceId, string actorId)
    {
        var slug = RequireProject(projectId, workspaceId, actorId);
        var catalog = workspaceCatalogs[workspaceId.Trim()];
        var entry = Cli.ProjectCatalogCli.ListProjects(catalog).First(e => e.Project == slug);

        var allTasks = Intelligence().LoadAllTasks();
        var taskIds = new JsonArray();
        foreach (var t in allTasks)
        {
            if (t["id"]?.GetValue<string>() is { } id) taskIds.Add(id);
        }

        return new JsonObject
        {
            ["project"] = new JsonObject { ["workspace_id"] = workspaceId, ["project_id"] = slug },
            ["project_name"] = slug,
            ["revision_id"] = null,
            ["manifest_sha256"] = entry.Sha256,
            ["entity_count"] = entry.EntityCount,
            ["task_count"] = taskIds.Count,
            ["task_ids"] = taskIds,
            ["project_status"] = allTasks.All(t => t["status"]?.GetValue<string>() == "DONE") && allTasks.Count > 0 ? "Ready" : "Active"
        };
    }

    public JsonObject ListProjectTasks(string projectId, string workspaceId, string actorId, string? status = null, string? category = null, int? limit = null, string? cursor = null)
        => Intelligence().ListProjectTasks(RequireProject(projectId, workspaceId, actorId), status, category, limit, cursor);

    public JsonObject GetTask(string projectId, string taskId, string workspaceId, string actorId)
        => Intelligence().GetTask(RequireProject(projectId, workspaceId, actorId), taskId);

    public JsonObject GetSpec(string projectId, string specId, string workspaceId, string actorId)
        => Intelligence().GetSpec(RequireProject(projectId, workspaceId, actorId), specId);

    public JsonObject GetDependencies(string projectId, string? taskId, string workspaceId, string actorId)
        => Intelligence().GetDependencies(RequireProject(projectId, workspaceId, actorId), taskId);

    public JsonObject GetContract(string projectId, string contractId, string workspaceId, string actorId)
        => Intelligence().GetContract(RequireProject(projectId, workspaceId, actorId), contractId);

    public JsonObject GetArtifact(string projectId, string artifactId, string workspaceId, string actorId, bool includeContent = false)
        => Intelligence().GetArtifact(RequireProject(projectId, workspaceId, actorId), artifactId, includeContent);

    public JsonObject GetProjectStatus(string projectId, string workspaceId, string actorId)
        => Intelligence().GetProjectStatus(RequireProject(projectId, workspaceId, actorId));

    public JsonObject RunGeneration(JsonObject request, string workspaceId, string actorId)
    {
        var slug = RequireProject(request["project_id"]?.GetValue<string>() ?? "", workspaceId, actorId);
        var catalog = workspaceCatalogs[workspaceId.Trim()];
        var key = (request["idempotency_key"]?.GetValue<string>() ?? "").Trim();
        var expectedSha = (request["manifest_sha256"]?.GetValue<string>() ?? "").Trim().ToLowerInvariant();
        if (key.Length == 0 || key.Length > 200 || expectedSha.Length != 64)
            throw new McpToolException("InvalidInput", "Valid idempotency_key and manifest_sha256 are required");

        var manifestPath = Path.Combine(catalog, $"{slug}.json");
        var actualSha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(manifestPath)));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(actualSha), Encoding.ASCII.GetBytes(expectedSha)))
            throw new McpToolException("InvalidInput", "manifest_sha256 does not match current project manifest");

        if (_idempotency.TryGetValue((workspaceId, key), out var existingJobId))
            return _jobs[existingJobId].DeepClone().AsObject();

        var jobId = $"job-{++_seq:D4}";
        var target = Path.Combine(_outputRoot, workspaceId, jobId);
        ApplicationGenerator.Generate(_repoRoot, manifestPath, target, verify: false);
        var job = new JsonObject { ["job_id"] = jobId, ["workspace_id"] = workspaceId, ["project_id"] = slug, ["status"] = "Succeeded", ["output_dir"] = target };
        _jobs[jobId] = job;
        _idempotency[(workspaceId, key)] = jobId;
        return job.DeepClone().AsObject();
    }

    public static int RunStdio(string[] args)
    {
        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        var server = new FactoryMcpServer(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["default"] = Path.Combine(root, "business/projects") },
            Path.Combine(root, ".businessforge", "mcp-output"),
            Path.Combine(root, "tasks/tasks.json"));

        string? line;
        while ((line = Console.In.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var msg = JsonNode.Parse(line)!.AsObject();
            var id = msg["id"]?.DeepClone();
            var method = msg["method"]?.GetValue<string>() ?? "";
            if (id is null) continue;

            if (method == "initialize")
            {
                var init = new JsonObject
                {
                    ["protocolVersion"] = "2024-11-05",
                    ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                    ["serverInfo"] = new JsonObject { ["name"] = "businessforge-mcp", ["version"] = "2.0.0" }
                };
                Console.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = init }.ToJsonString());
            }
            else if (method == "tools/list")
            {
                Console.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = new JsonObject { ["tools"] = McpToolSchemas.BuildPhase2Tools() } }.ToJsonString());
            }
            else if (method == "tools/call")
            {
                var toolName = msg["params"]?["name"]?.GetValue<string>() ?? "";
                if (!Phase2ReadTools.Contains(toolName))
                {
                    Console.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["error"] = new JsonObject { ["code"] = -32601, ["message"] = "Tool is not available in read-only Phase 2" } }.ToJsonString());
                    continue;
                }
                try
                {
                    var a = msg["params"]?["arguments"]?.AsObject() ?? new JsonObject();
                    var projectId = a["projectId"]?.GetValue<string>() ?? "";
                    var workspaceId = a["workspaceId"]?.GetValue<string>() ?? "default";
                    var actorId = a["actorId"]?.GetValue<string>() ?? "mcp-local";
                    var payload = toolName switch
                    {
                        "describe_project" => server.DescribeProject(projectId, workspaceId, actorId),
                        "list_project_tasks" => server.ListProjectTasks(projectId, workspaceId, actorId, a["status"]?.GetValue<string>(), a["category"]?.GetValue<string>(), a["limit"]?.GetValue<int>(), a["cursor"]?.GetValue<string>()),
                        "get_task" => server.GetTask(projectId, a["taskId"]?.GetValue<string>() ?? "", workspaceId, actorId),
                        "get_spec" => server.GetSpec(projectId, a["specId"]?.GetValue<string>() ?? "", workspaceId, actorId),
                        "get_dependencies" => server.GetDependencies(projectId, a["taskId"]?.GetValue<string>(), workspaceId, actorId),
                        "get_contract" => server.GetContract(projectId, a["contractId"]?.GetValue<string>() ?? "", workspaceId, actorId),
                        "get_artifact" => server.GetArtifact(projectId, a["artifactId"]?.GetValue<string>() ?? "", workspaceId, actorId, a["includeContent"]?.GetValue<bool>() ?? false),
                        "get_project_status" => server.GetProjectStatus(projectId, workspaceId, actorId),
                        _ => throw new McpToolException("InvalidInput", "Unknown tool")
                    };
                    var result = new JsonObject
                    {
                        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = payload.ToJsonString() }),
                        ["structuredContent"] = payload
                    };
                    Console.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result }.ToJsonString());
                }
                catch (Exception ex) when (ex is McpToolException or InvalidOperationException or ArgumentException)
                {
                    var errCode = ex is McpToolException m ? m.Code : "InvalidInput";
                    var result = new JsonObject { ["isError"] = true, ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = $"{errCode}: {ex.Message}" }) };
                    Console.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result }.ToJsonString());
                }
            }
            else
            {
                Console.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["error"] = new JsonObject { ["code"] = -32601, ["message"] = $"Method not found: {method}" } }.ToJsonString());
            }
        }
        return 0;
    }
}
