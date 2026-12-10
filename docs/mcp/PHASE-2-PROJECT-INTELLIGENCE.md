# BusinessForge MCP — Phase 2: Project Intelligence

**Server**: `businessforge-mcp` v2.0.0 (`dotnet src/BusinessForge.Engine/bin/Release/net10.0/BusinessForge.Engine.dll mcp`)
**Protocol**: MCP JSON-RPC `2024-11-05` over `stdio`
**Mode**: Strictly Read-Only

## 1. Architecture & Domain Mappings

| Component | Path | Responsibility |
|---|---|---|
| Stdio Host & Auth Guard | [FactoryMcpServer.cs](../../src/BusinessForge.Engine/Mcp/FactoryMcpServer.cs) | `initialize`, `tools/list`, `tools/call`, workspace/project validation |
| JSON Schemas | [McpToolSchemas.cs](../../src/BusinessForge.Engine/Mcp/McpToolSchemas.cs) | Input schemas and agent guidance for all 8 read-only tools |
| Project Intelligence | [ProjectIntelligenceService.cs](../../src/BusinessForge.Engine/Mcp/ProjectIntelligenceService.cs) | Task registry, specs, DAG, contracts, artifacts, status queries |

## 2. Tool Inventory (8 Read-Only Tools)
1. **`describe_project`**: Project ID, name, workspace, manifest SHA-256, entity count, task count, task IDs, status. Preserves Phase 1 fields.
2. **`list_project_tasks`**: Paginated (`limit` 1..50, `cursor`), filterable (`status`, `category`) task summary list.
3. **`get_task`**: Full task definition, requirements, dependencies, owned files, tests, acceptance criteria, and verification commands.
4. **`get_spec`**: Specification metadata, file list, SHA-256 hash, and bounded (`<= 32 KB`) markdown summary from `docs/specs/<specId>/`.
5. **`get_dependencies`**: Full dependency DAG or task-specific subgraph (`parent_tasks`, `child_tasks`, `blocking_tasks`, `downstream_tasks`, `has_cycle`).
6. **`get_contract`**: Contract document (`docs/contracts/`) or C# interface signatures (`src/**/*.cs`) without inventing methods.
7. **`get_artifact`**: Artifact manifest metadata, SHA-256, size, relative path, and optional bounded (`<= 32 KB`) text preview under `.businessforge/generation-artifacts/`.
8. **`get_project_status`**: Real task counts (`total_tasks`, `todo`, `in_progress`, `blocked`, `done`), `pending_dependencies`, and `outstanding_acceptance_criteria`.

## 3. Security & Error Contracts
- Write/generation tools (`run_generation`, `review_diff`, `apply_reviewed`) are **not exposed** in `tools/list` and return JSON-RPC `-32601` if invoked.
- Path traversal (`..`, `/`, `\`, `\0`) and unauthorized workspaces are rejected before filesystem access.
- Consistent error codes: `ProjectNotFound`, `TaskNotFound`, `SpecNotFound`, `ContractNotFound`, `ArtifactNotFound`, `InvalidInput`, `AccessDenied`, `DependencyNotFound`, `ContentTooLarge`.

## 4. Token Efficiency
- Pagination (`limit` default 20, max 50 + `cursor`) avoids dumping all tasks when only a filtered subset is needed.
- `get_task` and `get_dependencies(taskId)` scope retrieval to a single task/subgraph.
- `get_spec` and `get_artifact` enforce a `32 KB` text cap and return SHA-256 digests.

## 5. Verification Results
- `FactoryMcpTransportTests` + `FactoryMcpPhase2Tests`: **6/6 PASS**.
- Full `BusinessForge.Engine.Tests` (Release): **81/81 PASS**.
- Live 10-call stdio JSON-RPC integration check (`initialize`, `tools/list`, and all 8 `tools/call` tools on `projectId = "crm"`): **10/10 PASS**.
