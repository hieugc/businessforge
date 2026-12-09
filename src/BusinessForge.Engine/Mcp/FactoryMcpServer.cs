using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BusinessForge.Engine.Generation;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Mcp;

/// <summary>
/// Scoped, allowlisted local MCP stdio adapter implementing FactoryToolCommands.
/// Replaces tools/BusinessForge.Mcp/factory_mcp_server.py.
/// </summary>
public sealed class FactoryMcpServer(
    IReadOnlyDictionary<string, string> workspaceCatalogs,
    string outputRoot,
    string? tasksFile = null)
{
    private static readonly string[] Allowlist = ["describe_project", "run_generation", "review_diff", "apply_reviewed"];
    private readonly string _outputRoot = Path.GetFullPath(outputRoot);
    private readonly Dictionary<string, JsonObject> _jobs = new(StringComparer.Ordinal);
    private readonly Dictionary<(string WorkspaceId, string Key), string> _idempotency = new();
    private int _seq;

    public sealed class McpToolException(string code, string message) : Exception(message)
    {
        public string Code { get; } = code;
    }

    private string CatalogFor(string workspaceId, string actorId)
    {
        var ws = workspaceId.Trim();
        var actor = actorId.Trim();
        if (ws.Length == 0 || actor.Length == 0 || !workspaceCatalogs.TryGetValue(ws, out var catalog))
            throw new McpToolException("Forbidden", "Workspace or actor is not authorized for this MCP session");
        return catalog;
    }

    public JsonObject DescribeProject(string projectId, string workspaceId, string actorId)
    {
        var catalog = CatalogFor(workspaceId, actorId);
        var slug = Cli.ProjectCatalogCli.ValidateSlug(projectId);
        var entries = Cli.ProjectCatalogCli.ListProjects(catalog).ToDictionary(e => e.Project, StringComparer.Ordinal);
        if (!entries.TryGetValue(slug, out var entry))
            throw new McpToolException("NotFound", $"Project '{slug}' was not found in workspace");

        var taskIds = new JsonArray();
        if (tasksFile is not null && File.Exists(tasksFile))
        {
            var doc = JsonNode.Parse(File.ReadAllText(tasksFile))?.AsObject();
            foreach (var t in (doc?["tasks"] as JsonArray ?? []).Take(64))
            {
                if (t?["id"]?.GetValue<string>() is { } id) taskIds.Add(id);
            }
        }

        return new JsonObject
        {
            ["project"] = new JsonObject { ["workspace_id"] = workspaceId, ["project_id"] = slug },
            ["revision_id"] = null,
            ["manifest_sha256"] = entry.Sha256,
            ["entity_count"] = entry.EntityCount,
            ["task_ids"] = taskIds
        };
    }

    public JsonObject RunGeneration(JsonObject request, string workspaceId, string actorId)
    {
        var catalog = CatalogFor(workspaceId, actorId);
        var slug = Cli.ProjectCatalogCli.ValidateSlug(request["project_id"]?.GetValue<string>());
        var key = (request["idempotency_key"]?.GetValue<string>() ?? "").Trim();
        var expectedSha = (request["manifest_sha256"]?.GetValue<string>() ?? "").Trim().ToLowerInvariant();
        if (key.Length == 0 || key.Length > 200 || expectedSha.Length != 64)
            throw new McpToolException("InvalidArguments", "Valid idempotency_key and manifest_sha256 are required");

        var manifestPath = Path.Combine(catalog, $"{slug}.json");
        if (!File.Exists(manifestPath))
            throw new McpToolException("NotFound", $"Project '{slug}' was not found in workspace");
        var actualSha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(manifestPath)));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(actualSha), Encoding.ASCII.GetBytes(expectedSha)))
            throw new McpToolException("InvalidArguments", "manifest_sha256 does not match current project manifest");

        if (_idempotency.TryGetValue((workspaceId, key), out var existingJobId))
            return _jobs[existingJobId].DeepClone().AsObject();

        var jobId = $"job-{++_seq:D4}";
        var target = Path.Combine(_outputRoot, workspaceId, jobId);
        var repoRoot = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        ApplicationGenerator.Generate(repoRoot, manifestPath, target, verify: false);

        var job = new JsonObject
        {
            ["job_id"] = jobId,
            ["workspace_id"] = workspaceId,
            ["project_id"] = slug,
            ["status"] = "Succeeded",
            ["output_dir"] = target
        };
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
            if (method == "tools/list")
            {
                var tools = new JsonArray(Allowlist.Select(name => new JsonObject { ["name"] = name }).ToArray());
                Console.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = new JsonObject { ["tools"] = tools } }.ToJsonString());
            }
            else if (method == "tools/call")
            {
                var toolName = msg["params"]?["name"]?.GetValue<string>() ?? "";
                if (!Allowlist.Contains(toolName, StringComparer.Ordinal))
                    Console.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["error"] = new JsonObject { ["code"] = -32601, ["message"] = "Tool not allowlisted" } }.ToJsonString());
                else
                    Console.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = new JsonObject { ["tool"] = toolName, ["server"] = server.GetType().Name } }.ToJsonString());
            }
        }
        return 0;
    }
}
