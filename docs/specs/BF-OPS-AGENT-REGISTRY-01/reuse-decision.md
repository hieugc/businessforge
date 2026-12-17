# Reuse Decision — BF-OPS-AGENT-REGISTRY-01

Decision: EXTEND

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
|---|---|---|---|---|
| Existing implementation | `git grep -n` | `api/operations` | `src/BusinessForge.ControlApi/Endpoints/OperationsEcosystemEndpoints.cs:17-112` | Verified in source |
| Existing implementation | `git grep -n` | `api/evaluation/skills` | `src/BusinessForge.ControlApi/Endpoints/AgentEvaluationEndpoints.cs:163` | Verified in source |
| Existing persistence | `git grep -n` | `OperationsEcosystemStore` | `src/BusinessForge.ControlApi/Persistence/OperationsEcosystemStore.cs` | Verified in source |
| Support prototype | `git grep -n` | `SecurityAuditScreen\|SkillsRegistryScreen\|ToolRegistryScreen\|MemoryContextScreen` | `references/support_businessforge/src/features/operations/OperationsScreens.tsx:202`, `AgentOpsScreens.tsx:344,436,546` | Verified in Support `@aa317213` |

## Decision rationale
- Chosen capability: Mở rộng `OperationsEcosystemEndpoints.cs` và `OperationsEcosystemStore` (EF Core PostgreSQL) cho `audit-events`, `tools`, `memory-entries`, và thêm `AgentSkillsEndpoints` (hoặc mở rộng `AgentWorkbenchEndpoints.cs`). Studio tái dùng `DataTable`, `Panel`, `Modal`, `Badge`, `FormField`, `StatusMessage` trong `OperationsPanel` và `AgentWorkbench`.
- Why it satisfies contract: Giữ toàn bộ checkpoint, policy, observability, skill, tool và audit trên cùng một PostgreSQL Metadata store và cùng cơ chế `WorkspaceAccessor` + `PolicyClaims`.
- Rejected alternatives: Lưu memory hoặc audit log ở file JSON rời ngoài DB (không transactional với mutations) hoặc trộn `agent_skills` vào `/api/evaluation/skills` (làm sai lệch denominator đánh giá).
- License and maintenance: Stack .NET 10 + EF Core + React hiện có, không thêm package.
- Version/pinning: `.NET 10.0.404` (`global.json`), `src/BusinessForge.Studio/pnpm-lock.yaml`.

## If creating a reusable tool/template
- Stable ID and version: Không tạo template mới.
- Typed input schema: `UpsertToolPolicyRequest` (`OperationsEcosystemEndpoints.cs:13`) mở rộng thêm `UpsertToolInventoryRequest`, `UpsertSkillRequest`, `UpsertMemoryEntryRequest` (`PROPOSED`).
- Output manifest and ownership: `BusinessForge.ControlApi` + `BusinessForge.Studio`.
- Extension points: `OperationsEcosystemStore` methods.
- Supported profiles: ControlApi + Studio.
- Fixtures and deterministic test: Seeded workspace Admin/Editor/Viewer + PostgreSQL container.
- Existing consumers and migration plan: Giữ nguyên consumer hiện tại của `checkpoints`, `policies`, `observability`, `evaluation/skills`.
