# Architecture and Ownership Specification — BF-GUIDE-MODAL-01

## Placement and verification
- Shared implementation standard: [code-style](../../guides/code-style.md)
- Owning source folder / feature, allowed file set:
  - `src/BusinessForge.Studio/src/features/guide/GuideModal.tsx`
  - `src/BusinessForge.Studio/src/features/guide/guide-modal.ts`
  - `src/BusinessForge.Studio/src/app/shell/WorkspaceDashboard.tsx`
  - `src/BusinessForge.Studio/src/features/business-definition/ProjectWorkbench.tsx`
  - `src/BusinessForge.Studio/src/app/shell/style.css`
  - `src/BusinessForge.Studio/tests/guide/guide-modal.test.mjs`
- Relevant automatic gate and task-specific proof: `bf-pipeline.sh run --task BF-GUIDE-MODAL-01 --agent antigravity --check studio`

## Actual project graph
```mermaid
flowchart TD
    SHELL["app/shell/WorkspaceDashboard.tsx"] --> MODAL["features/guide/GuideModal.tsx"]
    WB["features/business-definition/ProjectWorkbench.tsx"] --> MODAL
    MODAL --> GUIDE["features/guide/UserGuideWorkbench.tsx"]
    GUIDE --> SCENE["features/guide/GuideScene3D.tsx"]
```

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---:|---|
| `app/shell` | `features/guide` | YES | `tsc --noEmit` |
| `features/business-definition` | `features/guide/GuideModal` | YES | Public feature entry |
| `features/guide` | `shared/design-system/tokens.css` | YES | CSS custom properties |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| `src/BusinessForge.Studio/src/features/guide/GuideModal.tsx` | Handwritten | unassigned | N/A | Proposed | `vite build` |
| `src/BusinessForge.Studio/src/features/guide/guide-modal.ts` | Handwritten | unassigned | N/A | Proposed | `guide-modal.test.mjs` |
