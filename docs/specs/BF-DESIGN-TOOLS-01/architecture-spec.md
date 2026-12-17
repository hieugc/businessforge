# Architecture and Ownership Specification — BF-DESIGN-TOOLS-01

## Placement and verification
- Shared implementation standard: `docs/guides/code-style.md`
- Owning source folder / feature, allowed file set:
  - Domain: `src/BusinessForge.Domain/ArchitectureProfiles/` (read-only catalog)
  - API: `src/BusinessForge.ControlApi/Endpoints/ProjectEndpoints.cs`, `FlowEndpoints.cs`, `ArchitectureProfileEndpoints.cs` (`PROPOSED`)
  - Studio: `src/BusinessForge.Studio/src/features/business-definition/`, `src/features/execution-flow/` (hoặc `FlowEditorDialog`), `src/features/architecture/` (`PROPOSED`)
- Relevant automatic gate and task-specific proof: `bash scripts/quality/architecture-check.sh all`, `bash scripts/quality/frontend-lint.sh`.

## Actual project graph
```mermaid
flowchart TD
    STUDIO["BusinessForge.Studio (ST-11, ST-12, ST-13)"] --> API["BusinessForge.ControlApi (ProjectEndpoints, FlowEndpoints, ArchitectureProfileEndpoints)"]
    API --> APP["BusinessForge.Application (ProjectContracts)"]
    API --> DOMAIN["BusinessForge.Domain (ArchitectureProfileCatalog, Business IR)"]
    API --> INFRA["BusinessForge.Infrastructure (ProjectRegistry, ProjectRevisionStore)"]
```

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---:|---|
| `BusinessForge.ControlApi` | `BusinessForge.Domain` | YES | `bash scripts/quality/architecture-check.sh all` |
| `BusinessForge.Domain` | `BusinessForge.Infrastructure` | NO | `bash scripts/quality/architecture-check.sh all` |
| `BusinessForge.Studio/src/features/*` | `BusinessForge.Studio/src/shared/ui` | YES | `bash scripts/quality/frontend-lint.sh` |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| `src/BusinessForge.Domain/ArchitectureProfiles/*` | Handwritten | Domain | None | Read-only cho catalog endpoint | `Engine.Tests` |
| `src/BusinessForge.ControlApi/Endpoints/FlowEndpoints.cs` | Handwritten | ControlApi | None | Giữ tách biệt khỏi `workflows` | `ControlApi.Tests` |

## Impact graph
| Node | Kind | Incoming callers | Outgoing dependencies | Changed? |
|---|---|---|---|---|
| `ProjectEndpoints` | Minimal API (`EXISTING`) | `ControlApiRoutes` | `ProjectRegistry`, `ProjectRevisionStore`, `ArchitectureProfileCatalog` | Kiểm tra profile ở `PUT /settings` |
| `ArchitectureProfileEndpoints` | Minimal API (`PROPOSED`) | `ControlApiRoutes` | `ArchitectureProfileCatalog` | YES (Unit B3) |
| `ProjectWorkbench` | React feature (`EXISTING`) | `WorkspaceDashboard` | `FlowEditorDialog`, `projectRevisionGateway` | YES (Units B1-B2) |

## Required checks
- `bash scripts/quality/architecture-check.sh all`
- `bash scripts/quality/frontend-lint.sh`
- `dotnet test tests/BusinessForge.ControlApi.Tests -c Release --no-restore`
- `bash scripts/verify.sh`
