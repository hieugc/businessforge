# Interface and Function Contract — BF-FACTORY-P0-01

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
|---|---|---|---|---|---|
| IF-01 | `IStarterGenerationExecutor` | `ControlApi.Workers` | ControlApi | `src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs` | EXISTING |
| IF-02 | `ApplicationGenerator.Generate` | `Engine.Generation` | Engine | `src/BusinessForge.Engine/Generation/ApplicationGenerator.cs` | EXISTING |
| IF-03 | `GraphViewsProps` | `features/graph` | Studio | `src/BusinessForge.Studio/src/features/graph/GraphViews.tsx` | EXISTING |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
|---|---|---|---|---|---|---|
| FN-01 | `ApplicationGenerator` | `Generate(string repoRoot, string manifestPath, string targetDir, ...)` | `ApplicationStarterGenerationExecutor` | `ApplicationGenerator.cs` | Emits & verifies starter | `CancellationToken` |

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
|---|---|---|---|
| `ControlApi.Workers` | `Engine.Generation` | YES | Worker invokes Engine |
| `Engine.Generation` | `ModelGen` | YES | Engine compiles IR via ModelGen |

## Compile and contract checks
- Compile command: `dotnet test tests/BusinessForge.Engine.Tests -c Release -nodeReuse:false`
- Contract test project: `tests/BusinessForge.Engine.Tests` & `tests/BusinessForge.ControlApi.Tests`
- DI registration: `src/BusinessForge.ControlApi/Program.cs`
- Runtime wiring entry point: `GenerationWorker.cs`
- Negative test proving invalid behavior is rejected: `AR-04` rejects architecture violations; `AR-05` blocks ZIP when tests fail
