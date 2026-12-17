# Backend Technical Specification — BF-RELEASE-01

## 1. Runtime and architecture context
- Target .NET project(s): `BusinessForge.ControlApi`, `BusinessForge.Application`
- Layer ownership: API (`ReleaseEndpoints`), GitHub (`MainPublisher`), Persistence (`ProjectReleaseStore`)
- Existing vertical slice to reuse: `GenerationEndpoints.cs`, `MainPublisher.cs:7-178`, `RemoteReceiptVerifier.cs`
- Existing package/generator/template: EF Core + Npgsql, Minimal APIs, `ProblemDetails`
- Architecture profile and version: BusinessForge ControlApi (.NET 10)
- Business IR / manifest revision SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`

## 2. API contract
| Operation ID | Method | Route | Actor/capability | Request schema | Response schema | Error responses |
|---|---|---|---|---|---|---|
| `Releases.List` (`PROPOSED`) | `GET` | `/api/projects/{projectId}/releases` | `RequireViewer` | Route `projectId` | `ProjectReleaseSummary[]` (`200`) | `401`, `403`, `404` |
| `Releases.Create` (`PROPOSED`) | `POST` | `/api/projects/{projectId}/releases` | `RequireEditor` | `{ versionTag, generationJobId, artifactId, notes? }` | `ProjectReleaseSummary` (`201`) | `400`, `401`, `403`, `404`, `409`, `422` |
| `Releases.Publish` (`PROPOSED`) | `POST` | `/api/projects/{projectId}/releases/{releaseId:guid}/publish` | `RequireAdmin` | `{ expectedVersion }` | `ProjectReleaseSummary` (`200`) | `401`, `403`, `404`, `409`, `422`, `503` |

## 3. Typed interfaces and functions
| Interface | Owning project/namespace | Exact method signature | Caller | Implementation | DI lifetime | Contract |
|---|---|---|---|---|---|---|
| `IMainPublisherPort` | `BusinessForge.Application.Abstractions.Git` | `CheckBaseAsync(...)`, `PushAsync(...)` | `ReleaseEndpoints` | `MainPublisher` | Scoped/Singleton | Fail-closed nếu lease/binding/evidence lệch |
| `IProjectReleaseStore` (`PROPOSED`) | `BusinessForge.ControlApi.Persistence` | `CreateCandidateAsync(...)`, `MarkPublishedAsync(...)` | `ReleaseEndpoints` | `ProjectReleaseStore` | Scoped | Kiểm `projectId` thuộc `workspaceId` |

## 4. Actual call graph
```mermaid
flowchart TD
    EP["ReleaseEndpoints.PublishAsync"] --> AUTH["WorkspaceAccessor + RequireAdmin"]
    AUTH --> LOAD["ProjectReleaseStore.GetAsync"]
    LOAD --> BIND["IRepositoryBindingPort.ResolveAsync"]
    BIND --> CHECK["MainPublisher.CheckBaseAsync"]
    CHECK --> PUSH["MainPublisher.PushAsync"]
    PUSH --> SAVE["ProjectReleaseStore.MarkPublishedAsync"]
