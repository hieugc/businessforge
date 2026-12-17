# Architecture and Ownership Specification — BF-OPS-AGENT-REGISTRY-01

## Placement and verification
- Shared implementation standard: `docs/guides/code-style.md`
- Owning source folder / feature, allowed file set:
  - API: `src/BusinessForge.ControlApi/Endpoints/OperationsEcosystemEndpoints.cs`, `AgentWorkbenchEndpoints.cs` (hoặc `AgentSkillsEndpoints.cs` `PROPOSED`)
  - Persistence: `src/BusinessForge.ControlApi/Persistence/OperationsEcosystemStore.cs`, `src/BusinessForge.ControlApi/Persistence/Models/` (`PROPOSED`)
  - Studio: `src/BusinessForge.Studio/src/features/operations/`, `src/BusinessForge.Studio/src/features/agent-workbench/`, `src/BusinessForge.Studio/src/shared/api/agent-platform-api.ts`
- Relevant automatic gate and task-specific proof: `bash scripts/quality/architecture-check.sh all`, `bash scripts/quality/frontend-lint.sh`.

## Actual project graph
```mermaid
flowchart TD
    STUDIO["BusinessForge.Studio (Operations & AgentWorkbench)"] --> API["BusinessForge.ControlApi (OperationsEcosystemEndpoints / AgentSkillsEndpoints)"]
    API --> STORE["OperationsEcosystemStore"]
    STORE --> DB["MetadataDbContext (PostgreSQL)"]
    API --> AUTH["WorkspaceAccessor + PolicyClaims"]
```

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---:|---|
| `BusinessForge.ControlApi` | `BusinessForge.Infrastructure` | YES | `bash scripts/quality/architecture-check.sh all` |
| `BusinessForge.Studio/src/features/*` | `BusinessForge.Studio/src/shared/ui` | YES | `bash scripts/quality/frontend-lint.sh` |
| `BusinessForge.Studio/src/shared/ui` | `BusinessForge.Studio/src/features/*` | NO | `bash scripts/quality/frontend-lint.sh` |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| `src/BusinessForge.ControlApi/Endpoints/OperationsEcosystemEndpoints.cs` | Handwritten | ControlApi | None | Mở rộng theo unit E1/E3/E4 | `ControlApi.Tests` |
| `src/BusinessForge.ControlApi/Persistence/OperationsEcosystemStore.cs` | Handwritten | ControlApi | None | Mở rộng query/mutation transactional | `ControlApi.Tests` |
| `src/BusinessForge.Studio/src/features/operations/*` | Handwritten | Studio | None | Port layout ST-24, AW-07/08 | `frontend-lint.sh` |

## Impact graph
| Node | Kind | Incoming callers | Outgoing dependencies | Changed? |
|---|---|---|---|---|
| `OperationsEcosystemEndpoints` | Minimal API (`EXISTING`) | `ControlApiRoutes` (`Metadata` connection guard) | `OperationsEcosystemStore`, `WorkspaceAccessor` | YES |
| `OperationsPanel` | React feature (`EXISTING`) | `WorkspaceDashboard` | `agent-platform-api.ts` | YES |
| `AgentEvaluationEndpoints` | Minimal API (`EXISTING`) | `ControlApiRoutes` | `AgentEvaluationStore` | NO (giữ tách biệt) |

## Required checks
- MSBuild-evaluated project reference direction (`bash scripts/quality/architecture-check.sh all`).
- Forbidden package/reference rules.
- Compiled source path and namespace ownership.
- Semantic analyzer status.
- Generated/custom inventory and collision checks.
- No source outside declared ChangeSet.
- Evidence report SHA and candidate commit SHA.
