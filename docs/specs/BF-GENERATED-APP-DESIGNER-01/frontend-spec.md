# Frontend Technical Specification — BF-GENERATED-APP-DESIGNER-01

## 1. Screen and route
- App: BusinessForge Studio (`src/BusinessForge.Studio`)
- Route and route params: Tích hợp nhóm `Application Designer` trong `ProjectWorkbench` (`ST-14` Hub + `AP-01..08` sub-views).
- Entry point and owning feature folder: `src/BusinessForge.Studio/src/features/generation/generated-app-designer.ts`, `src/features/app-designer/` (`PROPOSED`).
- Existing screen/component to reuse: `PageHeader`, `Tabs`, `Panel`, `FormField`, `DataTable`, `Badge`, `Button`, `StatusMessage`, `planGeneratedAppScreens`.
- Supported viewport sizes: `1440x900` và `390x844`.

- Surface and state of evidence: Support prototype (`ST-14`, `AP-01..08`) tại `references/support_businessforge/src/features/application-designer/AppDesignerBatch{A,B}.tsx` và `ArchitectureAndCatalogScreens.tsx:244`.
- Layout preset, dimensions and semantic tokens: Theo `tokens.css` của Studio.
- Exact baseline revision and one proposed visual test/fixture ID: Support `@aa317213` — `tests/E2E/studio-support-app-designer.cjs` (`PROPOSED`).

### UI design handoff (OpenPencil route only)

- Route: Direct BUILD from approved Support visual handoff (`BF-STUDIO-UI-01` pinned screenshots) + `openpencil-integration-spike.md`.
- Revision binding: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (`ST-14`, `AP-01..08`).
- Frames: `references/support_businessforge/docs/frontend/acceptance/screenshots/{ST-14,AP-01..AP-08}/{desktop-1440x900.png,mobile-390x844.png}`.
- Existing token/component mapping and reusable assets: `Tabs`, `Panel`, `FormField`, `DataTable`, `Badge`, `Button`, `StatusMessage` từ `shared/ui/`.
- Review and fallback: Fallback local screenshots tại `references/support_businessforge/docs/frontend/acceptance/screenshots/`.
- Verification: `AC-GD-01` .. `AC-GD-03` kiểm bằng Playwright thật ở `1440x900` và `390x844` kèm a11y.

## 2. Component tree
```text
ProjectWorkbench
└── AppDesignerHubView (ST-14, PROPOSED)
    ├── PageHeader + SaveRevisionButton (Editor/Admin)
    ├── Tabs (AP-01..AP-08)
    │   ├── PageNavigationBuilderView (AP-01)
    │   ├── LayoutResponsivePreviewView (AP-02)
    │   ├── FormDesignerView (AP-03)
    │   ├── TableSearchFilterView (AP-04)
    │   ├── DashboardReportView (AP-05)
    │   ├── GeneratedAppThemeView (AP-06)
    │   ├── ComponentApiBindingView (AP-07)
    │   └── PermissionActionsSlotsView (AP-08)
    └── CapabilityPreviewDock (từ planGeneratedAppScreens)
```

## 3. State ownership
| State | Type | Owner | Source | Lifetime | Update function | Reset condition |
|---|---|---|---|---|---|---|
| `uiDesignDraft` | Draft in `ProjectWorkbench` | `useProjectDraft` | `manifest.uiDesign` | Active draft | `updateManifest()` | Discard / project switch |
| `screenPlan` | Derived | `AppDesignerHubView` | `planGeneratedAppScreens(manifest)` | Render | Memoized | Manifest change |

## 4. User actions and function call graph
| Action ID | User action | Component handler | Function | API operation | Success state | Failure state |
|---|---|---|---|---|---|---|
| FE-GD-01 | Đổi cấu hình Page/Form/Table/Theme | `handleUpdateUiDesign` | `updateManifest` | Local draft update | Preview cập nhật | Inline validation |
| FE-GD-02 | Validate & Commit | `handleCommitDesign` | `projectRevisionGateway` | `POST .../revisions/validate` & `/revisions` | Revision mới lưu PostgreSQL | `422`/`409` `StatusMessage` |

```mermaid
flowchart TD
    USER["Editor"] --> HUB["AppDesignerHubView (ST-14 / AP-01..08)"]
    HUB --> PLAN["planGeneratedAppScreens"]
    HUB --> GW["projectRevisionGateway"]
    GW --> API["POST /api/projects/{id}/revisions/validate & /revisions"]
```

## 5. API contract
| Operation ID | Client function | Method/path | Request | Response | Permission |
|---|---|---|---|---|---|
| `Revisions.Validate` | `validateProjectRevision` | `POST /api/projects/{id}/revisions/validate` | Manifest JSON | `{ valid, diagnostics }` | Editor/Admin |
| `Revisions.Commit` | `commitProjectRevision` | `POST /api/projects/{id}/revisions` | `baseRevisionId` + Manifest JSON | `ProjectRevision` | Editor/Admin |

## 6. Permission matrix
| Role | View | Create | Edit | Delete | Action |
|---|---:|---:|---:|---:|---:|
| Admin | ST-14, AP-01..08 | Slot/Page config | Form/Table/Theme/Layout | Custom config | Validate, Commit |
| Editor | ST-14, AP-01..08 | Slot/Page config | Form/Table/Theme/Layout | Custom config | Validate, Commit |
| Viewer | ST-14, AP-01..08 | None | None | None | Read-only preview |

## 7. Required UI states
- Loading, Empty, Error / 403 / 409 / 422 (`StatusMessage role="alert"`).
- Tách biệt hoàn toàn **Generated App Theme (`AP-06`)** với **Studio Theme (`ST-16`)**: đổi màu ở `AP-06` không làm đổi theme của Studio.
- Không hiển thị role switcher giả lập quyền ở `AP-08`.

## 8. Accessibility and interaction
- Keyboard order and focus return: Chuyển tab `AP-01..08` bằng bàn phím (`ArrowLeft`/`ArrowRight`), không dùng drag-only mà không có nút Move Up/Down bằng bàn phím.
- Labels and screen-reader names: Đầy đủ label cho mọi control cấu hình.
- Focus trap for modal: Dùng shared `Modal` nếu mở preview fullscreen.
- Error announcement: `StatusMessage` với `role="alert"`.
- Touch target, contrast and motion: Đạt WCAG 2.2 AA (`tokens.css`).

## 9. Browser acceptance
| Test ID | Role | Viewport | Action | Expected UI | Expected API/DB effect |
|---|---|---|---|---|---|
| FE-GD-01 | Editor | 1440 & 390 | Chỉnh `AP-03`/`AP-04`/`AP-06` và commit | Giữ nguyên sau reload; Studio theme không đổi | Revision mới lưu PostgreSQL |
| FE-GD-02 | Viewer | 1440 | Mở `ST-14`/`AP-01..08` | Nút lưu/chỉnh sửa khóa/ẩn | DB unchanged |

## 10. Reuse and ownership
| Component/client/hook | Existing path | Reuse or new | Reason | Owner |
|---|---|---|---|---|
| `generated-app-designer.ts` | `src/BusinessForge.Studio/src/features/generation/generated-app-designer.ts` | Extend | Giữ một planner duy nhất | Generation feature |
| `Tabs`, `Panel`, `FormField`, `DataTable` | `src/BusinessForge.Studio/src/shared/ui/` | Reuse | Component catalog | Studio UI |

## 11. Non-goals and unresolved questions
- Không port sample datasets giả ở `AP-05` hoặc role preview giả ở `AP-08`.
