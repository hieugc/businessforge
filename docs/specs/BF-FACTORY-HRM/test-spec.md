# Independent Test Specification — BF-FACTORY-HRM

## Source of expected behavior

Set up the domain cases in a disposable workspace database. Record the selected revision, canonical digest, expected sample rows and seed digest before enqueue. Exercise discovery with an empty database, an unregistered project available only on disk, and a database-only project with a conflicting file. Check the pinned snapshot again on retry. [Shared acceptance cases](../factory-acceptance.md#manifest-driven-acceptance)

## Test matrix

| Case | Proof needed |
| --- | --- |
| BF-FACTORY-HRM-A01 | valid revision accepted and pins original inputs, invalid/stale rejected |
| BF-FACTORY-HRM-A02 | archive and receipts present, verified SHA and real executed tests |
| BF-FACTORY-HRM-A03 | clean build and run against isolated real PostgreSQL when exercising persistence |
| BF-FACTORY-HRM-A04 | unauthorized/cross-workspace and artifact integrity checks; no unintended DB effects |
| BF-FACTORY-HRM-A05 | two clean runs same comparable source plan/inventory; approved Custom preserved |

HRM-B01: valid Employee→LeaveRequest relationship persists in fixture; missing parent and referenced-parent delete both fail. HRM-B02: required dates and declared enum metadata survive generation without implying DateOrder logic. HRM-B03: no callable leave approval in capability or UI.

## RED proof

When implementing a missing gate, add the smallest executable negative check first. For unperformed acceptance record NotRun/Blocked; do not invent RED. Wrong database/runtime setup is not valid business RED.

## GREEN proof

Run unchanged expectations on a pinned candidate. No manifest rule examples. `NotRun` is a blocker; qualify a generated structural suite based on authoritative model constraints, then run a separate real-PostgreSQL fixture. Capture process outcomes, failing/skipped counts and receipts, prove byte/hash chain and document any excluded volatile report fields.

## Regression and independence

Existing Engine/Control API/Studio fixture and focused checks first; independent Playwright and real provider for each release claim. Keep project domains separate and do not mark an older CI run as proof of this unexecuted spec.
