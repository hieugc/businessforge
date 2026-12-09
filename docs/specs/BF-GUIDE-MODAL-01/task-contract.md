# Task Contract — BF-GUIDE-MODAL-01

## 1. Metadata
- Title: Interactive 3D User Guide Modal Popup
- Kind: frontend
- Owner: unassigned
- Source task: User request (2026-12-10)
- Approved Business Definition revision/SHA: `d4da940`
- Contract revision/SHA: `PROPOSED`

Status: DRAFT

- Shared context index: [agent-context](../../guides/agent-context.md)
- Canonical manifest and current acceptance evidence: [frontend-studio](../../contracts/frontend-studio.md), [08-component-contracts](../../architecture/ui/08-component-contracts.md)

## 2. Business outcome
Users can open the interactive Three.js User Guide as a modal popup directly over `WorkspaceDashboard` or `ProjectWorkbench` without losing their current form draft, selected project, or active workbench tab, and close it cleanly via Escape, Close button, or backdrop click.

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| Admin / Editor / Viewer | Open guide modal, browse 3D steps, edit/export/import local guide | Mutate server project/manifest data from guide modal | Studio client-side only |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| GUIDE-M04 | Step has `targetSelector` | Target button exists in DOM | Scrolls target into view, highlights button & anchors callout/modal pointer to it | GUIDE-02, DS-07 | All roles |
| GUIDE-M01 | Click "Hướng dẫn (3D)" button | Authenticated Studio session | Opens modal `<dialog>` containing `UserGuideWorkbench` | DS-07 | All roles |
| GUIDE-M02 | Press `Escape` or click Close | Guide modal is open | Closes modal and restores focus to triggering button | DS-07, A-03 | All roles |
| GUIDE-M03 | Switch section or edit in modal | Guide modal is open | Preserves `WorkspaceDashboard` / `ProjectWorkbench` state underneath | GUIDE-01 | All roles |

## 5. Invariants and data effects
- Stable IDs to preserve: `GuideSection.id`, `GuideStep.id`, `GuideNode3D.id`, `project.id`
- Data created/updated/deleted: Client-only `localStorage` (`businessforge.studio.userGuide.v1`)
- Transaction boundary: None (no server mutation)
- Idempotency/concurrency behavior: Single modal instance; re-opening restores persisted sections
- Rejected/denied request leaves DB unchanged: YES
- Audit/event side effects: None

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Invalid guide JSON import | Malformed JSON in Editor | Inline validation error inside modal | Unchanged | Yes |
| WebGL/resize in modal | Modal opens/resizes | `GuideScene3D` resizes canvas cleanly | Unchanged | Yes |

## 7. Scope and non-goals
- In scope: `GuideModal.tsx`, `guide-modal.ts` (pure state/focus/callout-positioning helpers), `guide-schema.ts` (`targetSelector?` on `GuideStep`), wiring into `WorkspaceDashboard.tsx` / `ProjectWorkbench.tsx`, unit tests
- Explicitly out of scope: ControlApi endpoints, database persistence, new npm packages

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| GM-AC01 | Studio shell/workbench | Open guide modal | Modal opens with `role="dialog"`/`aria-modal="true"` without unmounting underlying view | GM-T01 | Unit + browser check |
| GM-AC02 | Guide modal open | Press `Escape` or click Close | Modal closes and focus returns to trigger | GM-T02 | Unit + browser check |

## 9. Approved assumptions and open questions
- Approved assumptions: Reuse native HTML `<dialog>` + `--bf-z-dialog` token (`03-design-system.md`).
- Blocking questions: NONE
- Behavior changes requiring approval: Replaces full-page `showGuide` takeover in `WorkspaceDashboard` with modal popup.

## 10. Traceability
`08-component-contracts.md (DS-07)` → `GUIDE-M01..M03` → `GuideModalProps` → `GuideModal.tsx` → `guide-modal.test.mjs`
