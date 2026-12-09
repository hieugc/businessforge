# Interface and Function Contract — BF-FACTORY-P1-01

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
|---|---|---|---|---|---|
| IF-01 | `GenerationLeaseService` | `ControlApi.GitHub` | ControlApi | `src/BusinessForge.ControlApi/GitHub/GenerationLeaseService.cs` | EXISTING (extend to DB) |
| IF-02 | `InstallationConnectionService` | `ControlApi.GitHub` | ControlApi | `src/BusinessForge.ControlApi/GitHub/InstallationConnectionService.cs` | EXISTING (extend live GitHub App) |
| IF-03 | `ExecutionGraph` | `Engine.Generation` | Engine | `src/BusinessForge.Engine/Generation/ExecutionGraph.cs` | EXISTING (add parallel/loop/subflow) |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
|---|---|---|---|---|---|---|
| FN-01 | `GenerationLeaseService` | `AcquireLeaseAsync(workspaceId, repo, ct)` | `MainPublisher` | DB-backed lease table | Acquires distributed lock | `CancellationToken` |
| FN-02 | `ExecutionGraph` | `ExecuteFlowAsync(flowIr, context, ct)` | `Engine` / CLI | `ExecutionGraph.cs` | Emits `ExecutionTraceStep[]` | `CancellationToken` |

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
|---|---|---|---|
| `ControlApi.GitHub` | `GitHub REST/App API` | YES | Isolated behind `InstallationConnectionService` |

## Compile and contract checks
- Compile command: `dotnet test tests/BusinessForge.ControlApi.Tests -c Release -nodeReuse:false`
- Contract test project: `tests/BusinessForge.ControlApi.Tests` & `tests/BusinessForge.Engine.Tests`
- DI registration: `src/BusinessForge.ControlApi/Program.cs`
- Runtime wiring entry point: `GenerationEndpoints.cs` / `GitHubEndpoints`
- Negative test proving invalid behavior is rejected: Conflict on held lease; Flow cycle rejected before execution
