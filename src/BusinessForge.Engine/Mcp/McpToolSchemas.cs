using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Mcp;

internal static class McpToolSchemas
{
    internal static JsonArray BuildPhase2Tools() =>
    [
        Tool("describe_project",
            "Read-only project summary (ID, name, manifest SHA-256, entity count, task IDs, status). Use first to orient on a project without loading the full manifest.",
            ["projectId"],
            new JsonObject
            {
                ["projectId"] = Str("Project slug (e.g. 'crm')."),
                ["workspaceId"] = Str("Workspace ID (default: 'default')."),
                ["actorId"] = Str("Caller actor ID.")
            }),
        Tool("list_project_tasks",
            "Paginated, filterable task list for a project. Use instead of loading tasks/tasks.json when browsing or filtering by status/category.",
            ["projectId"],
            new JsonObject
            {
                ["projectId"] = Str("Project slug."),
                ["status"] = Str("Optional filter: TODO, IN_PROGRESS, BLOCKED, DONE."),
                ["category"] = Str("Optional phase or prefix filter (e.g. P0, P1, BE, FE)."),
                ["limit"] = Int("Page size (1..50, default 20)."),
                ["cursor"] = Str("Opaque pagination cursor returned by previous call."),
                ["workspaceId"] = Str("Workspace ID."),
                ["actorId"] = Str("Caller actor ID.")
            }),
        Tool("get_task",
            "Fetch full definition, requirements, dependencies, owned files, tests, acceptance criteria, and verification commands for a single taskId.",
            ["projectId", "taskId"],
            new JsonObject
            {
                ["projectId"] = Str("Project slug."),
                ["taskId"] = Str("Exact task ID (e.g. 'B-03' or 'BF-AGENT-WORKBENCH-01')."),
                ["workspaceId"] = Str("Workspace ID."),
                ["actorId"] = Str("Caller actor ID.")
            }),
        Tool("get_spec",
            "Read-only specification metadata, SHA-256 hash, sections, and acceptance criteria for an existing specId under docs/specs/.",
            ["projectId", "specId"],
            new JsonObject
            {
                ["projectId"] = Str("Project slug."),
                ["specId"] = Str("Specification ID (e.g. 'BF-FACTORY-CRM' or 'BF-APPLICATION-FACTORY-01')."),
                ["workspaceId"] = Str("Workspace ID."),
                ["actorId"] = Str("Caller actor ID.")
            }),
        Tool("get_dependencies",
            "Inspect the project task dependency DAG, parent/child edges, blocking/downstream tasks, and cycle detection. Pass taskId for a compact subgraph.",
            ["projectId"],
            new JsonObject
            {
                ["projectId"] = Str("Project slug."),
                ["taskId"] = Str("Optional task ID to scope to its direct/transitive subgraph."),
                ["workspaceId"] = Str("Workspace ID."),
                ["actorId"] = Str("Caller actor ID.")
            }),
        Tool("get_contract",
            "Retrieve exact interface/API contract signatures, DTOs, file paths, and related tests from docs/contracts/ or C# interfaces in src/.",
            ["projectId", "contractId"],
            new JsonObject
            {
                ["projectId"] = Str("Project slug."),
                ["contractId"] = Str("Contract file stem (e.g. 'crm-lead-crud') or C# interface name (e.g. 'ILlmProviderClient')."),
                ["workspaceId"] = Str("Workspace ID."),
                ["actorId"] = Str("Caller actor ID.")
            }),
        Tool("get_artifact",
            "Retrieve metadata and optional bounded text content for a verified build/generation artifact under .businessforge/generation-artifacts/.",
            ["projectId", "artifactId"],
            new JsonObject
            {
                ["projectId"] = Str("Project slug."),
                ["artifactId"] = Str("Artifact or run GUID/ID."),
                ["includeContent"] = Bool("Set true to include bounded UTF-8 text preview (max 32 KB)."),
                ["workspaceId"] = Str("Workspace ID."),
                ["actorId"] = Str("Caller actor ID.")
            }),
        Tool("get_project_status",
            "Compact project health and task counts (total, TODO, IN_PROGRESS, BLOCKED, DONE, pending dependencies, latest artifact, outstanding AC).",
            ["projectId"],
            new JsonObject
            {
                ["projectId"] = Str("Project slug."),
                ["workspaceId"] = Str("Workspace ID."),
                ["actorId"] = Str("Caller actor ID.")
            })
    ];

    private static JsonObject Tool(string name, string description, string[] required, JsonObject props)
    {
        var req = new JsonArray();
        foreach (var r in required) req.Add(r);
        return new JsonObject
        {
            ["name"] = name,
            ["description"] = description,
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["required"] = req,
                ["properties"] = props
            }
        };
    }

    private static JsonObject Str(string desc) => new() { ["type"] = "string", ["description"] = desc };
    private static JsonObject Int(string desc) => new() { ["type"] = "integer", ["description"] = desc };
    private static JsonObject Bool(string desc) => new() { ["type"] = "boolean", ["description"] = desc };
}
