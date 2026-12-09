# Architecture and Ownership Specification — BF-FACTORY-P0-01

## Placement and verification
- Shared implementation standard: [code-style](../../guides/code-style.md)
- Owning source folders:
  - `src/BusinessForge.Engine/Generation/` (`BE-08`, `AR-04`, `AR-05`)
  - `src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs` (`AR-05`)
  - `src/BusinessForge.ModelGen/templates/frontend/` (`FE-04`)
  - `src/BusinessForge.Studio/src/features/graph/` (`V-04`, `V-05`)
  - `tests/E2E/` (`C-06`)
- Relevant automatic gate: `bash scripts/verify.sh` + `bash scripts/quality/architecture-check.sh all`

## Actual project graph
```mermaid
flowchart TD
    STUDIO["BusinessForge.Studio"] --> API["BusinessForge.ControlApi"]
    API --> WORKER["ApplicationStarterGenerationExecutor (AR-05)"]
    WORKER --> ENGINE["BusinessForge.Engine (BE-08, AR-04)"]
    ENGINE --> MODELGEN["BusinessForge.ModelGen (FE-04)"]
    ENGINE --> ZIP["generated-source.zip (C-06)"]
```

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---:|---|
| `ControlApi` | `Engine`, `Application`, `Domain`, `Infrastructure` | YES | `architecture-check.sh all` |
| `Domain` | `Infrastructure` or `Engine` | NO | `architecture-check.sh all` |
| `Generated App` | `BusinessForge.Studio` | NO | Clean-room ZIP test |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| `src/BusinessForge.Engine/Generation/**` | Handwritten | unassigned | N/A | Task-reserved | `Engine.Tests` |
| `src/BusinessForge.ModelGen/templates/frontend/**` | Handwritten template | unassigned | N/A | Task-reserved | `Engine.Tests` |
| `src/BusinessForge.Studio/src/features/graph/**` | Handwritten | unassigned | N/A | Task-reserved | `studio-tests.sh graph` |
