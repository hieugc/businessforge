# Backend Technical Specification — BF-FACTORY-CRM

## 1. Runtime and architecture context

Read the workspace-scoped database revision and selected seed snapshot. Use the pinned default `modular-monolith-clean-ddd-vslice@1.0.0`, Release, PostgreSQL and generated ASP.NET Core + React/Vite. Reuse the existing starter executor, endpoints and per-workspace authorization. See [shared factory acceptance](../factory-acceptance.md).

## 2. API contract

| Operation | Contract |
| --- | --- |
| POST /api/projects/{projectId}/revisions | Base revision, canonical snapshot and digest; Editor; 201, 409 conflict, 422 semantic invalid, 503 unavailable |
| POST /api/projects/{projectId}/generation-jobs | Manifest version/digest, one Idempotency-Key; Editor; 202 new, 200 replay, 409 conflicting reuse, 422 pin/options mismatch |
| GET /api/generation-jobs/{jobId} and /artifacts/{artifactId}/content under that job | Same workspace Viewer+; job or hash-checked content, 404 outside workspace, 503 read-integrity issue |
| Generated CRM surface | The manifest declares `CRM.LEADS.LIST` (`GET /api/leads`, operation `crm_leads_list`). `CRM.LEADS.ASSIGN` (`POST /api/leads/{leadId}/assign`) is a separately selected custom action, not baseline worker support. |

## 3. Typed interfaces and functions

Use [interface contract](interface-contract.md). Bind test inputs to declared signatures and schema. Existing scoped provider services own transactions; no new DI or app API proposed.

## 4. Actual call graph

ProjectWorkbench → ProjectRevisionGateway → ProjectEndpoints / GenerationEndpoints → revision/job storage → worker → staged output → artifact store → verified download → standalone app. A same-workspace authorized fixture opens the eligible Lead list in the extracted app. The expected rows come from pinned seed data and the declared grants, not from whichever rows the app happened to return.

## 5. Data model and database effects

Lead and Contact. Contact.LeadId is optional and the relationship specifies `setNull`. `CRM.LEADS.LIFECYCLE` starts at `New`; do not infer exposed transition endpoints. On disposable PostgreSQL, use an isolated relationship fixture for optional LeadId and `setNull`; verify the Contact survives a parent delete. This SQL/provider test does not imply a public DELETE endpoint. Audit any EF migration SQL separately and only execute against the disposable test resource when approved. No automatic migration or seed into dev/production data.

## 6. Validation, authorization and transaction sequence

Authenticate before workspace lookup and writes. Revalidate canonical payload; pin digest/profile/toolchain; scope and fence jobs/attempts; fail closed if `test-report.json` is missing, failed or NotRun. Do not pass unavailable artifacts or widen generated permissions.

## 7. Test-first specification

Domain branch: CRM-B01: authorized list reads seeded rows; cross-workspace response reveals none of B's rows. CRM-B02: optional Contact FK uses set-null on the disposable database. CRM-B03: baseline has no claimed Assign/transition UI; opt-in assignment has its own contract.

Factory branches: duplicate enqueue returns the same job; stale/different inputs and workspace boundary fail without mutation; attached report describes the exact artifact.

## 8. Tool plan

Use [common command/evidence plan](../factory-acceptance.md#tools-and-acceptance-order). CLI generation is a diagnostic baseline, not evidence of worker+ZIP workflow. Use existing Playwright/HTTP/PG fixtures, no full suite during each iteration.

## 9. Generated/custom ownership

Can only edit planned source or reviewed Custom paths. Compare manifests, toolchain/profile identity and normalized source inventory; preserve Custom content. A generated lockfile must be consistent with its own standalone package manifest.

## 10. Observability and security

Record commit, fixture digest, case IDs, job/attempt, report digests and results. Redact credentials, bearer, connection strings and actual account IDs from logs. All DB checks isolated; do not trust role overrides from caller input.

## 11. Non-goals and unresolved questions

If Assign is commissioned separately, qualify `--http-action CRM.LEADS.ASSIGN`, reviewed bindings and live membership eligibility before accepting it. The worker's pinned options do not select custom actions. Qualify/Convert URLs, notifications, and full CRUD are not promised. Do not use historical CRUD-specific fixtures to redefine this baseline.
