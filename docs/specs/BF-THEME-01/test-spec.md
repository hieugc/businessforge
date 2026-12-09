# Independent Test Specification — BF-THEME-01

## Source of expected behavior

Independent expectations: [DS-01](../../architecture/ui/03-design-system.md) palette, bounds and [reference review](../studio-reference-review.md).

## Test matrix

| Case | Expected |
| --- | --- |
| T-T01 | Reordered keys produce identical CSS |
| T-T02 | Duplicate/malformed tokens rejected |
| T-T03 | Both checked-in projections equal canonical renderer; relevant color contrast thresholds pass |
| T-T04 | Standalone generated main imports its own CSS; file appears in inventory |

## RED proof

First prove the old app does not emit/use independent theme CSS; then add behavioral renderer and boundary tests.

## GREEN proof

Run the same focused assertions; no skipped failure treated as pass.

## Regression and independence

Keep generation scope CRM plus existing compile/snapshot fixture, no full repo suite during development. Verify Studio compile; standalone visual access remains separately tested.
