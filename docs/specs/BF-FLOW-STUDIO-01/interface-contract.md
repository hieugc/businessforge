# Interface and Function Contract — BF-FLOW-STUDIO-01

## Boundary declaration
Existing schema: `BusinessFlow {id,version,inputs,nodes,edges}`, `FlowNode {id,operator,input?,callable?}`, `FlowEdge {id,from,to,branch}`; authoritative field set from schema. Proposed editor-only `FlowLayout {positions,viewport}`, `FlowEditCommand` discriminated union addNode/moveNode/connect/remove/updateConfig; projected coords excluded from save. Proposed `FlowDiagnostic {code,path,nodeId?,edgeId?,severity}`, `FlowTraceStep {nodeId,operator,branch?,result}`. Compiler diagnostics map to graph by stable IDs/pointer resolved against the exact candidate, not array labels.

## Method inventory
| ID | Signature | Caller / owner | Implementation and effects |
|---|---|---|---|
| FN-F01 | `applyFlowEdit(draft: BusinessFlow, command: FlowEditCommand): EditResult` | Flow canvas/inspector | Pure typed reducer; layout commands go to UI state, topology to ProjectDraft |
| FN-F02 | `validateDraft(draft: RevisionDraft, signal?: AbortSignal): Promise<RevisionValidation>` | Validate button / Studio API | Adapter over existing revisions/validate: digest of canonical snapshot, baseRevisionId |
| FN-F03 | `simulateFlow(command: SimulateFlowRequest, signal?: AbortSignal): Promise<FlowSimulationReceipt>` | Simulation panel / Studio API | Proposed POST; no writes; binds trace to input, digest and base revision |
| FN-F04 | `Task<FlowSimulationReceipt> SimulateAsync(WorkspaceId workspace, ProjectId project, SimulateFlowRequest request, CancellationToken ct)` | Proposed `IFlowSimulationService` (Application) | Trusted ModelGen bridge: validate, bind, simulate in bounded request |
| FN-F05 | `gateway.commit(token,projectId,baseRevisionId,canonicalSnapshot,digest,signal)` | Existing useProjectDraft save | Re-authorize/validate/CAS. No auto-retry on conflict |

## Function call graph
Pointer/menu/keyboard → FN-F01 → draft. Validate → FN-F02 → IProjectRevisionValidator → ModelGen. Simulate → FN-F03 → route/membership → FN-F04 → compile+fixture simulator. Save → FN-F05 → RevisionStore.CommitAsync. One canonical draft, no duplicate server fields.

## Dependency rules
Request authority uses active workspace claims, never workspaceId/role from tool or canvas. Abort on project change; responses only render when candidate digest and current project still match. Failed mutation does not change revision.

## Compile and contract checks
Compile typed interfaces and representative fixtures before handlers. Validate/commit keep existing DTO and response mapping; added types and OpenAPI tests precede live wiring. Validate clean-room API with isolated auth and DB.
