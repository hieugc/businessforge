# Backend Technical Specification — BF-DESIGN-TOOLS-01

## 1. Runtime and architecture context
- Target .NET project(s): `BusinessForge.ControlApi`, `BusinessForge.Domain`, `BusinessForge.Application`
- Layer ownership: Domain (`ArchitectureProfileCatalog`), API (`ProjectEndpoints`, `FlowEndpoints`, `ArchitectureProfileEndpoints`)
- Existing vertical slice to reuse: `ProjectEndpoints.cs:165-390`, `FlowEndpoints.cs:11-98`, `GenerationEndpoints.cs:37,50`
- Existing package/generator/template: Minimal APIs, `ProblemDetails`, `Stateless` (lifecycle), `IFlowRuntimeExecutor` (flow)
- Architecture profile and version: `modular-monolith-clean-ddd-vslice` (`1.0.0`)
- Business IR / manifest revision SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`

## 2. API contract
| Operation ID | Method | Route | Actor/capability | Request schema | Response schema | Error responses |
|---|---|---|---|---|---|---|
| `Revisions.Validate` (`EXISTING`) | `POST` | `/api/projects/{projectId}/revisions/validate` | `RequireEditor` | Business IR JSON (`workflows`, `businessFlows`, ...) | `{ valid, diagnostics }` (`200`/`422`) | `401`, `403`, `404`, `422` |
| `Revisions.Commit` (`EXISTING`) | `POST` | `/api/projects/{projectId}/revisions` | `RequireEditor` | `baseRevisionId` + Business IR JSON | `ProjectRevision` (`201`) | `401`, `403`, `404`, `409`, `422` |
| `Flows.Validate` (`EXISTING`) | `POST` | `/api/projects/{projectId}/flows/validate` | `RequireEditor` | `FlowDraftRequest` | `{ valid, projectId, diagnostics }` (`200`/`422`) | `400`, `401`, `403`, `404`, `422` |
| `Flows.Simulate` (`EXISTING`) | `POST` | `/api/projects/{projectId}/flows/simulate` | `RequireEditor` | `FlowSimulateRequest` | `{ status, trace, branchTaken }` (`200`/`422`) | `400`, `401`, `403`, `404`, `422` |
| `Profiles.List` (`PROPOSED`) | `GET` | `/api/architecture-profiles` | `RequireViewer` | None | `ArchitectureProfileDescriptor[]` (`200`) | `401`, `403` |
| `ProjectSettings.Get` (`EXISTING`) | `GET` | `/api/projects/{projectId}/settings` | `RequireViewer` | Route `projectId` | `ProjectSettings` (`200`) | `401`, `403`, `404` |
| `ProjectSettings.Put` (`EXISTING` + validate profile) | `PUT` | `/api/projects/{projectId}/settings` | `RequireEditor` | `ProjectSettings` (`architectureProfileId`, `architectureProfileVersion`) | `ProjectSettings` (`200`) | `400`, `401`, `403`, `404`, `422` |

## 3. Typed interfaces and functions
| Interface | Owning project/namespace | Exact method signature | Caller | Implementation | DI lifetime | Contract |
|---|---|---|---|---|---|---|
| `ArchitectureProfileCatalog` | `BusinessForge.Domain.ArchitectureProfiles` | `Resolve(string id, string version)` & `ListAll()` (`PROPOSED`) | `ArchitectureProfileEndpoints`, `ProjectEndpoints` | `ArchitectureProfileCatalog` | Singleton | Throw/return error nếu không tìm thấy |

## 4. Actual call graph
```mermaid
flowchart TD
    EP_P["ArchitectureProfileEndpoints.List"] --> CAT["ArchitectureProfileCatalog.ListAll"]
    EP_S["ProjectEndpoints.PutSettings"] --> CAT_R["ArchitectureProfileCatalog.Resolve"]
    EP_S --> REG["ProjectRegistry.UpdateSettingsAsync"]
