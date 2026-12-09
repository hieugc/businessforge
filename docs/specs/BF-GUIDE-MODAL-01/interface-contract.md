# Interface and Function Contract — BF-GUIDE-MODAL-01

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
|---|---|---|---|---|---|
| IF-01 | `GuideModalProps` | `features/guide/GuideModal` | Features | `src/BusinessForge.Studio/src/features/guide/GuideModal.tsx` | PROPOSED |
| IF-02 | `GuideModalState` | `features/guide/guide-modal` | Features | `src/BusinessForge.Studio/src/features/guide/guide-modal.ts` | PROPOSED |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
|---|---|---|---|---|---|---|
| FN-01 | `guide-modal` | `shouldCloseOnBackdropClick(target: unknown, dialog: unknown): boolean` | `GuideModal` | `guide-modal.ts` | None | N/A |
| FN-02 | `guide-modal` | `resolveInitialSectionId(sections: readonly GuideSection[], contextTab?: string): string` | `GuideModal` | `guide-modal.ts` | None | N/A |
| FN-03 | `guide-modal` | `computeCalloutPosition(targetRect: Rect | null, viewport: { width: number; height: number }): CalloutPlacement` | `GuideModal` | `guide-modal.ts` | None | N/A |

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
|---|---|---|---|
| `GuideModal` | `UserGuideWorkbench` | YES | Same feature module |

## Compile and contract checks
- Compile command: `pnpm --dir src/BusinessForge.Studio run build`
- Contract test project: `src/BusinessForge.Studio/tests/guide/guide-modal.test.mjs`
- DI registration: N/A
- Runtime wiring entry point: `WorkspaceDashboard.tsx` & `ProjectWorkbench.tsx`
- Negative test proving invalid behavior is rejected: `guide-modal.test.mjs` verifies backdrop click inside content does not close modal and unknown `contextTab` falls back to first section.
