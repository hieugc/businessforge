# Task Contract — BF-FACTORY-HRM

## 1. Metadata

- Title: HRM factory clean-room acceptance
- Kind: fullstack acceptance; draft spec ID, not a task-registry row.
- Owner: propose a named fixture/test owner after review; no reservation in this draft.
- Implementation baseline: `e3472238b411a993dc3f47c7dfef407c3a98e094`; raw manifest SHA-256: `398fcba3188c7659f113fe4c17fcae186654af1a7175fd8cd1a96d8`. Recompute canonical revision digest at enqueue; do not use the raw file digest for a canonical payload.
- Source: [hrm.json](../../../business/projects/hrm.json) and [shared factory acceptance](../factory-acceptance.md). Order: After the CRM common path; independent business fixtures may be prepared in parallel with Inventory.

Status: DRAFT

## 2. Business outcome

Extract/run the pinned starter, cross-check Employee/LeaveRequest metadata and inspect the app's real capability/empty state. The app may have no navigable HRM operations; the correct result in that case is explicit unavailable or empty-capabilities evidence, not a made-up use case.

The release outcome is a scoped, downloadable starter built independently in a clean extraction; model/schema evidence is not a claim of a full HRM product.

## 3. Actors and permissions

Owner/Editor (as allowed by Control API) save and enqueue in workspace A; same-workspace Viewer can inspect/download but cannot write; another workspace must not read this project/job/artifact. The generated app has a separate identity and authorization contract. No generated feature-level permission may be inferred when no capability is declared.

## 4. Use cases and business rules

| UC ID | Input and action | Observable result |
| --- | --- | --- |
| BF-FACTORY-HRM-UC01 | Workspace A saves the declared HRM definition and enqueues its exact revision | Job pins manifest, profile, toolchain and options; repeated identical enqueue is idempotent. |
| BF-FACTORY-HRM-UC02 | Eligible user requests the verified artifact | ZIP SHA-256 matches saved artifact metadata; clean extraction is buildable. |
| BF-FACTORY-HRM-UC03 | Test fixture starts the generated app | Extract/run the pinned starter, cross-check Employee/LeaveRequest metadata and inspect the app's real capability/empty state. The app may have no navigable HRM operations; the correct result in that case is explicit unavailable or empty-capabilities evidence, not a made-up use case. |

## 5. Invariants and data effects

Employee and LeaveRequest; required EmployeeId and date fields; Employee one-to-many LeaveRequests with `restrict` deletion. Leave status values are model data, not lifecycle transitions. On disposable PostgreSQL insert a synthetic Employee and valid LeaveRequest through the fixture setup, then attempt an orphan insert and restricted parent delete in isolated transactions; assert final row counts and linked IDs are unchanged by the rejections. Approval does not allow write to production, modify canonical fixtures, publish or apply a migration to existing user data.

## 6. Error and edge cases

Use shared negative expectations: unauthenticated 401; Viewer write denied; out-of-workspace resource 404; stale revision 409; mismatched generation digest 422; same idempotency key/different input 409; artifact integrity failure must not stream bytes. Domain negative cases: A LeaveRequest referencing no Employee is rejected by FK, deletion of a referenced Employee is restricted, and no approval/writes are offered without a declared capability.

## 7. Scope and non-goals

In scope: staged Release for this fixture, structural/runtime evidence and listed negatives. Out of scope: broad CRUD, deployment, live customer data, automatic migrations or publish, extra domain behavior.

No leave approval, holiday calculation, date-order rule, payroll or workflow endpoint is in scope. Worker ZIP is blocked until executed generated tests pass; the manifest has no rule examples. Use independent fixture data for declared schema facts and qualify wiring into the existing test-report contract before claiming Studio export.

## 8. Independent acceptance criteria

| AC ID | Given / When / Then | Proof |
| --- | --- | --- |
| BF-FACTORY-HRM-A01 | Valid declared revision → save/enqueue → job pins canonical digest and profile | Phase R1 |
| BF-FACTORY-HRM-A02 | Worker has valid executed tests → artifact download → hash and staged inventory match | R2 |
| BF-FACTORY-HRM-A03 | ZIP in fresh directory → clean build and isolated runtime → declared HRM assertions hold | R3 and domain cases |
| BF-FACTORY-HRM-A04 | Wrong actor, scope, state or modified artifact → deny with no unintended write | R4 |
| BF-FACTORY-HRM-A05 | Same execution inputs twice → equal semantic plan/source, preserve Custom | R5 |

## 9. Approved assumptions and open questions

No implementation authorization. After CRM, choose an isolated structural test artifact supported by the existing verification path. Do not add business rules to the HRM manifest just to make the worker green. Missing runtime capability or workspace environment is a blocker, not a reason to alter the expected result.

## 10. Traceability

[hrm.json](../../../business/projects/hrm.json) → UC01–03 → [interface](interface-contract.md) → [backend](backend-spec.md)/[browser](frontend-spec.md) → [test IDs and evidence](test-spec.md).
