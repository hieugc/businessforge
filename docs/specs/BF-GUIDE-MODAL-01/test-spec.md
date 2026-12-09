# Independent Test Specification — BF-GUIDE-MODAL-01

## Source of expected behavior
- Approved Business Definition revision/SHA: `d4da940`
- UC IDs: `GUIDE-M01`, `GUIDE-M02`, `GUIDE-M03`
- Rule IDs: `DS-07`, `A-03`

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| GM-T01 | Unit | Context section resolution | `sections` + `contextTab='business-definition'` | `resolveInitialSectionId` called | Returns matching section ID, or first section if unmatched | N/A |
| GM-T02 | Unit | Backdrop close guard | `target === dialog` vs `target !== dialog` | `shouldCloseOnBackdropClick` called | True only when clicking dialog backdrop itself | N/A |
| GM-T03 | Unit | Button pointer placement | `targetRect` near top/bottom/null | `computeCalloutPosition` called | Places callout below/above target button without viewport overflow; falls back to centered when `null` | N/A |
| GM-T04 | Build + Lint | Studio build & lint | `GuideModal.tsx` wired | `check studio` | 0 TS errors, 0 ESLint warnings | N/A |

## RED proof
- `src/BusinessForge.Studio/tests/guide/guide-modal.test.mjs` fails before `guide-modal.ts` is created.

## GREEN proof
- `guide-modal.test.mjs` + `bf-pipeline.sh run --check studio` pass after implementation.