```

| Edge | Caller method | Callee method | Boundary rule | Test |
|---|---|---|---|---|
| E-01 | `ProjectEndpoints` (`PUT /settings`) | `ArchitectureProfileCatalog.Resolve` | Reject unknown profile ID/version trước khi lưu settings | `T-DT-05` |

## 5. Data model and database effects
| Entity/table | Field | Type/nullability | Key/index/FK | Before | After | Migration |
|---|---|---|---|---|---|---|
| `project_settings` (`EXISTING`) | `architecture_profile_id, architecture_profile_version` | `text` | PK `(workspace_id, project_id)` | Không kiểm catalog khi `PUT` | Validate qua `ArchitectureProfileCatalog` | Không cần migration |

- EF configuration owner: `BusinessForge.Infrastructure/Persistence/Projects/`
- Migration candidate path: Không cần migration mới.
- Destructive operation: NONE.
- Upgrade and recovery test: `ControlApi.Tests` hiện có.
- Never auto-apply destructive migrations.

## 6. Validation, authorization and transaction sequence
1. Resolve `workspace_id`, kiểm role (`RequireViewer` / `RequireEditor`).
2. Kiểm `projectId` thuộc `workspace_id`.
3. Validate Business IR (`workflows`/`businessFlows`) hoặc `ArchitectureProfileCatalog.Resolve`.
4. Commit revision hoặc lưu settings.

## 7. Test-first specification
| Test ID | Type | Given | When | Expected result | Expected DB state | RED/GREEN evidence |
|---|---|---|---|---|---|---|
| T-DT-01 | Integration | Manifest có entity `Order` | `POST /revisions` thêm `workflows` hợp lệ | `201 Created`, revision mới lưu `workflows` | 1 revision mới | Pending Unit B1 |
| T-DT-02 | Integration | Workflow trỏ `toState` không tồn tại | `POST /revisions/validate` | `422 Unprocessable Entity` | Unchanged | Pending Unit B1 |
| T-DT-03 | E2E | Project có sẵn | Mở `ST-12` từ nav, simulate `If` và save | Trace đúng, `businessFlows` giữ sau reload | 1 revision mới | Pending Unit B2 |
| T-DT-04 | Integration | `ArchitectureProfileCatalog` | `GET /api/architecture-profiles` | `200` trả danh sách profile thật | Unchanged | Pending Unit B3 |
| T-DT-05 | Integration | Profile lạ `unknown-profile` | Editor gọi `PUT /api/projects/{id}/settings` | `400`/`422`, settings không đổi | Unchanged | Pending Unit B3 |

## 8. Tool plan
| Stage | Tool | Exact command/tool | Expected output | Gate |
|---|---|---|---|---|
| Discovery | `git grep -n` | `git grep -n "ArchitectureProfileCatalog" src/` | Verified catalog | discovery |
| Contract compile | `dotnet build` | `dotnet build BusinessForge.slnx -c Release --no-restore -nodeReuse:false` | 0 errors | contractCompile |
| RED/GREEN | `dotnet test` | `dotnet test tests/BusinessForge.ControlApi.Tests -c Release --no-restore --filter "FullyQualifiedName~Flow\|ArchitectureProfile\|ProjectSettings"` | Fail then Pass | green |
| Architecture | `architecture-check.sh` | `bash scripts/quality/architecture-check.sh all` | Pass | architecture |
| Release | `verify.sh` | `bash scripts/verify.sh` | Pass | releaseBuild |

## 9. Generated/custom ownership
| Path/pattern | Owner | Generator/template | Hand-edit allowed? | Preservation test |
|---|---|---|---|---|
| `src/BusinessForge.Domain/ArchitectureProfiles/*` | Handwritten | None | YES (read-only API) | `Engine.Tests` |

## 10. Observability and security
- Log fields: `workspaceId`, `projectId`, `revisionId`, `architectureProfileId`.
- Secret/PII exclusions: Không log payload nhạy cảm.
- Rate limits/timeouts: `CancellationToken` cho mọi async endpoint.
- Audit events: Revision committed, Project settings updated.
- Threat/abuse cases: Viewer gọi `flows/simulate` hoặc `PUT /settings`; gửi `architectureProfileId` không hợp lệ gây lỗi lúc generation.

## 11. Non-goals and unresolved questions
- Không gộp `workflows` và `businessFlows` vào chung một model.
