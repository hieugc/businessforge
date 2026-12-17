# Backend Technical Specification — BF-GENERATED-APP-DESIGNER-01

## 1. Runtime and architecture context
- Target .NET project(s): `BusinessForge.Domain`, `BusinessForge.ModelGen`, `BusinessForge.ControlApi`
- Layer ownership: Domain (Business IR `uiDesign` `PROPOSED`), ModelGen (frontend templates), API (`ProjectEndpoints`, `GenerationEndpoints`)
- Existing vertical slice to reuse: `ProjectEndpoints.cs:165-270` (`/revisions/validate`, `/revisions`), `GenerationEndpoints.cs:32-144`
- Existing package/generator/template: ModelGen + Scriban/templates + Minimal APIs
- Architecture profile and version: `modular-monolith-clean-ddd-vslice` (`1.0.0`)
- Business IR / manifest revision SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a`

## 2. API contract
| Operation ID | Method | Route | Actor/capability | Request schema | Response schema | Error responses |
|---|---|---|---|---|---|---|
| `Revisions.Validate` (`EXISTING` + `uiDesign` rules) | `POST` | `/api/projects/{projectId}/revisions/validate` | `RequireEditor` | Business IR JSON gồm `uiDesign` | `{ valid, diagnostics }` (`200`/`422`) | `401`, `403`, `404`, `422` |
| `Revisions.Commit` (`EXISTING`) | `POST` | `/api/projects/{projectId}/revisions` | `RequireEditor` | `baseRevisionId` + Business IR JSON | `ProjectRevision` (`201`) | `401`, `403`, `404`, `409`, `422` |
| `Generation.Enqueue` (`EXISTING`) | `POST` | `/api/projects/{projectId}/generation-jobs` | `RequireEditor` | `revisionId` + `manifestSha256` | `GenerationJob` (`202`) | `401`, `403`, `404`, `409`, `422` |

Không thêm endpoint riêng cho page/form/table/theme draft — toàn bộ đi qua canonical revision API hiện có.

## 3. Typed interfaces and functions
| Interface | Owning project/namespace | Exact method signature | Caller | Implementation | DI lifetime | Contract |
|---|---|---|---|---|---|---|
| `BusinessDefinition` (`EXISTING` + `UiDesign`) | `BusinessForge.Domain` | Property `UiDesignMetadata? UiDesign` (`PROPOSED`) | `BusinessIrValidator`, `ModelGen` | `BusinessDefinition` | Value/DTO | Optional, backward-compatible |

## 4. Actual call graph
```mermaid
flowchart TD
    EP_V["ProjectEndpoints.ValidateRevision"] --> VAL["BusinessIrValidator.Validate (gồm UiDesign cross-check)"]
    EP_C["ProjectEndpoints.CommitRevision"] --> STORE["ProjectRevisionStore.AppendAsync"]
    GEN["GenerationEndpoints.Enqueue"] --> COMP["ModelGen Frontend Emitter (đọc UiDesign)"]
```

| Edge | Caller method | Callee method | Boundary rule | Test |
|---|---|---|---|---|
| E-01 | `BusinessIrValidator` | `UiDesignValidator` (`PROPOSED`) | Kiểm tra mọi field/operation/slot trong `UiDesign` tồn tại trong `Entities`/`Features`/`Grants` | `GAD-T03` |
| E-02 | `ModelGen Frontend Emitter` | `templates/frontend/*` | Bảo toàn `extensionRegistry.ts` custom slots | `GAD-T02` |

## 5. Data model and database effects
| Entity/table | Field | Type/nullability | Key/index/FK | Before | After | Migration |
|---|---|---|---|---|---|---|
| `project_revisions` (`EXISTING`) | `manifest_json` | `jsonb / text` | PK `(id)` | Không có `uiDesign` | Chứa optional `uiDesign` | Không cần migration DB |

- EF configuration owner: `BusinessForge.Infrastructure/Persistence/Projects/`
- Migration candidate path: Không cần migration mới.
- Destructive operation: NONE.
- Upgrade and recovery test: Manifest cũ không có `uiDesign` vẫn validate và generate như cũ.
- Never auto-apply destructive migrations.

## 6. Validation, authorization and transaction sequence
1. Resolve `workspace_id`, kiểm `RequireEditor` cho validate/commit/enqueue.
2. Validate Business IR + cross-check `uiDesign` với `Entities`/`Features`/`Permissions`.
3. Commit immutable `ProjectRevision` với optimistic `baseRevisionId`.
4. Generation job đọc đúng `revisionId` + `manifestSha256` đã pin.

## 7. Test-first specification
| Test ID | Type | Given | When | Expected result | Expected DB state | RED/GREEN evidence |
|---|---|---|---|---|---|---|
| GAD-T01 | Unit | Entity chỉ có `List` | `planGeneratedAppScreens` + ModelGen emit | Không có Create button/route | Unchanged | Existing + extend |
| GAD-T02 | Unit | Custom slot `crm.leads.summary` | Regenerate app | Custom bytes preserved | Unchanged | Existing + extend |
| GAD-T03 | Integration | `AP-04` trỏ field `nonExistentField` | `POST /revisions/validate` | `422 Unprocessable Entity` | Unchanged | Pending Unit C2 |
| GAD-T04 | Integration | `AP-06` token contrast < 4.5:1 | `POST /revisions/validate` | `422` contrast error | Unchanged | Pending Unit C3 |
| GAD-T05 | E2E | `AP-03/04/06` đã commit | Chạy generation job và kiểm artifact | Output phản ánh cấu hình mới | Job `Completed` | Pending Unit C2/C3 |

## 8. Tool plan
| Stage | Tool | Exact command/tool | Expected output | Gate |
|---|---|---|---|---|
| Discovery | `git grep -n` | `git grep -n "generated-app-designer" src/` | Verified planner & templates | discovery |
| Contract compile | `dotnet build` | `dotnet build BusinessForge.slnx -c Release --no-restore -nodeReuse:false` | 0 errors | contractCompile |
| RED/GREEN | `dotnet test` + `studio-tests.sh` | `bash scripts/quality/studio-tests.sh generated-app` | Fail then Pass | green |
| Architecture | `architecture-check.sh` | `bash scripts/quality/architecture-check.sh all` | Pass | architecture |
| Release | `verify.sh` | `bash scripts/verify.sh` | Pass | releaseBuild |

## 9. Generated/custom ownership
| Path/pattern | Owner | Generator/template | Hand-edit allowed? | Preservation test |
|---|---|---|---|---|
| `src/BusinessForge.ModelGen/templates/frontend/*` | Template | ModelGen | YES (qua spec) | `GAD-T01`, `GAD-T02` |
| Generated `extensionRegistry.ts` | Custom | ModelGen stub | YES (custom user code) | `GAD-T02` |

## 10. Observability and security
- Log fields: `workspaceId`, `projectId`, `revisionId`, `jobId`.
- Secret/PII exclusions: Không đưa token vào generated `tokens.css` hay `uiDesign`.
- Rate limits/timeouts: `CancellationToken` trên mọi endpoint.
- Audit events: Revision committed, Generation enqueued.
- Threat/abuse cases: Bypass permission grants bằng cách gắn action trong `AP-08` khi Business IR không có grant tương ứng (bị `UiDesignValidator` chặn `422`).

## 11. Non-goals and unresolved questions
- Không tạo compiler thứ hai hoặc schema draft riêng ngoài Business IR.
