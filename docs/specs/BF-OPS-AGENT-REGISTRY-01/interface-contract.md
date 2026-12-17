# Interface and Function Contract — BF-OPS-AGENT-REGISTRY-01

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
|---|---|---|---|---|---|
| IF-01 | `OperationsEcosystemEndpoints` | `BusinessForge.ControlApi.Endpoints` | API | `src/BusinessForge.ControlApi/Endpoints/OperationsEcosystemEndpoints.cs:10-114` | EXISTING |
| IF-02 | `AgentEvaluationEndpoints` (`/api/evaluation/skills`) | `BusinessForge.ControlApi.Endpoints` | API | `src/BusinessForge.ControlApi/Endpoints/AgentEvaluationEndpoints.cs:163` | EXISTING |
| IF-03 | `OperationsEcosystemStore` | `BusinessForge.ControlApi.Persistence` | Persistence | `src/BusinessForge.ControlApi/Persistence/OperationsEcosystemStore.cs` | EXISTING (mở rộng) |
| IF-04 | `agentPlatformApi` (`operationsApi`, `agentWorkbenchApi`) | `studio/shared/api/agent-platform-api` | Studio Shared API | `src/BusinessForge.Studio/src/shared/api/agent-platform-api.ts` | EXISTING (mở rộng) |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
|---|---|---|---|---|---|---|
| FN-01 | `OperationsEcosystemStore` (`PROPOSED`) | `Task<IReadOnlyList<SecurityAuditEvent>> ListAuditEventsAsync(Guid workspaceId, AuditQuery query, CancellationToken ct)` | `OperationsEcosystemEndpoints` | `OperationsEcosystemStore` | Read-only | `CancellationToken` |
| FN-02 | `OperationsEcosystemStore` (`PROPOSED`) | `Task<AgentSkillRecord> UpsertSkillAsync(Guid workspaceId, UpsertSkillCommand cmd, Guid actorId, CancellationToken ct)` | `AgentSkillsEndpoints` (`PROPOSED`) | `OperationsEcosystemStore` | Ghi `agent_skills` + `security_audit_events` | `CancellationToken` |
| FN-03 | `OperationsEcosystemStore` (`PROPOSED`) | `Task<ToolInventoryRecord> UpsertToolAsync(Guid workspaceId, UpsertToolCommand cmd, Guid actorId, CancellationToken ct)` | `OperationsEcosystemEndpoints` | `OperationsEcosystemStore` | Ghi `tool_inventory` + `security_audit_events` | `CancellationToken` |
| FN-04 | `OperationsEcosystemStore` (`PROPOSED`) | `Task<ContractResult<MemoryEntryRecord>> UpsertMemoryEntryAsync(Guid workspaceId, UpsertMemoryCommand cmd, Guid actorId, CancellationToken ct)` | `OperationsEcosystemEndpoints` | `OperationsEcosystemStore` | Ghi `workspace_memory_entries` + `security_audit_events` | `CancellationToken` |

## Function call graph
```mermaid
flowchart TD
    UI_OPS["OperationsPanel / AgentWorkbench"] --> API_GW["agent-platform-api.ts"]
    API_GW --> EP_OPS["OperationsEcosystemEndpoints / AgentSkillsEndpoints"]
    EP_OPS --> AUTH["WorkspaceAccessor + PolicyClaims"]
    EP_OPS --> STORE["OperationsEcosystemStore"]
    STORE --> DB["MetadataDbContext (PostgreSQL)"]
```

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
|---|---|---:|---|
| API (`OperationsEcosystemEndpoints`) | `OperationsEcosystemStore` | YES | Cùng ControlApi vertical slice |
| Studio `features/operations` | `shared/api/agent-platform-api.ts` | YES | Typed API client |
| Studio `shared/ui` | `features/*` | NO | UI primitive độc lập |

## Compile and contract checks
- Compile command: `dotnet build BusinessForge.slnx --configuration Release --no-restore -nodeReuse:false`
- Contract test project: `tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj`
- DI registration: `src/BusinessForge.ControlApi/Composition/ControlApiRoutes.cs:15-21`
- Runtime wiring entry point: `ControlApiRoutes.MapControlApiRoutes`
- Negative test proving invalid behavior is rejected: Viewer gọi `POST /api/agent/skills` → `403`; stale `expectedVersion` trên `PUT /api/operations/memory-entries/{key}` → `409`.
