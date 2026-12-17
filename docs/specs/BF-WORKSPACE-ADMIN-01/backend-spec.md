# Backend Technical Specification — BF-WORKSPACE-ADMIN-01

## 1. Runtime and architecture context
- Target .NET project(s): `BusinessForge.ControlApi`, `BusinessForge.Application`, `BusinessForge.Infrastructure`
- Layer ownership: API (`Endpoints`), Application (`Abstractions`), Infrastructure (`Persistence`)
- Existing vertical slice to reuse: `UserEndpoints.cs:28-163`, `SessionEndpoints.cs:28-44`, `RepositoryBindingService.cs:20-135`, `GitControlContracts.g.cs:11-15`
- Existing package/generator/template: EF Core + Npgsql, ASP.NET Core Minimal APIs, `ProblemDetails`
- Architecture profile and version: BusinessForge ControlApi (.NET 10)
- Business IR / manifest revision SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`

## 2. API contract
| Operation ID | Method | Route | Actor/capability | Request schema | Response schema | Error responses |
|---|---|---|---|---|---|---|
| `Users.List` (`EXISTING`) | `GET` | `/api/users` | `RequireAdmin` | Query none; workspace from JWT | `UserSummary[]` (`200`) | `401`, `403`, `404` |
| `Users.Create` (`EXISTING`) | `POST` | `/api/users` | `RequireAdmin` | `CreateUserRequest` (`Username`, `Password`, `Role`) | `UserSummary` (`201`) | `400`, `401`, `403`, `409` |
| `Users.UpdateRole` (`EXISTING`) | `PUT` | `/api/users/{userId}/role` | `RequireAdmin` | `RoleRequest` (`Role`) | `UserSummary` (`200`) | `400`, `401`, `403`, `404`, `500` |
| `Users.Delete` (`EXISTING` + hardening) | `DELETE` | `/api/users/{userId}` | `RequireAdmin` | Route `userId` | `{ message }` (`200`) | `401`, `403`, `404` (cross-workspace) |
| `Workspaces.List` (`PROPOSED`) | `GET` | `/api/workspaces` | Authenticated | None | `WorkspaceSummary[]` (`200`) | `401` |
| `Workspaces.Create` (`PROPOSED`) | `POST` | `/api/workspaces` | `RequireAdmin` | `{ name, slug, region, defaultTargetStack }` | `WorkspaceSummary` (`201`) | `400`, `401`, `403`, `409` |
| `Workspaces.Switch` (`PROPOSED`) | `POST` | `/api/workspaces/{workspaceId}/switch` | Authenticated member | Route `workspaceId` | `{ token, workspaceId, role }` (`200`) | `401`, `403`, `404` |
| `RepoBinding.Get` (`PROPOSED`) | `GET` | `/api/projects/{projectId}/repository-binding` | Viewer+ in workspace | Route `projectId` | `RepositoryBindingHttpResponse` (`200`) hoặc `404` | `401`, `403`, `404` |
| `RepoBinding.Put` (`PROPOSED`) | `PUT` | `/api/projects/{projectId}/repository-binding` | Editor/Admin in workspace | `RepositoryBindingRequest` (`ConnectionId`, `RepositoryId`, `ExpectedVersion`) | `RepositoryBindingHttpResponse` (`200`) | `400`, `401`, `403`, `404`, `409` |
| `RepoBinding.Delete` (`PROPOSED`) | `DELETE` | `/api/projects/{projectId}/repository-binding` | `RequireAdmin` | Route `projectId`, query/header `expectedVersion` | `204 No Content` | `401`, `403`, `404`, `409` |

## 3. Typed interfaces and functions
| Interface | Owning project/namespace | Exact method signature | Caller | Implementation | DI lifetime | Contract |
|---|---|---|---|---|---|---|
| `IRepositoryBindingPort` | `BusinessForge.Application.Abstractions.Git` | `BindAsync(WorkspaceProject, RepositoryBindingRequest, Guid, CancellationToken)` | `RepositoryBindingEndpoints` | `RepositoryBindingService` | Scoped | Kiểm project + concurrency `ExpectedVersion` |
| `IRepositoryBindingPort` | `BusinessForge.Application.Abstractions.Git` | `ResolveAsync(WorkspaceProject, CancellationToken)` | `RepositoryBindingEndpoints` | `RepositoryBindingService` | Scoped | Trả `NotFound` nếu chưa cấu hình |
| `IWorkspaceDirectoryPort` (`PROPOSED`) | `BusinessForge.Application.Abstractions.Workspaces` | `ListForUserAsync(Guid userId, CancellationToken ct)` | `WorkspaceEndpoints` | `EfWorkspaceDirectory` | Scoped | Lọc theo membership của user |

## 4. Actual call graph
```mermaid
flowchart TD
    UI["Studio UsersAdminView / WorkspacesView / RepoView"] --> API["UserEndpoints / WorkspaceEndpoints / RepositoryBindingEndpoints"]
    API --> AUTH["WorkspaceAccessor + PolicyClaims.RequireAdmin"]
    AUTH --> PORT["IdentityService / IWorkspaceDirectoryPort / IRepositoryBindingPort"]
    PORT --> DB["MetadataDbContext / FileUserStore"]
