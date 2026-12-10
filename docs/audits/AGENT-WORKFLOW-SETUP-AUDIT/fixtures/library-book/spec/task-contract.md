# Task Contract — BF-SPEC-PILOT-LIB-01

## 1. Metadata

- Title: Library Book creation and persistence after reload. Kind: `fullstack`. Stage: SPEC dry run.
- Owner: SPEC audit. BUILD owner and reserved repository paths: none. `BF-SPEC-PILOT-LIB-01` is an audit-local ID. Source scenario: `BF-CLEANROOM-ACCEPTANCE-01 / CR-LIB-03`.
- Repository baseline: `ce2a0ca8842a4ba6ea18c660e3682796853b158c`. Contract revision: `draft-01`, identified by the external bundle digest in [the checkpoint](CHECKPOINT.md).
- For this synthetic fixture, `BD-LIB-01` is the normative text in sections 2–6 of this file. Approved, versioned Library manifest / Business IR: absent from the reviewed baseline. Candidate manifest and ZIP digests: unassigned.

Status: DRAFT

[Canonical CR-LIB scenarios](/Users/phamminhhieu/Projects/main_projects/businessforge/docs/specs/BF-CLEANROOM-ACCEPTANCE-01/acceptance-handoff.md) specify standalone verification and the Book journey. `BD-LIB-01` supplies proposed actor grants, field rules, names and technical contracts to exercise specification handoff. They require independent source review and approval before adoption. See [observations](OBSERVATIONS.md).

## 2. Business outcome

An Editor in an isolated Library workspace can create a Book by title. The generated React app displays the saved title. A full-page reload fetches the same Book from its standalone API, and an independent PostgreSQL query finds exactly one matching row. Invalid or denied submissions leave the database unchanged.

## 3. Actors and permissions

| Actor | Allowed | Denied | Scope boundary |
| --- | --- | --- | --- |
| `Editor` | `LIB.BOOKS.CREATE`, `LIB.BOOKS.READ` | Edit and delete are outside this slice | Trusted workspace membership |
| `Viewer` | `LIB.BOOKS.READ` | `LIB.BOOKS.CREATE` | Trusted workspace membership |
| Unauthenticated | None | Both operations | No membership |

## 4. Use cases and business rules

| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
| --- | --- | --- | --- | --- | --- |
| `UC-LIB-01` | Submit the Book form | Authenticated Editor in fixture workspace A | Create one Book, return its identity and normalized title | `R-LIB-01`, `R-LIB-02`, `R-LIB-03` | `LIB.BOOKS.CREATE` |
| `UC-LIB-02` | Open or reload Book details | Authenticated actor with Read | Read currently persisted Book in that workspace | `R-LIB-01`, `R-LIB-04` | `LIB.BOOKS.READ` |

- `R-LIB-01` Authorize against the authenticated server-side workspace and role before parsing the command body. Create accepts only the title. Resolve workspace from verified identity context.
- `R-LIB-02` Title is a required JSON string. Strip U+0020 from each end, then require 1–120 Unicode scalar values. Reject C0 controls (U+0000–U+001F), DEL (U+007F) and malformed Unicode. Preserve case, internal spaces and all other valid scalars. No title uniqueness rule.
- `R-LIB-03` A valid submit allocates a server-generated UUID, persists one row in the trusted workspace, and reports success only after commit.
- `R-LIB-04` A detail read matches both the Book UUID and the trusted workspace. A missing or out-of-scope UUID yields the same `404 BOOK_NOT_FOUND` response.

## 5. Invariants and data effects

- Stable synthetic IDs: `library_demo`, `ENT-LIB-BOOK`, `LIB.BOOKS.CREATE`, `LIB.BOOKS.READ`. Persist UUID, workspace UUID and normalized title.
- One POST produces one insert in its transaction. The form prevents duplicate submission while pending. No automatic POST retry or replay guarantee. After an ambiguous POST outcome, inspect fixture state before another submit.
- Invalid or denied requests perform zero writes. No audit/outbox row is required. Operational logs contain only safe request identifiers and outcomes.

## 6. Error and edge cases

