# Backend Technical Specification — BF-FACTORY-INVENTORY

## 1. Runtime and architecture context

Read the workspace-scoped database revision and selected seed snapshot. Use the pinned default `modular-monolith-clean-ddd-vslice@1.0.0`, Release, PostgreSQL and generated ASP.NET Core + React/Vite. Reuse the existing starter executor, endpoints and per-workspace authorization. See [shared factory acceptance](../factory-acceptance.md).

## 2. API contract

| Operation | Contract |
| --- | --- |
| POST /api/projects/{projectId}/revisions | Base revision, canonical snapshot and digest; Editor; 201, 409 conflict, 422 semantic invalid, 503 unavailable |
| POST /api/projects/{projectId}/generation-jobs | Manifest version/digest, one Idempotency-Key; Editor; 202 new, 200 replay, 409 conflicting reuse, 422 pin/options mismatch |
| GET /api/generation-jobs/{jobId} and /artifacts/{artifactId}/content under that job | Same workspace Viewer+; job or hash-checked content, 404 outside workspace, 503 read-integrity issue |
| Generated Inventory surface | No declared feature, rules or workflow. Resource/model metadata is not capability evidence. Never invent Product list/write, reservation, checkout or quantity-adjustment endpoints. |

## 3. Typed interfaces and functions

Use [interface contract](interface-contract.md). Bind test inputs to declared signatures and schema. Existing scoped provider services own transactions; no new DI or app API proposed.

## 4. Actual call graph

ProjectWorkbench → ProjectRevisionGateway → ProjectEndpoints / GenerationEndpoints → revision/job storage → worker → staged output → artifact store → verified download → standalone app. Extract/run the pinned starter, verify Product/StockItem metadata and show truthful supported-capability state. Database checks use the exact declared SKU, precision and relationship constraints.

## 5. Data model and database effects

Product and StockItem; required unique `Product.Sku`, decimal `Price(18,2)`, required integer `StockItem.Quantity` and required ProductId. Product one-to-many StockItems with `restrict` deletion. On disposable PostgreSQL seed one Product and one valid StockItem. Assert Price decimal precision/scale via provider schema facts and a representative 12.34 round trip. In isolated transactions prove exact duplicate SKU, missing parent and referenced-parent deletion rejection. Audit any EF migration SQL separately and only execute against the disposable test resource when approved. No automatic migration or seed into dev/production data.

## 6. Validation, authorization and transaction sequence

Authenticate before workspace lookup and writes. Revalidate canonical payload; pin digest/profile/toolchain; scope and fence jobs/attempts; fail closed if `test-report.json` is missing, failed or NotRun. Do not pass unavailable artifacts or widen generated permissions.

## 7. Test-first specification

Domain branch: INV-B01: duplicate exact SKU fails without modifying the first Product. INV-B02: orphan StockItem and referenced-parent delete fail; Price(18,2) round trips a representative value. INV-B03: absent reservation/adjustment capabilities are not shown as successful UI.

Factory branches: duplicate enqueue returns the same job; stale/different inputs and workspace boundary fail without mutation; attached report describes the exact artifact.

## 8. Tool plan

Use [common command/evidence plan](../factory-acceptance.md#tools-and-acceptance-order). CLI generation is a diagnostic baseline, not evidence of worker+ZIP workflow. Use existing Playwright/HTTP/PG fixtures, no full suite during each iteration.

## 9. Generated/custom ownership

Can only edit planned source or reviewed Custom paths. Compare manifests, toolchain/profile identity and normalized source inventory; preserve Custom content. A generated lockfile must be consistent with its own standalone package manifest.

## 10. Observability and security

Record commit, fixture digest, case IDs, job/attempt, report digests and results. Redact credentials, bearer, connection strings and actual account IDs from logs. All DB checks isolated; do not trust role overrides from caller input.

## 11. Non-goals and unresolved questions

No non-negative stock, reorder logic, case-insensitive SKU, price limits or workflow endpoints beyond the manifest. Worker ZIP is blocked until executed generated tests pass; qualify structural tests for declared constraints, do not bypass report or add fictitious business examples.
