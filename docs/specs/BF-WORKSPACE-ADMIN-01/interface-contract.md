# Interface and Function Contract — BF-WORKSPACE-ADMIN-01

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
|---|---|---|---|---|---|
| IF-01 | `UserEndpoints` (`GET/POST/PUT/DELETE /api/users`) | `BusinessForge.ControlApi.Endpoints` | API | `src/BusinessForge.ControlApi/Endpoints/UserEndpoints.cs:28-163` | EXISTING |
| IF-02 | `IRepositoryBindingPort` | `BusinessForge.Application.Abstractions.Git` | Application | `src/BusinessForge.Application/Abstractions/Git/RepositoryPublicationPorts.cs:39-43` | EXISTING |
| IF-03 | `RepositoryBindingHttpResponse` | `BusinessForge.ControlApi.Generated.GitHub` | API (Generated) | `src/BusinessForge.ControlApi/Generated/GitHub/GitControlContracts.g.cs:15` | EXISTING |
| IF-04 | `IWorkspaceDirectoryPort` | `BusinessForge.Application.Abstractions.Workspaces` | Application | `src/BusinessForge.Application/Abstractions/Workspaces/IWorkspaceDirectoryPort.cs` | PROPOSED |
| IF-05 | `usersApi` (`listUsers`, `createUser`, `updateUserRole`, `deleteUser`) | `studio/features/users/users-api` | Studio Feature | `src/BusinessForge.Studio/src/features/users/users-api.ts` | PROPOSED |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
|---|---|---|---|---|---|---|
| FN-01 | `IRepositoryBindingPort` | `Task<ContractResult<RepositoryBinding>> BindAsync(WorkspaceProject project, RepositoryBindingRequest request, Guid administratorId, CancellationToken cancellationToken)` | `RepositoryBindingEndpoints` (`PROPOSED`) | `RepositoryBindingService` (chuyển sang PostgreSQL) | Ghi `repository_bindings` | `CancellationToken` |
| FN-02 | `IRepositoryBindingPort` | `Task<ContractResult<RepositoryBinding>> ResolveAsync(WorkspaceProject project, CancellationToken cancellationToken)` | `RepositoryBindingEndpoints` (`PROPOSED`), `RemoteReceiptVerifier` | `RepositoryBindingService` | Read-only | `CancellationToken` |
| FN-03 | `IWorkspaceDirectoryPort` (`PROPOSED`) | `Task<IReadOnlyList<WorkspaceSummary>> ListForUserAsync(Guid userId, CancellationToken ct)` | `WorkspaceEndpoints` (`PROPOSED`) | `EfWorkspaceDirectory` (`PROPOSED`) | Read-only | `CancellationToken` |
| FN-04 | `IWorkspaceDirectoryPort` (`PROPOSED`) | `Task<ContractResult<WorkspaceSummary>> CreateAsync(CreateWorkspaceCommand cmd, Guid adminUserId, CancellationToken ct)` | `WorkspaceEndpoints` (`PROPOSED`) | `EfWorkspaceDirectory` (`PROPOSED`) | Ghi `workspaces` + `workspace_memberships` | `CancellationToken` |

## Function call graph
```mermaid
flowchart TD
    UI_U["UsersAdminView (ST-04)"] --> API_U["UserEndpoints (/api/users)"]
    API_U --> ID["IdentityService + WorkspaceMembershipService"]
    UI_R["RepositoryConnectionsView (ST-05)"] --> API_R["RepositoryBindingEndpoints (PROPOSED)"]
    API_R --> PORT_R["IRepositoryBindingPort.BindAsync / ResolveAsync"]
    PORT_R --> EF_R["EfRepositoryBindingService (PROPOSED)"]
    UI_W["WorkspacesView (ST-03)"] --> API_W["WorkspaceEndpoints (PROPOSED)"]
    API_W --> PORT_W["IWorkspaceDirectoryPort (PROPOSED)"]
```

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
|---|---|---:|---|
| API | Application | YES | Minimal API gọi port Application |
| Application | Domain | YES | Port dùng `WorkspaceProject` và domain value types |
| Domain | Infrastructure | NO | Domain không phụ thuộc EF/Npgsql |
| Infrastructure | Application abstractions | YES | EF repository implement `IRepositoryBindingPort` / `IWorkspaceDirectoryPort` |

## Compile and contract checks
- Compile command: `dotnet build BusinessForge.slnx --configuration Release --no-restore -nodeReuse:false`
- Contract test project: `tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj`
- DI registration: `src/BusinessForge.ControlApi/Composition/ControlApiRoutes.cs:8-25`
- Runtime wiring entry point: `ControlApiRoutes.MapControlApiRoutes`
- Negative test proving invalid behavior is rejected: Viewer gọi `GET /api/users` → `403`; stale `ExpectedVersion` ở `PUT /api/projects/{projectId}/repository-binding` → `409`.
