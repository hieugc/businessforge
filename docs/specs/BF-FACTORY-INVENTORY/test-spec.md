# Independent Test Specification — BF-FACTORY-INVENTORY

## Source of expected behavior

Set up the domain cases in a disposable workspace database. Record the selected revision, canonical digest, expected sample rows and seed digest before enqueue. Exercise discovery with an empty database, an unregistered project available only on disk, and a database-only project with a conflicting file. Check the pinned snapshot again on retry. [Shared acceptance cases](../factory-acceptance.md#manifest-driven-acceptance)

## Test matrix

| Case | Proof needed |
| --- | --- |
| BF-FACTORY-INVENTORY-A01 | valid revision accepted and pins original inputs, invalid/stale rejected |
| BF-FACTORY-INVENTORY-A02 | archive and receipts present, verified SHA and real executed tests |
| BF-FACTORY-INVENTORY-A03 | clean build and run against isolated real PostgreSQL when exercising persistence |
| BF-FACTORY-INVENTORY-A04 | unauthorized/cross-workspace and artifact integrity checks; no unintended DB effects |
| BF-FACTORY-INVENTORY-A05 | two clean runs same comparable source plan/inventory; approved Custom preserved |

INV-B01: duplicate exact SKU fails without modifying the first Product. INV-B02: orphan StockItem and referenced-parent delete fail; Price(18,2) round trips a representative value. INV-B03: absent reservation/adjustment capabilities are not shown as successful UI.

## RED proof

When implementing a missing gate, add the smallest executable negative check first. For unperformed acceptance record NotRun/Blocked; do not invent RED. Wrong database/runtime setup is not valid business RED.

## GREEN proof

Run unchanged expectations on a pinned candidate. No manifest rule examples. `NotRun` is a blocker; qualify included generated structural tests and keep PostgreSQL behavior assertions separate from model annotations. Capture process outcomes, failing/skipped counts and receipts, prove byte/hash chain and document any excluded volatile report fields.

## Regression and independence

Existing Engine/Control API/Studio fixture and focused checks first; independent Playwright and real provider for each release claim. Keep project domains separate and do not mark an older CI run as proof of this unexecuted spec.