```

| Edge | Caller method | Callee method | Boundary rule | Test |
|---|---|---|---|---|
| E-01 | `UserEndpoints` (`DELETE`) | `IdentityService.LoadUserByIdAsync` + `DeleteUserAsync` | Kiểm `user.WorkspaceId == workspaceId` trước khi xóa | `T-WA-03` |
| E-02 | `RepositoryBindingEndpoints` (`PUT`) | `IRepositoryBindingPort.BindAsync` | Kiểm project thuộc workspace; `409` khi `ExpectedVersion` lệch | `T-WA-06` |

## 5. Data model and database effects
| Entity/table | Field | Type/nullability | Key/index/FK | Before | After | Migration |
|---|---|---|---|---|---|---|
| `workspaces` (`PROPOSED`) | `id, name, slug, region, default_target_stack, status, created_at_utc` | `uuid PK, text NOT NULL, unique slug` | Unique `(slug)` | Không có bảng | Có bảng + seed default workspace | EF Migration riêng, review trước khi apply |
| `repository_bindings` (`PROPOSED`) | `workspace_id, project_id, connection_id, repository_id, display_name, origin, main_ref, version` | `uuid, text, uuid, bigint, text, text, text, bigint` | PK `(workspace_id, project_id)` | `ConcurrentDictionary` trong `RepositoryBindingService.cs:26` | PostgreSQL table | EF Migration riêng, review trước khi apply |

- EF configuration owner: `BusinessForge.Infrastructure/Persistence/`
- Migration candidate path: `src/BusinessForge.Infrastructure/Persistence/Migrations/`
- Destructive operation: NONE (additive tables only).
- Upgrade and recovery test: Áp migration lên PostgreSQL container trống và DB đã có project/user hiện hành.
- Never auto-apply destructive migrations.

## 6. Validation, authorization and transaction sequence
1. Xác thực JWT và đọc `userId`, `workspace_id`, `role` qua `WorkspaceAccessor`.
2. Kiểm tra policy (`RequireAdmin`, `RequireEditor` hoặc membership).
3. Kiểm tra target thuộc `workspace_id` hiện tại (nếu khác → `404`).
4. Validate input và `ExpectedVersion` (nếu lệch → `409 ProblemDetails`).
5. Thực thi trong transaction EF Core và commit.

## 7. Test-first specification
| Test ID | Type | Given | When | Expected result | Expected DB state | RED/GREEN evidence |
|---|---|---|---|---|---|---|
| T-WA-01 | Integration | Admin + Viewer trong workspace A | Viewer gọi `GET /api/users` | `403 Forbidden` | Unchanged | Pending Unit A1 |
| T-WA-02 | Integration | Admin trong workspace A | `POST /api/users` → `PUT /api/users/{id}/role` | `201` rồi `200`, role cập nhật ở cả membership | Updated row | Pending Unit A1 |
| T-WA-03 | Integration | User B thuộc workspace B | Admin A gọi `DELETE /api/users/{userB}` | `404 Not Found` | User B còn nguyên | Pending Unit A1 |
| T-WA-04 | Integration | User có membership A và B | `POST /api/workspaces/{B}/switch` | Token mới có `workspace_id = B` | Unchanged | Pending Unit A2 |
| T-WA-05 | Integration | Project chưa bind | `PUT /api/projects/{id}/repository-binding` (`ExpectedVersion = null`) | `200`, `Version = 1` | 1 binding row | Pending Unit A3 |
| T-WA-06 | Integration | Project đang có `Version = 1` | `PUT` với `ExpectedVersion = 0` | `409 Conflict` | `Version` giữ nguyên 1 | Pending Unit A3 |

## 8. Tool plan
| Stage | Tool | Exact command/tool | Expected output | Gate |
|---|---|---|---|---|
| Discovery | `git grep -n` | `git grep -n "api/users" src/` | Verified endpoints | discovery |
| Package docs | Context7 / repo docs | Existing `.NET 10` / `EF Core` docs | No new packages | reuse |
| Contract compile | `dotnet build` | `dotnet build BusinessForge.slnx -c Release --no-restore -nodeReuse:false` | 0 errors | contractCompile |
| RED/GREEN | `dotnet test` | `dotnet test tests/BusinessForge.ControlApi.Tests -c Release --no-restore --filter UserEndpoints\|Workspace\|RepositoryBinding` | Fail then Pass | green |
| Architecture | `architecture-check.sh` | `bash scripts/quality/architecture-check.sh all` | Pass | architecture |
| Release | `verify.sh` | `bash scripts/verify.sh` | Pass | releaseBuild |

## 9. Generated/custom ownership
| Path/pattern | Owner | Generator/template | Hand-edit allowed? | Preservation test |
|---|---|---|---|---|
| `src/BusinessForge.ControlApi/Generated/GitHub/GitControlContracts.g.cs` | Generated | ModelGen/GitControlContracts | NO | `verify.sh` |
| `src/BusinessForge.ControlApi/Endpoints/*.cs` | Handwritten | None | YES | `ControlApi.Tests` |

## 10. Observability and security
- Log fields: `workspaceId`, `actorUserId`, `targetUserId` / `projectId`, `action`, `statusCode`.
- Secret/PII exclusions: Không log password, JWT token, hoặc GitHub secret token.
- Rate limits/timeouts: Request cancellation qua `CancellationToken` trên mọi async DB call.
- Audit events: User role changed/deleted, workspace created, repository binding updated.
- Threat/abuse cases: Cross-workspace user deletion (`DELETE /api/users/{userId}`), self-demotion/self-delete của Admin cuối cùng, stale overwrite repository binding.

## 11. Non-goals and unresolved questions
- MFA enrollment chưa có backend flow; chỉ giữ status thật nếu backend chưa cung cấp trường MFA.
- Cần duyệt các endpoint `PROPOSED` cho `ST-03` và `ST-05` trước khi vào GIAI ĐOẠN 2.
