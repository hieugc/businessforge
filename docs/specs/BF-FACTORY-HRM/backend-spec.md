# Backend Technical Specification — BF-FACTORY-HRM

## 1. Runtime and architecture context

Read the workspace-scoped database revision and selected seed snapshot. Use the pinned default `modular-monolith-clean-ddd-vslice@1.0.0`, Release, PostgreSQL and generated ASP.NET Core + React/Vite. Reuse the existing starter executor, endpoints and per-workspace authorization. See [shared factory acceptance](../factory-acceptance.md).

## 2. API contract

| Operation | Contract |
| --- | --- |
| POST /api/projects/{projectId}/revisions | Base revision, canonical snapshot and digest; Editor; 201, 409 conflict, 422 semantic invalid, 503 unavailable |
| POST /api/projects/{projectId}/generation-jobs | Manifest version/digest, one Idempotency-Key; Editor; 202 new, 200 replay, 409 conflicting reuse, 422 pin/options mismatch |
| GET /api/generation-jobs/{jobId} and /artifacts/{artifactId}/content under that job | Same workspace Viewer+; job or hash-checked content, 404 outside workspace, 503 read-integrity issue |
| Generated HRM surface | No declared feature, role grant for a generated business action, workflow or rule table. Report emitted model/resource metadata independently from callable operations; never invent a List/Create/Approve route. |

## 3. Typed interfaces and functions

Use [interface contract](interface-contract.md). Bind test inputs to declared signatures and schema. Existing scoped provider services own transactions; no new DI or app API proposed.

## 4. Actual call graph

ProjectWorkbench → ProjectRevisionGateway → ProjectEndpoints / GenerationEndpoints → revision/job storage → worker → staged output → artifact store → verified download → standalone app. Extract/run the pinned starter, cross-check Employee/LeaveRequest metadata and inspect the app's real capability/empty state. The app may have no navigable HRM operations; the correct result in that case is explicit unavailable or empty-capabilities evidence, not a made-up use case.

## 5. Data model and database effects

Employee and LeaveRequest; required EmployeeId and date fields; Employee one-to-many LeaveRequests with `restrict` deletion. Leave status values are model data, not lifecycle transitions. On disposable PostgreSQL insert a synthetic Employee and valid LeaveRequest through the fixture setup, then attempt an orphan insert and restricted parent delete in isolated transactions; assert final row counts and linked IDs are unchanged by the rejections. Audit any EF migration SQL separately and only execute against the disposable test resource when approved. No automatic migration or seed into dev/production data.

## 6. Validation, authorization and transaction sequence

Authenticate before workspace lookup and writes. Revalidate canonical payload; pin digest/profile/toolchain; scope and fence jobs/attempts; fail closed if `test-report.json` is missing, failed or NotRun. Do not pass unavailable artifacts or widen generated permissions.

## 7. Test-first specification

Domain branch: HRM-B01: valid Employee→LeaveRequest relationship persists in fixture; missing parent and referenced-parent delete both fail. HRM-B02: required dates and declared enum metadata survive generation without implying DateOrder logic. HRM-B03: no callable leave approval in capability or UI.

Factory branches: duplicate enqueue returns the same job; stale/different inputs and workspace boundary fail without mutation; attached report describes the exact artifact.

## 8. Tool plan

Use [common command/evidence plan](../factory-acceptance.md#tools-and-acceptance-order). CLI generation is a diagnostic baseline, not evidence of worker+ZIP workflow. Use existing Playwright/HTTP/PG fixtures, no full suite during each iteration.

## 9. Generated/custom ownership

Can only edit planned source or reviewed Custom paths. Compare manifests, toolchain/profile identity and normalized source inventory; preserve Custom content. A generated lockfile must be consistent with its own standalone package manifest.

## 10. Observability and security

Record commit, fixture digest, case IDs, job/attempt, report digests and results. Redact credentials, bearer, connection strings and actual account IDs from logs. All DB checks isolated; do not trust role overrides from caller input.

## 11. Non-goals and unresolved questions

No leave approval, holiday calculation, date-order rule, payroll or workflow endpoint is in scope. Worker ZIP is blocked until executed generated tests pass; the manifest has no rule examples. Use independent fixture data for declared schema facts and qualify wiring into the existing test-report contract before claiming Studio export.
