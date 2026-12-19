# Architecture and Ownership Specification — {{TASK_ID}}

## Placement and verification
- Shared implementation standard: docs/guides/code-style.md
- Scaffold rules: docs/architecture/rules/scaffold.json
- Owning source folder / feature, allowed file set: [TODO]
- Relevant automatic gate and task-specific proof: `bash scripts/quality/architecture-check.sh all` [TODO]

## Actual project graph
```mermaid
flowchart TD
    API["Web API"] --> APP["Application"]
    APP --> DOMAIN["Domain"]
    INFRA["Infrastructure"] --> APP
    INFRA --> DOMAIN
    STUDIO["React Studio"] --> API
```
Replace generic nodes with actual project names and MSBuild-evaluated project-reference edges.

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---:|---|
| [TODO] | | | |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| [TODO] | | | | | |

## Impact graph
| Node | Kind | Incoming callers | Outgoing dependencies | Changed? |
|---|---|---|---|---|
| [TODO] | | | | |

## Required checks
- MSBuild-evaluated project reference direction.
- Forbidden package/reference rules.
- Compiled source path and namespace ownership.
- Semantic analyzer status (not structural-only pass).
- Generated/custom inventory and collision checks.
- No source outside declared ChangeSet.
- Evidence report SHA and candidate commit SHA.
