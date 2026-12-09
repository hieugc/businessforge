# Architecture and Ownership Specification — BF-FACTORY-P1-01

## Placement and verification
- Shared implementation standard: [code-style](../../guides/code-style.md)
- Owning source folders:
  - `src/BusinessForge.Engine/Generation/ExecutionGraph.cs` & `src/BusinessForge.ModelGen/Execution/` (Flow runtime)
  - `src/BusinessForge.ControlApi/GitHub/` & `Infrastructure/Persistence/` (GitHub App & durable leases)
  - `src/BusinessForge.ControlApi/Workers/` & `Endpoints/` (Observability traces/logs)
  - `src/BusinessForge.ModelGen/templates/frontend/` (Generic dashboard, search/filter, workflow UI)
  - `src/BusinessForge.Studio/src/features/graph/`, `generation/`, `app/shell/style.css` (Visual designer, timeline, token migration)
  - `tests/E2E/` & `scripts/quality/` (Visual regression & full a11y gates)
- Relevant automatic gate: `bash scripts/verify.sh` + `bash scripts/quality/architecture-check.sh all`

## Actual project graph
```mermaid
flowchart TD
    STUDIO["Studio Visual Flow + Observability UI"] --> API["ControlApi GitHub + Traces"]
    API --> ENGINE["Engine ExecutionGraph Runtime + Observable Stages"]
    ENGINE --> MODELGEN["ModelGen Flow Compiler + Generic UI Templates"]
```

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---|---|
| `ControlApi.GitHub` | `Infrastructure` (DB Lease) | YES | `architecture-check.sh all` |
| `Studio.features/graph` | `Studio.shared/design-system` | YES | `frontend-lint.sh` |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| `src/BusinessForge.ControlApi/GitHub/**` | Handwritten | unassigned | N/A | Task-reserved | `ControlApi.Tests` |
| `src/BusinessForge.Studio/src/app/shell/style.css` | Handwritten | unassigned | N/A | Task-reserved | `tokens-contract.test.mjs` |
