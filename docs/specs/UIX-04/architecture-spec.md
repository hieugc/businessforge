# Architecture and Ownership Specification — UIX-04

## Placement and verification
- Shared implementation standard: [code style](../../guides/code-style.md).
- Owning source folder / feature, allowed file set: proposed paths for reviewed implementation are `src/BusinessForge.Studio/src/app/{App,WorkspaceDashboard}.tsx`, `src/BusinessForge.Studio/src/features/auth/SignIn.tsx`, `src/BusinessForge.Studio/src/app/style.css` and scoped Studio tests only. For this draft only docs may change. Shared primitives/tokens belong to prerequisite UIX-02/03, not a duplicate local implementation.
- Relevant automatic gate and task-specific proof: `scripts/quality/frontend-lint.sh`, Studio build, and UIX04 acceptance in [test spec](test-spec.md).

## Actual project graph
~~~mermaid
flowchart TD
    STUDIO[BusinessForge.Studio App] -->|HTTP| API[BusinessForge.ControlApi]
    API --> APP[BusinessForge.Application]
    API --> I[BusinessForge.Infrastructure]
    API --> D[BusinessForge.Domain]
    APP --> D
    I --> APP
    I --> MODELGEN[BusinessForge.ModelGen]
~~~
This is the relevant existing slice, not the whole solution graph; [blueprint](../../architecture/engine-blueprint.md) and `architecture/rules/scaffold.json` own the exact Release graph.

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
| --- | --- | ---: | --- |
| Studio App | Shared transport, Projects feature, existing Workbench | Yes | `bash scripts/quality/frontend-lint.sh` |
| Shared UI | App/feature internals | No | Studio boundary lint negative fixtures |
| ControlApi | Application / Infrastructure through existing composition | Yes | `bash scripts/quality/architecture-check.sh backend` |
| Domain | API/Studio/Infrastructure | No | Release project-reference tests / source analyzer |
| Generated app | Studio runtime | No | Existing independent starter build; not modified by UIX-04 |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
| --- | --- | --- | --- | --- | --- |
| `src/BusinessForge.Studio/src/app/` | Handwritten | Studio app | None | Approved visual slice only | Existing behavior and session tests |
| `src/BusinessForge.Studio/src/shared/api/session-api.ts` | Handwritten | Shared transport | None | Reuse; no copy/new endpoint | Current contract tests |
| `src/BusinessForge.Studio/src/generated/` | Generated | ModelGen | Existing emitter | No manual edits | Staged diff excludes path |
| Workspace state | Runtime/custom | Authorized workspace | None | Test with ephemeral fixtures; no real account changes | Snapshots by workspace |

## Impact graph
| Node | Kind | Incoming callers | Outgoing dependencies | Changed? |
| --- | --- | --- | --- | --- |
| SignIn | UI view | App | login and StatusMessage | Presentation proposed |
| WorkspaceDashboard | UI view | App | catalog/session API/Workbench | Presentation proposed |
| ProjectRegistry | Existing adapter | ControlApi endpoints | Workspace-local manifests/settings | No |
| Generated frontend | External consumer | GenerationPlan | Owned templates | No |

## Required checks
- Release reference checks, existing semantic analyzer and Studio source boundary lint.
- No change to schema, project graph, package pins, generated/custom inventory, or source outside the reviewed ChangeSet.
- Validate pinned candidate and test receipt for UIX04-T01–T06; no evidence fabricated here.
