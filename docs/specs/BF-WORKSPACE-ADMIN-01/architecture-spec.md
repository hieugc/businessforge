# Architecture and Ownership Specification — BF-WORKSPACE-ADMIN-01

## Placement and verification
- Shared implementation standard: `docs/guides/code-style.md`
- Owning source folder / feature, allowed file set:
  - API: `src/BusinessForge.ControlApi/Endpoints/UserEndpoints.cs`, `WorkspaceEndpoints.cs` (`PROPOSED`), `RepositoryBindingEndpoints.cs` (`PROPOSED`), `src/BusinessForge.ControlApi/Composition/ControlApiRoutes.cs`
  - Application abstractions: `src/BusinessForge.Application/Abstractions/Git/RepositoryPublicationPorts.cs`
  - Infrastructure persistence: `src/BusinessForge.Infrastructure/Persistence/` (`PROPOSED` EF Core entities & migrations for workspaces/repository bindings)
  - Studio UI: `src/BusinessForge.Studio/src/features/users/` (`PROPOSED`), `src/BusinessForge.Studio/src/features/workspaces/` (`PROPOSED`), `src/BusinessForge.Studio/src/features/projects/`, `src/BusinessForge.Studio/src/app/shell/`
- Relevant automatic gate and task-specific proof: `bash scripts/quality/architecture-check.sh all`, `bash scripts/quality/frontend-lint.sh`, `dotnet test --configuration Release --no-restore`.

## Actual project graph
```mermaid
flowchart TD
    STUDIO["BusinessForge.Studio"] --> API["BusinessForge.ControlApi"]
    API --> APP["BusinessForge.Application"]
    API --> INFRA["BusinessForge.Infrastructure"]
    INFRA --> APP
    INFRA --> DOMAIN["BusinessForge.Domain"]
    APP --> DOMAIN
```

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---:|---|
| `BusinessForge.ControlApi` | `BusinessForge.Application` | YES | `bash scripts/quality/architecture-check.sh all` |
| `BusinessForge.ControlApi` | `BusinessForge.Infrastructure` | YES | `bash scripts/quality/architecture-check.sh all` |
| `BusinessForge.Infrastructure` | `BusinessForge.Application` | YES | `bash scripts/quality/architecture-check.sh all` |
| `BusinessForge.Domain` | `BusinessForge.Infrastructure` | NO | `bash scripts/quality/architecture-check.sh all` |
| `BusinessForge.Studio/src/shared/ui` | `BusinessForge.Studio/src/features/*` | NO | `bash scripts/quality/frontend-lint.sh` |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| `src/BusinessForge.ControlApi/Generated/GitHub/GitControlContracts.g.cs` | Generated | ModelGen/Template | GitControlContracts | Không sửa tay | `verify.sh` regen check |
| `src/BusinessForge.ControlApi/Endpoints/UserEndpoints.cs` | Handwritten | ControlApi | None | Sửa có review (hardening delete) | `ControlApi.Tests` |
| `src/BusinessForge.ControlApi/Endpoints/RepositoryBindingEndpoints.cs` | Handwritten (`PROPOSED`) | ControlApi | None | Tạo mới khi duyệt Unit A3 | `ControlApi.Tests` |
| `src/BusinessForge.Studio/src/shared/ui/*` | Handwritten | Studio UI | None | Chỉ dùng lại, không sửa nếu không cần slot | `frontend-lint.sh` |

## Impact graph
| Node | Kind | Incoming callers | Outgoing dependencies | Changed? |
|---|---|---|---|---|
| `UserEndpoints` | Minimal API (`EXISTING`) | `ControlApiRoutes.MapControlApiRoutes` | `IdentityService`, `WorkspaceAccessor`, `WorkspaceMembershipService` | Hardening `DELETE` |
| `RepositoryBindingService` | Service (`EXISTING`) | `RemoteReceiptVerifier` | `IRepositoryBindingPort` → đổi sang PostgreSQL | YES (Unit A3) |
| `WorkspaceDashboard` | React shell (`EXISTING`) | `App.tsx` | `project-catalog.ts`, `usersApi` (`PROPOSED`) | YES (Units A1-A3) |

## Required checks
- MSBuild-evaluated project reference direction (`bash scripts/quality/architecture-check.sh all`).
- Forbidden package/reference rules.
- Compiled source path and namespace ownership.
- Semantic analyzer status (not structural-only pass).
- Generated/custom inventory and collision checks.
- No source outside declared ChangeSet.
- Evidence report SHA and candidate commit SHA.