| Case | Input/state | Expected status/error code | Expected database effect | Recovery |
| --- | --- | --- | --- | --- |
| Permission denied | Viewer, otherwise-valid JSON | `403 BOOK_CREATE_FORBIDDEN` | Zero writes | Switch to an authorized Editor through trusted fixture setup |
| Session missing | Unauthenticated request | `401 AUTH_REQUIRED` | Zero writes | Reauthenticate |
| Invalid field or payload | Editor, `{"title":"   "}` or malformed request | `400 BOOK_TITLE_INVALID` or `400 BOOK_BODY_INVALID` as defined in [backend](backend-spec.md) | Zero writes | Correct input |
| Out-of-scope detail | Workspace B requests A's book UUID | `404 BOOK_NOT_FOUND` | Read-only | Return to authorized workspace |
| Dependency outage | DB fails before write | `503 BOOK_STORE_UNAVAILABLE` | Zero writes | Retry GET when available. Inspect data after an uncertain POST before retrying |
| Duplicate or stale | Separate successful POSTs or stale state | Every separately accepted POST may create a new Book. No update/precondition endpoint | One row per successful POST | Once-only intent is scoped to one submit |

## 7. Scope and non-goals

Create and direct detail routes, a single fixture Book table, authorization checks, and standalone acceptance. Catalog/list, edit/delete, lending, production provisioning, release, and changes to the BusinessForge platform are outside this dry run.

## 8. Independent acceptance criteria

| AC ID | Given | When | Then | Test ID | Evidence |
| --- | --- | --- | --- | --- | --- |
| `AC-LIB-01` | Verified standalone ZIP, empty disposable Book table, Editor A | Enter ` Audit Field Guide `, submit once, reload details | One real POST returns `201` and generated UUID. Real GET after reload returns the same UUID and `Audit Field Guide`. UI renders that title. SQL returns one matching row and table count 1 | `T-LIB-01` | Browser trace, HTTP assertions and SQL receipt. `NotRun` |
| `AC-LIB-02` | Viewer A and an empty fixture | Open create route, then send authorized Viewer session with `{"title":"Denied Audit Book"}` directly to API | UI offers no Create. HTTP `403 BOOK_CREATE_FORBIDDEN`. SQL before and after both show zero rows | `T-LIB-02` | Browser/HTTP/SQL. `NotRun` |
| `AC-LIB-03` | Editor A and an empty fixture | Enter spaces in UI and separately send `{"title":"   "}` directly to API | Client shows an inline error without sending a POST. Server returns `400 BOOK_TITLE_INVALID` with field `title`. SQL count stays zero | `T-LIB-03` | Browser/HTTP/SQL. `NotRun` |
| `AC-LIB-04` | A saved Book in workspace A, authenticated Viewer B and a sessionless client | Request A's ID from B and attempt Create without signing in | GET `404 BOOK_NOT_FOUND`, POST `401 AUTH_REQUIRED`, SQL snapshot unchanged | `T-LIB-04` | HTTP/SQL. `NotRun` |

## 9. Approved assumptions and open questions

No approved assumptions. Candidate project/revision/job/archive identity, a versioned Library definition, supported bindings, trusted standalone authentication and owner/reviewer authorization are unresolved for BUILD. If a real candidate contradicts any signed-off fixture contract, return the affected ID to SPEC. Test values stay tied to the reviewed contract.

## 10. Traceability

| Definition | UC and rules | Typed boundary | API/UI | DB | Test and intended evidence |
| --- | --- | --- | --- | --- | --- |
| `BD-LIB-01` | `UC-LIB-01/02`, `R-LIB-01/02/03/04` | `IF-LIB-01/02`, `FN-LIB-01/02/03/04` | `OP-LIB-01/02`, `FE-A01/02` | `DB-LIB-01` insert/read | `AC-LIB-01`, `T-LIB-01` |
| `BD-LIB-01` | `UC-LIB-01`, `R-LIB-01` | `IF-LIB-01`, `FN-LIB-01` | `OP-LIB-01`, `FE-A03` | `DB-LIB-01` unchanged | `AC-LIB-02`, `T-LIB-02` |
| `BD-LIB-01` | `UC-LIB-01`, `R-LIB-02` | `IF-LIB-01`, `FN-LIB-01` | `OP-LIB-01`, `FE-A01` | `DB-LIB-01` unchanged | `AC-LIB-03`, `T-LIB-03` |
| `BD-LIB-01` | `UC-LIB-01/02`, `R-LIB-01/04` | `IF-LIB-01/02`, `FN-LIB-01/02/04` | `OP-LIB-01/02` | `DB-LIB-01` unchanged | `AC-LIB-04`, `T-LIB-04` |

Every fixture link in the table is proposed. Read [architecture](architecture-spec.md), [interfaces](interface-contract.md), [frontend](frontend-spec.md), [reuse](reuse-decision.md) and [tests](test-spec.md) before review.
