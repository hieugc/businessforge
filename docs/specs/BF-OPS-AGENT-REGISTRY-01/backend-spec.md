# Backend Technical Specification — BF-OPS-AGENT-REGISTRY-01

## 1. Runtime and architecture context
- Target .NET project(s): `BusinessForge.ControlApi`
- Layer ownership: API (`Endpoints`), Persistence (`OperationsEcosystemStore` + EF Core models)
- Existing vertical slice to reuse: `OperationsEcosystemEndpoints.cs:10-114`, `AgentEvaluationEndpoints.cs:163`
- Existing package/generator/template: EF Core + Npgsql, Minimal APIs, `ProblemDetails`
- Architecture profile and version: BusinessForge ControlApi (.NET 10)
- Business IR / manifest revision SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`

## 2. API contract
| Operation ID | Method | Route | Actor/capability | Request schema | Response schema | Error responses |
|---|---|---|---|---|---|---|
| `Ops.AuditEvents.List` (`PROPOSED`) | `GET` | `/api/operations/audit-events` | `RequireViewer` (hoặc `RequireAdmin`) | Query `actor?`, `action?`, `fromUtc?`, `toUtc?`, `limit?`, `cursor?` | `{ items: SecurityAuditEvent[], nextCursor? }` (`200`) | `400`, `401`, `403` |
| `Agent.Skills.List` (`PROPOSED`) | `GET` | `/api/agent/skills` | `RequireViewer` | None | `AgentSkillSummary[]` (`200`) | `401`, `403` |
| `Agent.Skills.Create` (`PROPOSED`) | `POST` | `/api/agent/skills` | `RequireEditor` | `{ skillKey, name, version, description, category, enabled }` | `AgentSkillSummary` (`201`) | `400`, `401`, `403`, `409` |
| `Agent.Skills.Update` (`PROPOSED`) | `PUT` | `/api/agent/skills/{skillKey}` | `RequireEditor` | `{ name, version, description, category, enabled }` | `AgentSkillSummary` (`200`) | `400`, `401`, `403`, `404` |
| `Agent.Skills.Delete` (`PROPOSED`) | `DELETE` | `/api/agent/skills/{skillKey}` | `RequireAdmin` | Route `skillKey` | `204 No Content` | `401`, `403`, `404` |
| `Ops.Tools.List` (`PROPOSED`) | `GET` | `/api/operations/tools` | `RequireViewer` | None | `ToolInventoryItem[]` (kèm policy hiện có) (`200`) | `401`, `403` |
| `Ops.Tools.Create` (`PROPOSED`) | `POST` | `/api/operations/tools` | `RequireAdmin` | `{ toolName, kind, description, schemaJson }` | `ToolInventoryItem` (`201`) | `400`, `401`, `403`, `409` |
| `Ops.Tools.Update` (`PROPOSED`) | `PUT` | `/api/operations/tools/{toolName}` | `RequireAdmin` | `{ kind, description, schemaJson }` | `ToolInventoryItem` (`200`) | `400`, `401`, `403`, `404` |
| `Ops.Memory.List` (`PROPOSED`) | `GET` | `/api/operations/memory-entries` | `RequireViewer` | Query `scope?`, `projectId?` | `MemoryEntrySummary[]` (`200`) | `401`, `403` |
| `Ops.Memory.Upsert` (`PROPOSED`) | `PUT` | `/api/operations/memory-entries/{entryKey}` | `RequireEditor` | `{ scope, projectId?, valueJson, expectedVersion }` | `MemoryEntrySummary` (`200`) | `400`, `401`, `403`, `409` |
| `Ops.Memory.Delete` (`PROPOSED`) | `DELETE` | `/api/operations/memory-entries/{entryKey}` | `RequireAdmin` | Route `entryKey` | `204 No Content` | `401`, `403`, `404` |

## 3. Typed interfaces and functions
| Interface | Owning project/namespace | Exact method signature | Caller | Implementation | DI lifetime | Contract |
|---|---|---|---|---|---|---|
| `OperationsEcosystemStore` | `BusinessForge.ControlApi.Persistence` | `ListAuditEventsAsync(Guid workspaceId, AuditQuery query, CancellationToken ct)` | `OperationsEcosystemEndpoints` | `OperationsEcosystemStore` | Scoped | Scope chặt theo `workspaceId` |
| `OperationsEcosystemStore` | `BusinessForge.ControlApi.Persistence` | `UpsertMemoryEntryAsync(Guid workspaceId, UpsertMemoryCommand cmd, Guid actorId, CancellationToken ct)` | `OperationsEcosystemEndpoints` | `OperationsEcosystemStore` | Scoped | Optimistic concurrency `expectedVersion` |

## 4. Actual call graph
```mermaid
flowchart TD
    EP["OperationsEcosystemEndpoints / AgentSkillsEndpoints"] --> WA["WorkspaceAccessor.GetRequiredWorkspaceId"]
    EP --> ST["OperationsEcosystemStore"]
    ST --> TX["MetadataDbContext.Database.BeginTransactionAsync"]
    TX --> DATA["agent_skills / tool_inventory / workspace_memory_entries"]
    TX --> AUD["security_audit_events"]
