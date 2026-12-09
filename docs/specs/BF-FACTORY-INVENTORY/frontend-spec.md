# Frontend Technical Specification — BF-FACTORY-INVENTORY

## 1. Screen and route

Studio Workbench of Inventory → Generate → existing Generation Explorer. Then an independently hosted extracted starter frontend. Use 1440×900 and 390×844 for the focused documented screens; do not introduce new routes or UI themes.

## 2. Component tree

Studio App → Projects → Workbench → GenerationExplorer → artifact row. Extracted React shell → verified capability-aware navigation → declared read UI or honest unavailable state. Use screen contract in [UI blueprint](../../../docs/architecture/ui/05-studio-screen-specifications.md).

## 3. State ownership

Studio owns in-memory platform session and pinned draft; explorer owns selected job/attempt/artifact. Standalone app uses its own approved credential and capability state. On identity change do not preserve stale resource list or artifact URL.

## 4. User actions and function call graph

Select a project returned by the workspace catalog API → save → Generate once → follow job → download original ZIP → inspect clean-room result. In standalone: Extract/run the pinned starter, verify Product/StockItem metadata and show truthful supported-capability state. Database checks use the exact declared SKU, precision and relationship constraints. Reuse existing loading and errors; don't replace browser behavior with a raw API-only pass.

## 5. API contract

Use [backend spec](backend-spec.md) and actual package OpenAPI/capability response. No declared feature, rules or workflow. Resource/model metadata is not capability evidence. Never invent Product list/write, reservation, checkout or quantity-adjustment endpoints. A metadata-only resource is not clickable proof of a read or write operation.

## 6. Permission matrix

Studio Viewer can view same-workspace job/artifact, cannot enqueue a new job; Editor can act within its authorized workspace. Generated permissions are verified separately. No generated feature-level permission may be inferred when no capability is declared.

## 7. Required UI states

Distinguish loading, terminal failure, unavailable capability, empty successful list, expired token, out-of-workspace 404, verified and downloadable artifact. Raw HTTP success or Completed alone does not mean business acceptance.

## 8. Accessibility and interaction

Keyboard access to project, Generate and download; visible focus, named states and small viewport. Do not rely on color or only on a screenshot. Skip unsupported generated capability with a reason, not as successful action.

## 9. Browser acceptance

| Test | Expected |
| --- | --- |
| BF-FACTORY-INVENTORY-A02 | Real Studio+Control API produces the pinned ZIP; no mock artifact |
| BF-FACTORY-INVENTORY-A03 | Separate app opened, actual browser/API/DB evidence for declared Inventory behavior |
| BF-FACTORY-INVENTORY-A04 | Viewer/failure/out-of-scope states reflect trusted capabilities; UI never supplies authorization |

## 10. Reuse and ownership

Reuse ProjectWorkbench, GenerationExplorer and existing ZIP browser fixtures, with approved per-project settings. Reuse existing Studio auth; never pass platform credentials into an unconfigured generated app.

## 11. Non-goals and unresolved questions

No UI implementation in this spec. No non-negative stock, reorder logic, case-insensitive SKU, price limits or workflow endpoints beyond the manifest. Worker ZIP is blocked until executed generated tests pass; qualify structural tests for declared constraints, do not bypass report or add fictitious business examples.
