# Independent Test Specification — BF-FACTORY-P1-01

## Source of expected behavior
- Approved Business Definition revision/SHA: `11a11b9`
- UC IDs: `FAC-P1-01..06`

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| P1-T01 | Engine | Flow runtime semantics | Flow with parallel, loop, subflow, callable, error handler | Executed in runtime | Deterministic output & trace steps | N/A |
| P1-T02 | Studio | Visual designer + observability timeline | Job with 3 stages + Flow graph | Rendered & navigated via keyboard/mouse | All stages, hashes, and node edits sync cleanly | N/A |
| P1-T03 | ControlApi | GitHub App & lease conflict | Concurrent publisher on same repo | Second publisher attempts push | Second fails with lease conflict; first commits cleanly | Durable lease row |
| P1-T04 | E2E / UI Gate | Visual regression & a11y | Playwright desktop + mobile viewports | Run screenshot diff + axe/a11y checks | Zero AA contrast or layout regressions | N/A |

## RED proof
- Parallel Flow runtime execution, GitHub App distributed lease, and visual regression harness do not exist yet.

## GREEN proof
- `Engine.Tests`, `ControlApi.Tests`, `studio-tests.sh`, and Playwright E2E/visual suites pass.
