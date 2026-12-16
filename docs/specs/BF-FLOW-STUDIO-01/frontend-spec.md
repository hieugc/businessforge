# Frontend Technical Specification — BF-FLOW-STUDIO-01

## 1. Screen and route
Workbench tab **Luồng xử lý / Flow**; same Studio route/session. Default entry for a blank Flow shows “Thêm bước đầu tiên.” Do not make user edit raw JSON for the reference path.

## 2. Component tree
FlowEditor → toolbar (Undo/Redo, Kiểm tra, Chạy thử, Lưu) → left searchable node palette → central canvas → right node inspector → bottom collapsible diagnostics/trace. Desktop layout proposal 240px / flexible / 320px; mobile and narrow windows collapse rails into labeled sheets and provide editable list view. Visual tokens support existing Light/Dark/System.

## 3. State ownership
Canonical semantic draft stays in Workbench draft session; editor layout/viewport stay browser-only key per user/workspace/project/flow. Undo/redo fits commands: drag final position as one UI step; add/connect/config/remove as one semantic step, not every pixel. Inspector shows open tabs/values without network writes.

## 4. User actions and function call graph
| User action | Feedback | API |
|---|---|---|
| Click + or drag from palette | Add, select, open inspector; color/icon not sole indicator | None |
| Drag output to valid input, or click output then choose target | Highlight allowed ports and label branch; invalid edge rejected locally with explanation | None |
| Move node, pan, zoom, fit | Immediate layout update; digest unaffected | None |
| Delete node | Confirm if edges impacted; remove with undo available | None |
| Kiểm tra | Inline diagnostics and click-to-focus node/edge | A04 |
| Chạy thử | Sample input drawer and highlighted path/steps; no external execution | A06 |
| Lưu revision | Success only after 201; keep drafts on 409, compare with latest; no force | A05 |

## 5. API contract
Server is authoritative for schema/semantic validation; UI hints do not grant rights. Result from old draft digest ignored. Show user action and safe reference, not raw HTTP or exception. A Flow can be saved if valid even when its runtime emission remains unsupported; warn clearly before attempting generation.

## 6. Permission matrix
Viewer can navigate, zoom and inspect; no editing connectors/forms or writer calls, direct API permission independently tested. Role revoke while editing keeps unsaved draft without submitting again.

## 7. Required UI states
Empty, loading, selected, unsaved, validation pending/error, simulation success/branch/error, stale, no rights, canceled and service unavailable. User data/IDs remain verbatim; UI copy linked to typed VI/EN catalog.

## 8. Accessibility and interaction
Keyboard/browse alternatives: Enter to add/select, resolve target via labeled menu, Escape cancels, focus first invalid node after action only; touch click/action-sheet path must not require precision drag. Screen reader labels output branch and linked target. Confirm discard on navigation, no confirmation for pan/zoom.

## 9. Browser acceptance
Editor creates Start → If → End branches on 1440px; checks then simulates true/false; saves. At 360px replay same path with menus and keyboard. Test viewer and two tabs; screenshot success/error and assert no HTTP call on drag. See F-03..F-07.

## 10. Reuse and ownership
Build on existing Workbench session and shell, reuse StatusMessage and tokens. Canvas layer uses typed adapter and current canonical schema, not JSON edited in a second state container.

## 11. Non-goals and unresolved questions
No open-ended node marketplace, drag actual server jobs onto design canvas, nested subflows or live deployment. Library choice conditional on review.

## Lưu Flow của Studio qua Project revision

Workbench áp dụng graph vào bản nháp Business Definition hiện có. Người dùng bấm Save revision để ghi qua A05. Lát cắt dùng ID `studio-flow` và Flow `1.0` với Start, End và If đọc một biến boolean (`flag == true`). Khi mở lại, Workbench đọc từ `businessFlows` và giữ các Flow khác cùng dữ liệu dự án. Tọa độ, lịch sử thao tác và trace thuộc phiên. Mô phỏng đã có tiếp tục dùng được với hành động giữ preview trong phiên. Graph ngoài khả năng ánh xạ của dialog được bảo toàn. Viewer đọc được graph đã lưu trong phạm vi hiện có. Kiểm dirty guard, commit 201, tải lại đúng graph và digest, cơ chế 409 stale của revision và bảo toàn các graph khác.
