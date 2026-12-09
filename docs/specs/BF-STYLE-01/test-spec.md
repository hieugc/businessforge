# Independent Test Specification — BF-STYLE-01

## Source of expected behavior

Source: BF-STYLE-01 draft, UC-STYLE-01–04 and AC-01–04. Expected output is independently stated, not derived from the formatter. No HTTP/UI contract, permission or DB change.

## Test matrix

| Test | Scenario | Expected |
| --- | --- | --- |
| T-01 | Compliant C# file in scope | Exit 0 |
| T-02 | Block namespace and using placement in two invalid fixtures | Each fails with its expected diagnostic; bytes unchanged |
| T-03 | Generated output and deleted C# alongside changed owned file | Only eligible source is checked |
| T-04 | Dirty unstaged violation and clean outgoing archive | Outgoing archive passes; inverse dirty-clean/commit-invalid case fails |
| T-05 | Bad path, unknown baseline or missing tool | Explicit error or approved conservative fallback; no silent pass |
| T-06 | Branch modes: docs-only, changed C#, shared style policy | Respectively skip, scoped check, explicit wider selection |
| T-07 | Hook and CI same fixture and pinned version | Same diagnostic and exit classification |
| T-08 (Phase 2) | React stale closure and corrected dependency | One lint failure and one pass; use no auto-fix |

## RED proof

Before implementation record T-02 failing the expected assertion because an invalid candidate is not rejected. Setup failure is not RED.

## GREEN proof

Run the same assertions on the immutable candidate; capture exit, expected rule, unchanged bytes and checkout identity. No runtime workflow receipts are claimed by this draft.

## Regression and independence

Run focused QualityAndRegistryTests/DevOpsPortTests as relevant and Studio lint only for touched Studio tooling. No business, database, UI, DB/E2E or generator output change. Full release verification remains governed by existing policy.

### Local phase 1 evidence

With SDK 10.0.404, an isolated Git fixture verified IDE0161 and IDE0065
against separate negative inputs, accepted the compliant archived input
while the source checkout still held a violation, and preserved the bytes
of a rejected file. The same command skipped docs-only, generated-only and
deletion-only changes and rejected an invalid base and path. This is local
verification; no hosted CI run is claimed.
