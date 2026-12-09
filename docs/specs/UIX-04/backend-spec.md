# Backend Technical Specification — UIX-04

## 1. Runtime and architecture context
- Target: existing `BusinessForge.ControlApi` endpoints, `BusinessForge.Application` project contracts, and `BusinessForge.Infrastructure` file registry; no backend code change in this UI pilot.
- Reuse: current ASP.NET Core minimal API, identity and authorization policies. No new generator, package, database or transport.
- Architecture profile: current BusinessForge five-layer platform; this Studio shell slice is not a generated product.
- Baseline: `9eb1393c18554b92ee12ab23794dc9f49a19a2ef`; project create seeds current v1 manifest. No revision or Business IR schema change.

## 2. API contract
| Operation ID | Method | Route | Actor/capability | Request schema | Response schema | Error responses |
| --- | --- | --- | --- | --- | --- | --- |
| UIX04-API01 | POST | `/api/auth/login` | Anonymous credential submission | `LoginRequest(string Username,string Password)` | `200 LoginResponse(token,user)` | `401` for invalid credentials/disabled user; browser uses generic text |
| UIX04-API02 | GET | `/api/auth/me` | Authenticated | Bearer, no body | `200 {userId,workspaceId,role}` | `401` |
| UIX04-API03 | GET | `/api/projects` | `RequireViewer` | Bearer, no body | `200 ProjectSummary[]` | `401/403` or server failure |
| UIX04-API04 | POST | `/api/projects` | `RequireEditor` | `CreateProjectRequest(Slug,Name,Description?)` | `201 ProjectSummary` | `400 {error}` invalid; `409 {error}` duplicate; `401/403` denied |

No ETag, pagination, new idempotency key or ProblemDetails schema is declared for these routes. Match the existing response shapes. Propagate existing cancellation; a browser abort does not prove a write was undone. Server policy resolves actor/workspace from authenticated identity, never request body.

## 3. Typed interfaces and functions
| Interface | Owning project/namespace | Exact method signature | Caller | Implementation | DI lifetime | Contract |
| --- | --- | --- | --- | --- | --- | --- |
| `TokenService` | ControlApi Auth Services | `Task<string> GenerateTokenAsync(User user, CancellationToken ct)` | Login delegate | Existing token issuer | Singleton | Supply signed token to active authenticated user |
| `ProjectRegistry` | Infrastructure Persistence Projects | `Task<IReadOnlyList<ProjectSummary>> ListAsync(Guid workspaceId, CancellationToken cancellationToken = default)` | Scoped list delegate | Local workspace layout | Singleton | Lists this workspace only |
| `ProjectRegistry` | Same | `Task<ProjectSummary> CreateAsync(Guid workspaceId, CreateProjectRequest request, CancellationToken cancellationToken = default)` | Scoped create delegate | Validates and holds gate before file writes | Singleton | Exactly one valid scoped project; duplicate rejected |

No new interface or DI wiring. [Interface contract](interface-contract.md) carries exact frontend caller signatures.

## 4. Actual call graph
~~~mermaid
flowchart TD
    LOGIN[AuthEndpoints login delegate] --> STORE[File user store lookup]
    LOGIN --> VERIFY[FileUserPasswordStore.VerifyHashedPassword]
    LOGIN --> TOK[TokenService.GenerateTokenAsync]
    PROJ[ProjectEndpoints mapped project delegates] --> POLICY[RequireViewer or RequireEditor]
    PROJ --> WS[WorkspaceAccessor.GetRequiredWorkspaceId]
    WS --> REG[ProjectRegistry.ListAsync / CreateAsync]
    REG --> FILE[Workspace manifest, settings, registry]
~~~

| Edge | Caller method | Callee method | Boundary rule | Test |
| --- | --- | --- | --- | --- |
| UIX04-E01 | Login route delegate | `VerifyHashedPassword` then `GenerateTokenAsync` | Inactive/invalid users denied; no token logged | UIX04-T01 |
| UIX04-E02 | Mapped project GET/POST | `GetRequiredWorkspaceId` then registry | Authenticated server workspace only | UIX04-T02/T03/T04 |

