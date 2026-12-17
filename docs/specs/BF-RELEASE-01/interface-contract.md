# Interface and Function Contract — BF-RELEASE-01

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
|---|---|---|---|---|---|
| IF-01 | `IMainPublisherPort` | `BusinessForge.Application.Abstractions.Git` | Application | `src/BusinessForge.Application/Abstractions/Git/RepositoryPublicationPorts.cs` | EXISTING |
| IF-02 | `MainPublisher` | `BusinessForge.ControlApi.GitHub` | ControlApi | `src/BusinessForge.ControlApi/GitHub/MainPublisher.cs:7` | EXISTING |
| IF-03 | `IProjectReleaseStore` (`PROPOSED`) | `BusinessForge.ControlApi.Persistence` | Persistence | `src/BusinessForge.ControlApi/Persistence/ProjectReleaseStore.cs` | PROPOSED |
| IF-04 | `releasesApi` (`PROPOSED`) | `studio/features/generation/releases-api` | Studio Feature | `src/BusinessForge.Studio/src/features/generation/releases-api.ts` | PROPOSED |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
|---|---|---|---|---|---|---|
| FN-01 | `IMainPublisherPort` | `Task<ContractResult<RepositoryPublishPermit>> CheckBaseAsync(RepositoryCommitReceipt receipt, RepositoryBinding target, RepositoryLease lease, RepositoryQualityEvidence evidence, CancellationToken cancellationToken)` | `ReleaseEndpoints` (`PROPOSED`) | `MainPublisher.CheckBaseAsync` | Issue in-memory permit | `CancellationToken` |
| FN-02 | `IMainPublisherPort` | `Task<ContractResult<RemotePublicationReceipt>> PushAsync(RepositoryPublishPermit permit, Guid publisherId, CancellationToken cancellationToken)` | `ReleaseEndpoints` (`PROPOSED`) | `MainPublisher.PushAsync` | Fast-forward push git | `CancellationToken` |
| FN-03 | `IProjectReleaseStore` (`PROPOSED`) | `Task<ProjectReleaseRecord> CreateCandidateAsync(Guid workspaceId, CreateReleaseCommand cmd, CancellationToken ct)` | `ReleaseEndpoints` | `ProjectReleaseStore` | Ghi `project_releases` | `CancellationToken` |

## Function call graph
```mermaid
flowchart TD
    UI["ReleasesView (ST-21)"] --> API["ReleaseEndpoints (PROPOSED)"]
    API --> STORE["ProjectReleaseStore (PROPOSED)"]
    API --> BIND["IRepositoryBindingPort.ResolveAsync"]
    API --> PUB["IMainPublisherPort.CheckBaseAsync -> PushAsync"]
```

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
|---|---|---:|---|
| API (`ReleaseEndpoints`) | `IMainPublisherPort` (Application) | YES | Tách port khỏi Git adapter |
| `AgentWorkbenchEndpoints` | `ReleaseEndpoints` | NO | Task Release và Product Release độc lập |

## Compile and contract checks
- Compile command: `dotnet build BusinessForge.slnx --configuration Release --no-restore -nodeReuse:false`
- Contract test project: `tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj`
- DI registration: `src/BusinessForge.ControlApi/Composition/ControlApiRoutes.cs`
- Runtime wiring entry point: `ControlApiRoutes.MapControlApiRoutes`
- Negative test proving invalid behavior is rejected: Publish khi chưa có repository binding → `422`/`409`, không đánh dấu `Published`.
