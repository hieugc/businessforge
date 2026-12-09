# Task Contract — BF-FACTORY-INVENTORY

## 1. Metadata

- Title: Inventory factory clean-room acceptance
- Kind: fullstack acceptance; draft spec ID, not a task-registry row.
- Owner: propose a named fixture/test owner after review; no reservation in this draft.
- Implementation baseline: `e3472238b411a993dc3f47c7dfef407c3a98e094`; raw manifest SHA-256: `0d528efaf9addc6492e8fd75415f375e27682bb50d16ca23299cbc57c5a12ee6`. Recompute canonical revision digest at enqueue; do not use the raw file digest for a canonical payload.
- Source: [inventory.json](../../../business/projects/inventory.json) and [shared factory acceptance](../factory-acceptance.md). Order: After CRM; shares only the evidence protocol with HRM, not fixtures or business rules.

Status: DRAFT

## 2. Business outcome

Extract/run the pinned starter, verify Product/StockItem metadata and show truthful supported-capability state. Database checks use the exact declared SKU, precision and relationship constraints.

The release outcome is a scoped, downloadable starter built independently in a clean extraction; model/schema evidence is not a claim of a full Inventory product.

## 3. Actors and permissions

Owner/Editor (as allowed by Control API) save and enqueue in workspace A; same-workspace Viewer can inspect/download but cannot write; another workspace must not read this project/job/artifact. The generated app has a separate identity and authorization contract. No generated feature-level permission may be inferred when no capability is declared.

## 4. Use cases and business rules

| UC ID | Input and action | Observable result |
| --- | --- | --- |
| BF-FACTORY-INVENTORY-UC01 | Workspace A saves the declared Inventory definition and enqueues its exact revision | Job pins manifest, profile, toolchain and options; repeated identical enqueue is idempotent. |
| BF-FACTORY-INVENTORY-UC02 | Eligible user requests the verified artifact | ZIP SHA-256 matches saved artifact metadata; clean extraction is buildable. |
| BF-FACTORY-INVENTORY-UC03 | Test fixture starts the generated app | Extract/run the pinned starter, verify Product/StockItem metadata and show truthful supported-capability state. Database checks use the exact declared SKU, precision and relationship constraints. |

## 5. Invariants and data effects

Product and StockItem; required unique `Product.Sku`, decimal `Price(18,2)`, required integer `StockItem.Quantity` and required ProductId. Product one-to-many StockItems with `restrict` deletion. On disposable PostgreSQL seed one Product and one valid StockItem. Assert Price decimal precision/scale via provider schema facts and a representative 12.34 round trip. In isolated transactions prove exact duplicate SKU, missing parent and referenced-parent deletion rejection. Approval does not allow write to production, modify canonical fixtures, publish or apply a migration to existing user data.

## 6. Error and edge cases

Use shared negative expectations: unauthenticated 401; Viewer write denied; out-of-workspace resource 404; stale revision 409; mismatched generation digest 422; same idempotency key/different input 409; artifact integrity failure must not stream bytes. Domain negative cases: A second row with the same exact SKU and an orphan StockItem are rejected; the first row and linked StockItem remain unchanged. No reservation or adjustment shown as a working action.

## 7. Scope and non-goals

In scope: staged Release for this fixture, structural/runtime evidence and listed negatives. Out of scope: broad CRUD, deployment, live customer data, automatic migrations or publish, extra domain behavior.

No non-negative stock, reorder logic, case-insensitive SKU, price limits or workflow endpoints beyond the manifest. Worker ZIP is blocked until executed generated tests pass; qualify structural tests for declared constraints, do not bypass report or add fictitious business examples.

## 8. Independent acceptance criteria

| AC ID | Given / When / Then | Proof |
| --- | --- | --- |
| BF-FACTORY-INVENTORY-A01 | Valid declared revision → save/enqueue → job pins canonical digest and profile | Phase R1 |
| BF-FACTORY-INVENTORY-A02 | Worker has valid executed tests → artifact download → hash and staged inventory match | R2 |
| BF-FACTORY-INVENTORY-A03 | ZIP in fresh directory → clean build and isolated runtime → declared Inventory assertions hold | R3 and domain cases |
| BF-FACTORY-INVENTORY-A04 | Wrong actor, scope, state or modified artifact → deny with no unintended write | R4 |
| BF-FACTORY-INVENTORY-A05 | Same execution inputs twice → equal semantic plan/source, preserve Custom | R5 |

## 9. Approved assumptions and open questions

No implementation authorization. After CRM, define an independent synthetic fixture for FK, unique SKU and decimal round trip; it must not widen app API or define unspecified price/quantity semantics. Missing runtime capability or workspace environment is a blocker, not a reason to alter the expected result.

## 10. Traceability

[inventory.json](../../../business/projects/inventory.json) → UC01–03 → [interface](interface-contract.md) → [backend](backend-spec.md)/[browser](frontend-spec.md) → [test IDs and evidence](test-spec.md).
