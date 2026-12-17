# Interface and Function Contract — BF-DESIGN-TOOLS-01

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
|---|---|---|---|---|---|
| IF-01 | `FlowEndpoints` | `BusinessForge.ControlApi.Endpoints` | API | `src/BusinessForge.ControlApi/Endpoints/FlowEndpoints.cs:11-61` | EXISTING |
| IF-02 | `ArchitectureProfileCatalog` | `BusinessForge.Domain.ArchitectureProfiles` | Domain | `src/BusinessForge.ControlApi/Program.cs:163` | EXISTING |
| IF-03 | `IFlowRuntimeExecutor` | `BusinessForge.ModelGen.Execution` | ModelGen | `src/BusinessForge.ControlApi/Endpoints/FlowEndpoints.cs:42` | EXISTING |
| IF-04 | `architectureProfilesApi` (`PROPOSED`) | `studio/features/architecture/profiles-api` | Studio Feature | `src/BusinessForge.Studio/src/features/architecture/profiles-api.ts` | PROPOSED |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
|---|---|---|---|---|---|---|
| FN-01 | `ArchitectureProfileCatalog` | `ArchitectureProfileDescriptor Resolve(string id, string version)` | `GenerationEndpoints` (`GenerationEndpoints.cs:50`), `ProjectEndpoints` (`PUT /settings`) | `ArchitectureProfileCatalog` | Read-only | N/A |
| FN-02 | `ArchitectureProfileCatalog` (`PROPOSED` list helper) | `IReadOnlyList<ArchitectureProfileDescriptor> ListAll()` | `ArchitectureProfileEndpoints` (`PROPOSED`) | `ArchitectureProfileCatalog` | Read-only | N/A |
| FN-03 | `IFlowRuntimeExecutor` | `FlowSimulationResult Simulate(FlowGraphInput graph, Dictionary<string, object?> input, CancellationToken ct)` | `FlowEndpoints` (`FlowEndpoints.cs:56`) | `FlowRuntimeExecutor` | Read-only | `CancellationToken` |

## Function call graph
```mermaid
flowchart TD
    UI_LC["LifecycleDesignerView (ST-11)"] --> REV["POST /api/projects/{id}/revisions/validate & /revisions"]
    UI_FL["ExecutionFlowView (ST-12)"] --> FLOW["POST /api/projects/{id}/flows/validate & /simulate"]
    UI_FL --> REV
    UI_AP["ArchitectureProfilesView (ST-13)"] --> PROF["GET /api/architecture-profiles"]
    UI_AP --> SET["GET/PUT /api/projects/{id}/settings"]
```

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
|---|---|---:|---|
| API | `ArchitectureProfileCatalog` (Domain) | YES | Domain catalog không phụ thuộc hạ tầng |
| `workflows` | `businessFlows` | NO | Hai khái niệm độc lập trong Business IR |

## Compile and contract checks
- Compile command: `dotnet build BusinessForge.slnx --configuration Release --no-restore -nodeReuse:false`
- Contract test project: `tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj`
- DI registration: `src/BusinessForge.ControlApi/Program.cs:163`, `ControlApiRoutes.cs`
- Runtime wiring entry point: `ControlApiRoutes.MapControlApiRoutes`
- Negative test proving invalid behavior is rejected: `PUT /api/projects/{id}/settings` với `architectureProfileId` không tồn tại → `400`/`422`.
