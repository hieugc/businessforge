# Backend Technical Specification — BF-SPEC-PILOT-LIB-01

## 1. Runtime and architecture context

Proposed: `Library.Api`, `Library.Application`, `Library.Domain`, `Library.Infrastructure` under the extracted standalone root. Profile `modular-monolith-clean-ddd-vslice` `1.0.0` exists at the baseline. Manifest/IR revision SHA and emitted routes remain unverified. Existing `CrmLeadCrudBinding` and framework conventions inform discovery. See [observed paths](OBSERVATIONS.md) and [reuse decision](reuse-decision.md).

## 2. API contract

| ID / OpenAPI operationId | Method and route | Actor | Request | Response | Errors |
| --- | --- | --- | --- | --- | --- |
| `OP-LIB-01` / `createBook` | `POST /api/books` | Editor with `LIB.BOOKS.CREATE` | `Content-Type: application/json`, one object member `title` | `201`, `Location: /api/books/{id}`, `{ "id": "<uuid>", "title": "Audit Field Guide" }` | `401 AUTH_REQUIRED`, `403 BOOK_CREATE_FORBIDDEN`, `400 BOOK_BODY_INVALID`, `400 BOOK_TITLE_INVALID`, `415 BOOK_CONTENT_TYPE_UNSUPPORTED`, `503 BOOK_STORE_UNAVAILABLE` |
| `OP-LIB-02` / `readBook` | `GET /api/books/{id}` | Editor or Viewer with `LIB.BOOKS.READ` | UUID path parameter, no body | `200`, `Cache-Control: no-store`, same `BookView` response | `401 AUTH_REQUIRED`, `403 BOOK_READ_FORBIDDEN` for authenticated subjects outside the granted roles, `404 BOOK_NOT_FOUND` for malformed, missing or out-of-scope UUID, `503 BOOK_STORE_UNAVAILABLE` |

Require the fixture application's authenticated session configured through its approved auth provider. Extract actor, workspace and role from verified principal/membership. Never accept them from the request body or unverified headers. For POST, missing or unsupported content type produces `415` after auth. Authenticated and permitted JSON with malformed body, non-object payload, duplicate members or extra members yields `BOOK_BODY_INVALID`. Missing, null, non-string, malformed Unicode or invalid normalized title yields `BOOK_TITLE_INVALID` when the body otherwise has valid object shape. A malformed UUID after auth yields the same safe `404` shape. Limit success representation to `id` and `title`. Each application error uses `application/problem+json` with `type: about:blank`, `title` as the status phrase, `status`, extension `code`, and `errors.title` as a non-empty message array on title failures. Return a trace ID extension for correlation. App request cancellation propagates through the use case; failed response delivery does not prove rollback. No page/ETag/preconditions for a single read or create. No automatic write retry. Reuse the approved starter host timeout; record it from the candidate before execution.

## 3. Typed interfaces and functions

The exact declarations, nullable results and ownership are in [the interface contract](interface-contract.md). `IBookUseCases` and `IBookStore` are scoped. `FN-LIB-01` validates input before changing state and sends `BookView` only after the store confirms the commit. `FN-LIB-02` produces a scoped `BookView` or null. A precommit DB exception aborts the insert, and ambiguous commit outcomes require fixture inspection before retry.

## 4. Actual call graph

Proposed edges until an emitted Library candidate can be inspected.

| Edge | Caller | Callee | Rule | Test |
| --- | --- | --- | --- | --- |
| `E-LIB-01` | `BookEndpoints.CreateAsync` | `BookUseCases.CreateAsync` | Require verified Editor then parse shape | `T-LIB-01`, `T-LIB-02`, `T-LIB-03`, `T-LIB-04` |
| `E-LIB-02` | `BookUseCases.CreateAsync` | `Book.Create` then `EfBookStore.InsertAsync` through `IBookStore` | Validate title first and await commit | `T-LIB-01`, `T-LIB-03` |
| `E-LIB-03` | `BookEndpoints.ReadAsync` | `BookUseCases.ReadAsync` then `EfBookStore.FindAsync` through `IBookStore` | Verify permission and scope, project only safe fields | `T-LIB-01`, `T-LIB-04` |

