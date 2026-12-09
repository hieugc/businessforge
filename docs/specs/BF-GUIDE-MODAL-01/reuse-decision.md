# Reuse Decision — BF-GUIDE-MODAL-01

Decision: EXTEND

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
|---|---|---|---|---|
| Existing Guide UI | read_file | `UserGuideWorkbench` | `src/BusinessForge.Studio/src/features/guide/UserGuideWorkbench.tsx` | `UserGuideWorkbench.tsx` |
| Modal contract | read_file | `08-component-contracts.md` | `DS-07: native dialog, Escape cancels and focus returns` | `08-component-contracts.md:55` |

## Decision rationale
- Chosen capability: Extend `features/guide/` with `GuideModal.tsx` using native HTML `<dialog>` and existing `UserGuideWorkbench`.
- Why it satisfies contract: Zero new dependencies, preserves all 3D scene and Guide Editor capabilities, keeps underlying workspace/workbench state mounted.
- Rejected alternatives: Installing a third-party modal library (outside dependency policy).
- License and maintenance: First-party React 19 + TypeScript.
- Version/pinning: Existing Studio toolchain.
