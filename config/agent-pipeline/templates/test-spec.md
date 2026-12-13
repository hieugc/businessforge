# Independent Test Specification — {{TASK_ID}}

## Source of expected behavior
- Approved Business Definition revision/SHA: [TODO]
- UC IDs: [TODO]
- Rule IDs: [TODO]
- Permission IDs: [TODO]
- API/UI contract revision: [TODO]

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| T-01 | Unit | Happy path | | | | |
| T-02 | Integration | Validation rejected | | | | No change |
| T-03 | Integration | Permission denied | | | | No change |
| T-04 | Integration | Stale/concurrent write | | | Defined conflict | |
| T-05 | E2E | Authorized journey | | | | Correct row after reload |
| T-06 | E2E | Unauthorized journey | | | | No mutation |

## Original reproduction / exit predicate
- Exact command, fixture and expected observable outcome: [TODO]
- Repeat the original verification after the smallest change; unrelated green tests or mocks do not substitute for a required real runtime path.

## RED proof
- Test file and test name: [TODO]
- Command and receipt: [TODO]
- Expected failing assertion: [TODO]
- Observed failure proves intended business rule: [YES/NO + explanation]
- Compile/setup failures do not count as valid RED.

## GREEN proof
- Same test file and expected values: [TODO]
- Command and receipt: [TODO]
- No expected assertion weakened/deleted: [YES/NO]

## Regression and independence
- Existing affected tests: [TODO]
- Cross-feature tests: [TODO]
- Browser/API/DB tests: [TODO]
- Deterministic regeneration: [TODO]
- Explain why expected values come from the approved business definition, not the implementation under test: [TODO]