## 5. Data model and database effects

`DB-LIB-01`, proposed `public.books` on disposable PostgreSQL.

| Field | PostgreSQL type | Key / constraint | Before | After `UC-LIB-01` |
| --- | --- | --- | --- | --- |
| `id` | `uuid NOT NULL` | Primary key | Fixture empty | Server allocated UUID |
| `workspace_id` | `uuid NOT NULL` | Scope column, no fixture FK | Fixture empty | Workspace A `11111111-1111-4111-8111-111111111111` |
| `title` | `varchar(120) NOT NULL` | No unique constraint | Fixture empty | `Audit Field Guide` |

`BookEntityConfiguration` owns EF mapping. Proposed migration `InitialLibrary` under `src/Library.Infrastructure/Migrations`, authoring via EF tooling, independent migration review before execution. It creates a table in the empty fixture. It does not drop or alter an existing table. Test migration from an empty disposable database and verify expected columns/types before running acceptance. Discard the disposable fixture on failure after collecting evidence. Recreate with a fresh database identity per independent test. Existing shared app data is outside this scope.

## 6. Validation, authorization and transaction sequence

1. Authenticate, resolve trusted actor/workspace and evaluate the operation grant before reading the body or resolving a Book.
2. Validate content type and shape. The use case validates title under `R-LIB-02`; create assigns a UUID only for valid input.
3. Call the persistence port once. A successful `SaveChangesAsync` encloses the single insert in the database write transaction. Map to `201` after commit.
4. For GET, apply the workspace predicate to the query and return safe `404` on miss. In tests, read table state through an independent connection.

## 7. Test-first specification

| Test ID | Layer | Expected result | Expected DB effect | Evidence |
| --- | --- | --- | --- | --- |
| `T-LIB-01` | Browser / HTTP / SQL | Real `201`, then GET `200` after reload | One matching row after full-page load | `NotRun` |
| `T-LIB-02` | Browser / HTTP / SQL | Viewer `403`, create UI withheld | Zero rows | `NotRun` |
| `T-LIB-03` | Browser / HTTP / SQL | Client error and independent API `400` | Zero rows | `NotRun` |
| `T-LIB-04` | HTTP / SQL | Wrong-workspace GET `404`, anonymous POST `401` | Snapshot unchanged | `NotRun` |

## 8. Tool plan

Use the candidate and per-ID commands in [test-spec](test-spec.md). Confirm OpenAPI and `runtime-capabilities.json` against `OP-LIB-01/02` before compile. Run the scoped architecture gate and actual standalone tests after approval and repeat against the same source candidate. Dependency decisions and pin provenance live in [reuse-decision](reuse-decision.md). The current dry run reached specification only.

## 9. Generated/custom ownership

Proposed: generated API contracts, DTOs, route wrappers, type bindings and EF metadata own their generated directories. A reviewed `InitialLibrary` migration is generated under Infrastructure with review before application. The acceptance runner/fixture is custom-owned outside generated directories. See [ownership matrix](architecture-spec.md).

## 10. Observability and security

Record redacted trace, operation, outcome/status, and fixture workspace label. Never record credentials, provider session data or raw input. Membership is verified before body decoding. A malformed/unauthorized request cannot reveal Book membership. As scoped to one isolated fixture, apply any host rate limits and timeouts from the pinned candidate; this draft adds no service-wide policy. No audit/outbox side effect is expected.

## 11. Non-goals and unresolved questions

No proposed list, update, delete, event or production migration. Confirm actual authorization mechanism and runtime capability, command shapes and attested package versions from the real extracted candidate. Return `AC-LIB-01/02/03/04` to SPEC if discovered interfaces cannot satisfy the reviewed contract.
