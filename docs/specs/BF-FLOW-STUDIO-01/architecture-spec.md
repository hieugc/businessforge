# Architecture and Ownership Specification — BF-FLOW-STUDIO-01

## Placement and verification
Studio features/flow-editor (đề xuất) sở hữu canvas/inspector/fixtures UI; Workbench lắp feature qua public entry. Shared API sở hữu transport. ControlApi project endpoints hoặc feature Flow tách riêng chỉ mapping HTTP, workspace. Application định nghĩa ports, ModelGen giữ Flow contract/compiler/simulator; bridge ở adapter hiện có, không Domain import API hoặc React.

## Actual project graph
```mermaid
flowchart LR
  W["ProjectWorkbench"] --> F["Studio Flow canvas"]
  F --> D["Draft commands + layout store"]
  D --> G["ProjectRevisionGateway"]
  F --> G
  G --> A["ControlApi revision routes + proposed simulation"]
  A --> P["Application ports"]
  P --> M["ModelGen compiler and fixture simulator"]
  P --> S["ProjectRevisionStore / PostgreSQL"]
```

## Dependency matrix
| Source | Target | Allowed | Evidence |
|---|---|---|---|
| Studio Workbench | Flow public entry | Yes | Studio lint, scoped tests |
| Flow feature | Shared API + semantic types | Yes | typecheck; no internal import |
| ControlApi | Application + trusted bridge | Yes | Release contract test |
| Canvas render state | Canonical semantic digest | No | layout-only unchanged test |
| Simulator | Runtime callable/network/worker | No | forbidden ports + side-effect tests |

## Ownership
Current: `src/BusinessForge.Studio/src/features/business-definition/`, `features/graph/`, `ProjectEndpoints.cs`, ModelGen `Execution/FlowSimulation/`. Proposed: `features/flow-editor/`, typed client command/file, Application simulation port, implementation bridge, existing contract/E2E suites. No hand-edit generated output. Exact ChangeSet declared when approved.

## Impact graph
Semantic node changes flow through one draft session and compiler; layout per user/workspace/project/flow is browser presentation only. Existing Workflow/Generation graph unaffected. No API per pointer move, no hidden autosave.

## Required checks
Backend and Studio architecture gates, IR compatibility hashes, typed payload examples, service composition fails closed, Playwright same Studio origin with isolated API/DB and browser fixtures; bare mock is not release evidence.
