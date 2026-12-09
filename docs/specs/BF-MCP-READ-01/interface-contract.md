# Interface and Function Contract — BF-MCP-READ-01

## Boundary declaration
| ID | Type/interface | Owner | Status |
|---|---|---|---|
| MCP-I01 | `McpSessionContext(Guid WorkspaceId, Guid ActorId, string Role)` | tools/BusinessForge.Mcp | Existing; populate only after live authorizer |
| MCP-I02 | `McpProjectDescriptor(string ProjectId, Guid WorkspaceId, Guid? RevisionId, string ManifestSha256, int EntityCount, IReadOnlyList<string> TaskIds)` | tools/BusinessForge.Mcp | Existing; DTO wire serialized with fixed camelCase |
| MCP-I03 | `IFactoryProjectDescriber`, `IMcpWorkspaceAccess`, `McpLaunchScope(Guid WorkspaceId, Guid ActorId)` | tools/BusinessForge.Mcp ReadOnly | Proposed |

## Method inventory
| ID | Signature | Caller | Implementation and behavior |
|---|---|---|---|
| MCP-F01 | `Task<McpSessionContext?> ResolveAsync(McpLaunchScope launch, CancellationToken ct)` | Handshake/tool boundary | IMcpWorkspaceAccess verifies active user and exact membership role from server store; input tool args never supply scope |
| MCP-F02 | `Task<ContractResult<McpProjectDescriptor>> DescribeAsync(string projectId, McpSessionContext context, CancellationToken ct)` | Registered describe tool | IFactoryProjectDescriber uses the extracted `FactoryTools.DescribeProjectAsync` logic; scoped snapshot and no writes |
| MCP-F03 | `Task<CallToolResult> DescribeProjectAsync(string projectId, CancellationToken ct)` | SDK registration | Proposed adapter; validates input and current scope, maps success and known errors |

## Function call graph
SDK CallTool → MCP-F03 → validate shape → MCP-F01 → MCP-F02 → ProjectRegistry/ProjectRevisionStore → contract mapper → structuredContent + compatible text. DI process singleton launch binding; scoped/disposed revision read; no user-supplied lifetimes.

## Dependency rules
Reject unknown fields (including workspaceId/actorId/role/path), even if the SDK binder would silently discard them. If SDK schema generation omits strictness, enforce it before handler invocation and emit the same strict schema. No hidden trust in MCP annotations: `readOnlyHint: true` is advisory, actual tool wiring has no write dependency.

## Compile and contract checks
Compile typed wire contract first, snapshot published schemas and boot in disposable fixtures. Never deserialize placeholder tool/server as a descriptor.
