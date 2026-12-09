# Independent Test Specification — BF-FACTORY-CRM

## Source of expected behavior

Set up the domain cases in a disposable workspace database. Record the selected revision, canonical digest, expected sample rows and seed digest before enqueue. Exercise discovery with an empty database, an unregistered project available only on disk, and a database-only project with a conflicting file. Check the pinned snapshot again on retry. [Shared acceptance cases](../factory-acceptance.md#manifest-driven-acceptance)

## Test matrix

| Case | Proof needed |
| --- | --- |
| BF-FACTORY-CRM-A01 | valid revision accepted and pins original inputs, invalid/stale rejected |
| BF-FACTORY-CRM-A02 | archive and receipts present, verified SHA and real executed tests |
| BF-FACTORY-CRM-A03 | clean build and run against isolated real PostgreSQL when exercising persistence |
| BF-FACTORY-CRM-A04 | unauthorized/cross-workspace and artifact integrity checks; no unintended DB effects |
| BF-FACTORY-CRM-A05 | two clean runs same comparable source plan/inventory; approved Custom preserved |

CRM-B01: authorized list reads seeded rows; cross-workspace response reveals none of B's rows. CRM-B02: optional Contact FK uses set-null on the disposable database. CRM-B03: baseline has no claimed Assign/transition UI; opt-in assignment has its own contract.

## RED proof

When implementing a missing gate, add the smallest executable negative check first. For unperformed acceptance record NotRun/Blocked; do not invent RED. Wrong database/runtime setup is not valid business RED.

## GREEN proof

Run unchanged expectations on a pinned candidate. `LEAD_AMOUNT_MIN` declares `-1` rejected, `0` accepted. Keep this independent rule test separate from assumptions about List/Create; require executed passing generated tests. Capture process outcomes, failing/skipped counts and receipts, prove byte/hash chain and document any excluded volatile report fields.

## Regression and independence

Existing Engine/Control API/Studio fixture and focused checks first; independent Playwright and real provider for each release claim. Keep project domains separate and do not mark an older CI run as proof of this unexecuted spec.
