# Architecture and Ownership Specification — BF-GENERATED-APP-DESIGNER-01

## Placement and verification
- Shared implementation standard: `docs/guides/code-style.md`
- Owning source folder / feature, allowed file set:
  - Domain / IR: `src/BusinessForge.Domain/` (optional `uiDesign` section trên Business IR `PROPOSED`)
  - Compiler / Templates: `src/BusinessForge.ModelGen/templates/frontend/` (`ResourceScreens.tsx`, `QueryShell.tsx`, `CreateForm.tsx`, `EditForm.tsx`, `PermissionActions.tsx`, `tokens.css`)
  - Studio: `src/BusinessForge.Studio/src/features/generation/generated-app-designer.ts`, `src/features/app-designer/` (`PROPOSED`)
- Relevant automatic gate and task-specific proof: `bash scripts/quality/architecture-check.sh all`, `bash scripts/quality/frontend-lint.sh`, `bash scripts/quality/studio-tests.sh generated-app`.

## Actual project graph
```mermaid
flowchart TD
    STUDIO["Studio AppDesigner (ST-14, AP-01..08)"] --> API["ControlApi (ProjectEndpoints /revisions & /generation-jobs)"]
    API --> IR["BusinessForge.Domain (Business IR + uiDesign)"]
    API --> GEN["BusinessForge.ModelGen (templates/frontend/*)"]
    GEN --> ZIP["Generated React App (ResourceScreens, extensionRegistry.ts)"]
```

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---:|---|
| `BusinessForge.ModelGen` | `BusinessForge.Domain` | YES | `bash scripts/quality/architecture-check.sh all` |
| `BusinessForge.Studio/src/features/app-designer` | `BusinessForge.Studio/src/shared/ui` | YES | `bash scripts/quality/frontend-lint.sh` |
| Generated app templates | Studio `shared/ui` | NO (boundary tách biệt) | `AGENTS.md` |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| `src/BusinessForge.ModelGen/templates/frontend/*` | Template | ModelGen | ModelGen | Cập nhật qua spec + test deterministic | `studio-tests.sh generated-app` |
| `extensionRegistry.ts` (in generated output) | Custom extension point | App author | ModelGen (initial stub) | Bảo toàn qua regen | `GAD-T02` |

## Impact graph
| Node | Kind | Incoming callers | Outgoing dependencies | Changed? |
|---|---|---|---|---|
| `generated-app-designer.ts` | Planner helper (`EXISTING`) | `generated-app-designer.test.mjs`, Studio Hub (`PROPOSED`) | `BusinessDefinition` | YES (mở rộng cho `AP-01..08`) |
| `ModelGen/templates/frontend/*` | Templates (`EXISTING`) | `ModelGen` | `resource-screen-model.ts`, `permission-actions-model.ts` | YES (đọc `uiDesign`) |

## Required checks
- `bash scripts/quality/architecture-check.sh all`
- `bash scripts/quality/frontend-lint.sh`
- `bash scripts/quality/studio-tests.sh generated-app`
- `bash scripts/verify.sh`