```

| Edge | Caller method | Callee method | Boundary rule | Test |
|---|---|---|---|---|
| E-01 | `OperationsEcosystemEndpoints` (`PUT policies`) | `OperationsEcosystemStore.UpsertPolicyAsync` | Ghi `security_audit_events` trong cùng transaction | `T-OP-01` |
| E-02 | `OperationsEcosystemEndpoints` (`PUT memory-entries`) | `OperationsEcosystemStore.UpsertMemoryEntryAsync` | Kiểm `expectedVersion` trước khi tăng version | `T-OP-06` |

## 5. Data model and database effects
| Entity/table | Field | Type/nullability | Key/index/FK | Before | After | Migration |
|---|---|---|---|---|---|---|
| `security_audit_events` (`PROPOSED`) | `id, workspace_id, actor_user_id, action, target_type, target_id, summary, occurred_at_utc` | `uuid PK, uuid NOT NULL, text` | Index `(workspace_id, occurred_at_utc DESC)` | Chưa có | Có bảng | EF Migration riêng |
| `agent_skills` (`PROPOSED`) | `id, workspace_id, skill_key, name, version, description, category, enabled, updated_at_utc` | `uuid PK, text NOT NULL` | Unique `(workspace_id, skill_key)` | Chưa có | Có bảng | EF Migration riêng |
| `tool_inventory` (`PROPOSED`) | `id, workspace_id, tool_name, kind, description, schema_json, updated_at_utc` | `uuid PK, text NOT NULL` | Unique `(workspace_id, tool_name)` | Chưa có (chỉ có `ToolPolicy`) | Có bảng | EF Migration riêng |
| `workspace_memory_entries` (`PROPOSED`) | `id, workspace_id, entry_key, scope, project_id, value_json, version, updated_at_utc` | `uuid PK, text NOT NULL, bigint` | Unique `(workspace_id, entry_key)` | Chưa có (chỉ có `WorkflowCheckpoint`) | Có bảng | EF Migration riêng |

- EF configuration owner: `BusinessForge.ControlApi/Persistence/`
- Migration candidate path: `src/BusinessForge.ControlApi/Persistence/Migrations/` (hoặc `MetadataDbContext`)
- Destructive operation: NONE (additive tables only).
- Upgrade and recovery test: Migrate trên PostgreSQL container thật và kiểm tra query `audit-events` không lỗi khi bảng rỗng.
- Never auto-apply destructive migrations.

## 6. Validation, authorization and transaction sequence
1. Resolve `workspace_id` và `actorUserId` từ JWT qua `WorkspaceAccessor`.
2. Kiểm tra policy (`RequireViewer`, `RequireEditor`, `RequireAdmin`).
3. Validate input (`skillKey`/`toolName`/`entryKey`, `valueJson` valid JSON).
4. Mở transaction, ghi bảng dữ liệu + ghi `security_audit_events` atomically.
5. Commit và trả response DTO.

## 7. Test-first specification
| Test ID | Type | Given | When | Expected result | Expected DB state | RED/GREEN evidence |
|---|---|---|---|---|---|---|
| T-OP-01 | Integration | Admin cập nhật tool policy | `GET /api/operations/audit-events` | Có audit row khớp `toolName` và `actorUserId` | 1 audit row | Pending Unit E1 |
| T-OP-02 | Integration | Audit event ở workspace B | User A gọi `GET /api/operations/audit-events` | Không trả event của B | Unchanged | Pending Unit E1 |
| T-OP-03 | Integration | Editor trong workspace A | `POST /api/agent/skills` → `GET /api/agent/skills` | `201` rồi `200` chứa skill mới | 1 skill + 1 audit row | Pending Unit E2 |
| T-OP-04 | Integration | Viewer trong workspace A | `POST /api/agent/skills` | `403 Forbidden` | Unchanged | Pending Unit E2 |
| T-OP-05 | Integration | Admin tạo tool `git_status` | `GET /api/operations/tools` | Trả tool kèm policy liên kết | 1 tool + 1 audit row | Pending Unit E3 |
| T-OP-06 | Integration | Memory entry `version = 1` | `PUT` với `expectedVersion = 0` | `409 Conflict` | `version` giữ nguyên 1 | Pending Unit E4 |

## 8. Tool plan
| Stage | Tool | Exact command/tool | Expected output | Gate |
|---|---|---|---|---|
| Discovery | `git grep -n` | `git grep -n "api/operations" src/` | Verified endpoints | discovery |
| Package docs | Repo docs | EF Core Npgsql | No new packages | reuse |
| Contract compile | `dotnet build` | `dotnet build BusinessForge.slnx -c Release --no-restore -nodeReuse:false` | 0 errors | contractCompile |
| RED/GREEN | `dotnet test` | `dotnet test tests/BusinessForge.ControlApi.Tests -c Release --no-restore --filter "FullyQualifiedName~OperationsEcosystem|AgentSkills"` | Fail then Pass | green |
| Architecture | `architecture-check.sh` | `bash scripts/quality/architecture-check.sh all` | Pass | architecture |
| Release | `verify.sh` | `bash scripts/verify.sh` | Pass | releaseBuild |

## 9. Generated/custom ownership
| Path/pattern | Owner | Generator/template | Hand-edit allowed? | Preservation test |
|---|---|---|---|---|
| `src/BusinessForge.ControlApi/Endpoints/OperationsEcosystemEndpoints.cs` | Handwritten | None | YES | `ControlApi.Tests` |
| `src/BusinessForge.ControlApi/Persistence/OperationsEcosystemStore.cs` | Handwritten | None | YES | `ControlApi.Tests` |

## 10. Observability and security
- Log fields: `workspaceId`, `actorUserId`, `action`, `targetType`, `targetId`.
- Secret/PII exclusions: Không lưu secrets/tokens trong `valueJson` hoặc `summary` của audit event.
- Rate limits/timeouts: Giới hạn kích thước `valueJson` và `limit` phân trang (`max 100`).
- Audit events: Chính bảng `security_audit_events` lưu lại toàn bộ thay đổi policy/skill/tool/memory.
- Threat/abuse cases: Cross-workspace audit leak, Viewer tạo skill hoặc sửa memory, ghi đè memory không có `expectedVersion`.

## 11. Non-goals and unresolved questions
- Không thêm remote tool execution engine từ Studio; `AW-07` chỉ quản lý inventory + policy.
- Chốt quyền đọc `GET /api/operations/audit-events` (Viewer+ hay Admin-only) trước khi vào GIAI ĐOẠN 2.