## 5. Data model and database effects
| Entity/table | Field | Type/nullability | Key/index/FK | Before | After | Migration |
| --- | --- | --- | --- | --- | --- | --- |
| Workspace registration/manifest/settings files | project ID, name, description | stable string slug; request description optional | scoped slug uniqueness; no SQL FK | absent for new project | one registration and scaffold files after successful create | none |
| PostgreSQL business or metadata tables | None in slice | No new fields | No schema change | unchanged | unchanged | none |

- EF configuration owner: not involved. Migration candidate: none. Destructive operation: none.
- Recovery test: verify cancellation/validation and duplicate do not replace the existing project fixture. Test reads may initialize workspace-local state; assert no new project mutation on denied/invalid paths.

## 6. Validation, authorization and transaction sequence
Existing login validates fields, looks up active user, verifies password hash and issues token. For project POST, policy gates Editor+, resolve workspace, validate slug/name/description, acquire registry lock, reject duplicate, then use the existing guarded file writes. This is not an EF transaction. No new outbox or event. Retain typed scope and avoid automatic retries on writes.

## 7. Test-first specification
| Test ID | Type | Given | When | Expected result | Expected DB state | RED/GREEN evidence |
| --- | --- | --- | --- | --- | --- | --- |
| UIX04-T01 | Contract | Invalid credentials or invalid identity response | Sign in | No valid app session | unchanged | Existing contract; new UI evidence pending |
| UIX04-T02 | Integration | Projects in A and B | List as A | Only A records | no project mutation | Target isolated workspace fixture |
| UIX04-T03 | Authorization | Viewer token | POST project | `403` | unchanged | Candidate receipt pending |
| UIX04-T04 | Validation/concurrency | Invalid or repeated slug | POST | `400/409`, no overwrite | unchanged | Compare files before/after |
| UIX04-T05 | Browser and persistence | Editor + fresh slug | Submit, refresh | Authorized project shown | exactly one scoped registration | Candidate receipt pending |

## 8. Tool plan
| Stage | Tool | Exact command/tool | Expected output | Gate |
| --- | --- | --- | --- | --- |
| Discovery | Git | `git grep -n 'MapProjectEndpoints' -- src tests` | Actual route owner | discovery |
| Package docs | Repo policy | Existing dependencies only | No new package | reuse |
| Contract compile | .NET | `dotnet build src/BusinessForge.ControlApi -c Release` | Build pass | contractCompile |
| RED | Playwright fixture | Proposed browser path in [test spec](test-spec.md) | Intended pre-implementation assertion failure | red |
| GREEN | .NET and browser | Existing scoped commands in [test spec](test-spec.md) | Candidate receipts | green |
| Architecture | Existing gate | `bash scripts/quality/architecture-check.sh backend` | Existing boundaries preserved | architecture |
| Release | Existing verifier | `bash scripts/verify.sh` | Verified candidate build/test only | releaseBuild |

## 9. Generated/custom ownership
| Path/pattern | Owner | Generator/template | Hand-edit allowed? | Preservation test |
| --- | --- | --- | --- | --- |
| Existing API/routes/contracts | Handwritten, backend owners | None | Not in this approved proposal scope | Diff excludes backend |
| Workspace files/user identity | Runtime, scoped owner | Registry/identity service | No real-user data edits | Disposable fixture only |
| Generated sources | Generator | Existing ModelGen | No | Diff excludes generated |

## 10. Observability and security
- Log route/HTTP status/correlation and approved diagnostic metadata only. Never include token, password hash, credential payload, workspace path, or real user identifiers in handoff evidence.
- Existing rate limits/timeouts/auth policies not redesigned here; no promise of new throttling/audit.
- Prevent enumeration or tenant bypass: UI hides unavailable actions, backend independently denies unauthorized requests.

## 11. Non-goals and unresolved questions
No endpoint, database, schema, transaction, security-policy or error-shape change. Any contract discrepancy is an approval blocker, not permission to invent a fix.