```

| Edge | Caller method | Callee method | Boundary rule | Test |
|---|---|---|---|---|
| E-01 | `ReleaseEndpoints.Create` | `GenerationJobStore` | Job phải `Completed` và thuộc đúng `projectId` | `T-RL-01` |
| E-02 | `ReleaseEndpoints.Publish` | `MainPublisher.PushAsync` | Chỉ đánh dấu `Published` sau khi `RemotePublicationReceipt` hợp lệ | `T-RL-05` |

## 5. Data model and database effects
| Entity/table | Field | Type/nullability | Key/index/FK | Before | After | Migration |
|---|---|---|---|---|---|---|
| `project_releases` (`PROPOSED`) | `id, workspace_id, project_id, version_tag, revision_id, generation_job_id, artifact_id, artifact_sha256, status, published_commit_sha, published_at_utc, version` | `uuid PK, text NOT NULL, bigint` | Unique `(workspace_id, project_id, version_tag)` | Chưa có | Có bảng | EF Migration riêng |

- EF configuration owner: `BusinessForge.ControlApi/Persistence/`
- Migration candidate path: `src/BusinessForge.ControlApi/Persistence/Migrations/`
- Destructive operation: NONE.
- Upgrade and recovery test: Migrate trên PostgreSQL container thật.
- Never auto-apply destructive migrations.

## 6. Validation, authorization and transaction sequence
1. Resolve `workspace_id`, `actorUserId`, kiểm role (`RequireViewer`/`RequireEditor`/`RequireAdmin`).
2. Kiểm `projectId` thuộc `workspace_id`.
3. Khi tạo candidate: xác minh `generationJobId` `Completed`, `artifactId` tồn tại, `versionTag` chưa trùng.
4. Khi publish: kiểm `RepositoryBinding`, lease, quality evidence qua `MainPublisher.CheckBaseAsync` + `PushAsync`, rồi cập nhật `Published`.

## 7. Test-first specification
| Test ID | Type | Given | When | Expected result | Expected DB state | RED/GREEN evidence |
|---|---|---|---|---|---|---|
| T-RL-01 | Integration | Job đang `Running` hoặc `Failed` | `POST /api/projects/{id}/releases` | `422 Unprocessable Entity` | No row created | Pending Unit D1 |
| T-RL-02 | Integration | Release `Candidate` chưa có repo binding | `POST .../publish` (Admin) | `422`/`409`, báo thiếu binding | Status không đổi | Pending Unit D1 |
| T-RL-03 | Integration | Release `Candidate` có `expectedVersion` cũ | `POST .../publish` | `409 Conflict` | Status không đổi | Pending Unit D1 |
| T-RL-04 | Integration | Editor gọi `POST .../publish` | Gửi request | `403 Forbidden` | Unchanged | Pending Unit D1 |
| T-RL-05 | Integration | Release hợp lệ + bare git repo thật | Admin gọi `POST .../publish` | `200`, `status = Published`, có `publishedCommitSha` | Row updated `Published` | Pending Unit D1 |

## 8. Tool plan
| Stage | Tool | Exact command/tool | Expected output | Gate |
|---|---|---|---|---|
| Discovery | `git grep -n` | `git grep -n "MainPublisher" src/` | Verified existing publisher | discovery |
| Contract compile | `dotnet build` | `dotnet build BusinessForge.slnx -c Release --no-restore -nodeReuse:false` | 0 errors | contractCompile |
| RED/GREEN | `dotnet test` | `dotnet test tests/BusinessForge.ControlApi.Tests -c Release --no-restore --filter "FullyQualifiedName~Release"` | Fail then Pass | green |
| Architecture | `architecture-check.sh` | `bash scripts/quality/architecture-check.sh all` | Pass | architecture |
| Release | `verify.sh` | `bash scripts/verify.sh` | Pass | releaseBuild |

## 9. Generated/custom ownership
| Path/pattern | Owner | Generator/template | Hand-edit allowed? | Preservation test |
|---|---|---|---|---|
| `src/BusinessForge.ControlApi/Endpoints/ReleaseEndpoints.cs` | Handwritten (`PROPOSED`) | None | YES | `ControlApi.Tests` |

## 10. Observability and security
- Log fields: `workspaceId`, `projectId`, `releaseId`, `versionTag`, `generationJobId`, `publishedCommitSha`.
- Secret/PII exclusions: Không log GitHub installation token.
- Rate limits/timeouts: Timeout push qua `CancellationToken`.
- Audit events: `Release.Created`, `Release.Published`, `Release.PublishFailed`.
- Threat/abuse cases: Editor tự publish; tạo release từ job failed; giả mạo `Published` khi push thất bại.

## 11. Non-goals and unresolved questions
- Cần chốt: ngoài push Git (`MainPublisher`), có cần chế độ "Internal Artifact Sign-off" cho ZIP khi chưa bind Git hay không.
