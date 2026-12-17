# Architecture and Ownership Specification — BF-RELEASE-01

## Placement and verification
- Shared implementation standard: `docs/guides/code-style.md`
- Owning source folder / feature, allowed file set:
  - API: `src/BusinessForge.ControlApi/Endpoints/ReleaseEndpoints.cs` (`PROPOSED`), `src/BusinessForge.ControlApi/Composition/ControlApiRoutes.cs`
  - GitHub/Publish adapter: `src/BusinessForge.ControlApi/GitHub/MainPublisher.cs`, `RemoteReceiptVerifier.cs`
  - Persistence: `src/BusinessForge.ControlApi/Persistence/` (`project_releases` entity/store `PROPOSED`)
  - Studio: `src/BusinessForge.Studio/src/features/generation/` (`ReleasesView.tsx` `PROPOSED`)
- Relevant automatic gate and task-specific proof: `bash scripts/quality/architecture-check.sh all`, `bash scripts/quality/frontend-lint.sh`.

## Actual project graph
```mermaid
flowchart TD
    STUDIO["BusinessForge.Studio (ReleasesView ST-21)"] --> API["BusinessForge.ControlApi (ReleaseEndpoints)"]
    API --> PUB["IMainPublisherPort (MainPublisher)"]
    API --> GEN["GenerationStore / Artifacts"]
    API --> DB["MetadataDbContext (project_releases)"]
```

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---:|---|
| `BusinessForge.ControlApi` | `BusinessForge.Application` | YES | `bash scripts/quality/architecture-check.sh all` |
| `BusinessForge.Studio/src/features/generation` | `BusinessForge.Studio/src/shared/ui` | YES | `bash scripts/quality/frontend-lint.sh` |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| `src/BusinessForge.ControlApi/Endpoints/ReleaseEndpoints.cs` | Handwritten (`PROPOSED`) | ControlApi | None | Tạo khi Unit D1 duyệt | `ControlApi.Tests` |
| `src/BusinessForge.ControlApi/GitHub/MainPublisher.cs` | Handwritten | ControlApi | None | Tái dùng, không phá hợp đồng | `ControlApi.Tests` |

## Impact graph
| Node | Kind | Incoming callers | Outgoing dependencies | Changed? |
|---|---|---|---|---|
| `GenerationEndpoints` | Minimal API (`EXISTING`) | Studio `GenerationExplorer` | `GenerationJobStore` | NO |
| `AgentWorkbenchEndpoints` | Minimal API (`EXISTING`) | Studio `ImplementationFactoryPanel` | `AgentWorkbenchStore` | NO |
| `ReleaseEndpoints` | Minimal API (`PROPOSED`) | Studio `ReleasesView` | `IMainPublisherPort`, `ReleaseStore` | YES (Unit D1) |

## Required checks
- `bash scripts/quality/architecture-check.sh all`
- `bash scripts/quality/frontend-lint.sh`
- `dotnet test tests/BusinessForge.ControlApi.Tests -c Release --no-restore`
- `bash scripts/verify.sh`
