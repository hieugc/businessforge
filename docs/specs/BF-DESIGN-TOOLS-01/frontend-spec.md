# Frontend Technical Specification — BF-DESIGN-TOOLS-01

## 1. Screen and route
- App: BusinessForge Studio (`src/BusinessForge.Studio`)
- Route and route params:
  - `ST-11` Entity Lifecycle: tab `Lifecycle` trong `ProjectWorkbench`
  - `ST-12` Execution Flow: mục nav riêng `Execution Flow` trên `AppShell` (khi đã chọn project) nối thẳng tới `FlowCanvas` / `FlowEditorDialog`
  - `ST-13` Architecture Profiles: mục nav/tab `Architecture Profiles` nối tới `GET /api/architecture-profiles` + `GET/PUT /api/projects/{projectId}/settings`
- Entry point and owning feature folder: `src/BusinessForge.Studio/src/features/business-definition/`, `src/features/execution-flow/`, `src/features/architecture/`.
- Existing screen/component to reuse: `Tabs`, `Panel`, `FormField`, `DataTable`, `Modal`, `StatusMessage`, `FlowEditorDialog`, `FlowCanvas` (`@xyflow/react`).
- Supported viewport sizes: `1440x900` và `390x844`.

- Surface and state of evidence: Support prototype (`ST-11`, `ST-12`, `ST-13`).
- Layout preset, dimensions and semantic tokens: Theo `tokens.css` của Studio.
- Exact baseline revision and one proposed visual test/fixture ID: Support `@aa317213` — `tests/E2E/studio-support-design-tools.cjs` (`PROPOSED`).

### UI design handoff (OpenPencil route only)

- Route: Direct BUILD from approved Support visual handoff (`BF-STUDIO-UI-01` pinned screenshots). OpenPencil fields N/A.
- Revision binding: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (`ST-11`, `ST-12`, `ST-13`).
- Frames:
  - `ST-11`: `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-11/desktop-1440x900.png` & `mobile-390x844.png`
  - `ST-12`: `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-12/desktop-1440x900.png` & `mobile-390x844.png`
  - `ST-13`: `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-13/desktop-1440x900.png` & `mobile-390x844.png`
- Existing token/component mapping and reusable assets: `Tabs`, `Panel`, `FormField`, `DataTable`, `Modal`, `StatusMessage`, `@xyflow/react`.
- Review and fallback: Fallback local screenshots tại `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-1{1,2,3}/`.
- Verification: `AC-DT-01` .. `AC-DT-03` kiểm bằng Playwright thật ở `1440x900` và `390x844` kèm a11y.

## 2. Component tree
```text
WorkspaceDashboard
├── AppShell (thêm nav entry Execution Flow ST-12 khi có project)
├── ProjectWorkbench
│   ├── LifecycleDesignerView (ST-11, PROPOSED) — entity selector + state/transition list + diagram
│   └── ExecutionFlowScreenView (ST-12, PROPOSED) — tái dùng FlowCanvas + Simulate trace
└── ArchitectureProfilesView (ST-13, PROPOSED) — catalog DataTable + project pin selector
```

## 3. State ownership
| State | Type | Owner | Source | Lifetime | Update function | Reset condition |
|---|---|---|---|---|---|---|
| `workflows` | Draft in `ProjectWorkbench` | `useProjectDraft` | `GET /api/projects/{id}/manifest` | Active draft | `updateManifest()` | Discard / project switch |
| `flowDraft` | Draft in `ProjectWorkbench` | `FlowDraftState` | `businessFlows` in manifest | Active draft | `flow-api.ts` | Discard / project switch |
| `profiles` | Server/query | `ArchitectureProfilesView` | `GET /api/architecture-profiles` | Session | `loadProfiles()` | Sign-out |

## 4. User actions and function call graph
| Action ID | User action | Component handler | Function | API operation | Success state | Failure state |
|---|---|---|---|---|---|---|
| FE-DT-01 | Thêm lifecycle transition | `handleAddTransition` | `projectRevisionGateway` | `POST .../revisions/validate` & `/revisions` | Hiển thị trong list & reload đúng | Inline diagnostic `422` |
| FE-DT-02 | Mở Flow từ nav & Simulate | `handleSimulateFlow` | `flowApi.simulate` | `POST .../flows/simulate` | Trace theo thứ tự | `422` / `403` `StatusMessage` |
| FE-DT-03 | Đổi Architecture Profile | `handleSelectProfile` | `projectSettingsApi.update` | `PUT .../settings` | Pin profile mới | `403`/`422` `StatusMessage` |

```mermaid
flowchart TD
    USER["Editor"] --> LC["LifecycleDesignerView / ExecutionFlowScreenView / ArchitectureProfilesView"]
    LC --> GW["projectRevisionGateway / flow-api / projectSettingsApi"]
    GW --> API["ControlApi"]
```

## 5. API contract
| Operation ID | Client function | Method/path | Request | Response | Permission |
|---|---|---|---|---|---|
| `Revisions.Commit` | `commitProjectRevision` | `POST /api/projects/{id}/revisions` | Canonical manifest JSON | `ProjectRevision` | Editor/Admin |
| `Flows.Simulate` | `simulateFlow` | `POST /api/projects/{id}/flows/simulate` | `FlowSimulateRequest` | `{ status, trace }` | Editor/Admin |
| `Profiles.List` | `listArchitectureProfiles` | `GET /api/architecture-profiles` | None | `ArchitectureProfileDescriptor[]` | Viewer+ |
| `ProjectSettings.Put` | `updateProjectSettings` | `PUT /api/projects/{id}/settings` | `ProjectSettings` | `ProjectSettings` | Editor/Admin |

## 6. Permission matrix
| Role | View | Create | Edit | Delete | Action |
|---|---:|---:|---:|---:|---:|
| Admin | ST-11..13 | Lifecycle, Flow | Lifecycle, Flow, Profile pin | Lifecycle/Flow item | Validate, Simulate, Commit |
| Editor | ST-11..13 | Lifecycle, Flow | Lifecycle, Flow, Profile pin | Lifecycle/Flow item | Validate, Simulate, Commit |
| Viewer | ST-11..13 | None | None | None | Read-only |

## 7. Required UI states
- Loading, Empty, Error / 403 / 409 / 422 (`StatusMessage role="alert"`).
- Dirty draft guard áp dụng khi chuyển giữa `ST-11`, `ST-12`, `ST-13` nếu rời project.

## 8. Accessibility and interaction
- Keyboard order and focus return: Điều hướng tab và nút thêm/sửa state/transition hoàn toàn bằng bàn phím.
- Labels and screen-reader names: Đầy đủ label cho `fromState`, `trigger`, `toState`, `architectureProfileId`.
- Focus trap for modal: Dùng shared `Modal` nếu có dialog phụ.
- Error announcement: `StatusMessage` với `role="alert"`.
- Touch target, contrast and motion: Đạt WCAG 2.2 AA (`tokens.css`).

## 9. Browser acceptance
| Test ID | Role | Viewport | Action | Expected UI | Expected API/DB effect |
|---|---|---|---|---|---|
| FE-DT-01 | Editor | 1440 & 390 | Thêm transition ở `ST-11` và commit | Giữ nguyên sau reload | Revision mới lưu `workflows` |
| FE-DT-02 | Editor | 1440 & 390 | Vào `ST-12` từ nav, simulate, commit | Trace hiện đúng; lưu `businessFlows` | Revision mới lưu `businessFlows` |
| FE-DT-03 | Editor/Viewer | 1440 & 390 | Xem & đổi profile ở `ST-13` | Editor lưu được; Viewer chỉ đọc | `ProjectSettings` cập nhật |

## 10. Reuse and ownership
| Component/client/hook | Existing path | Reuse or new | Reason | Owner |
|---|---|---|---|---|
| `FlowEditorDialog`, `FlowCanvas`, `flow-api.ts` | `src/BusinessForge.Studio/src/features/business-definition/` | Reuse | Đã chạy trong `U05` | Business definition |
| `Tabs`, `Panel`, `FormField`, `DataTable` | `src/BusinessForge.Studio/src/shared/ui/` | Reuse | Component catalog | Studio UI |

## 11. Non-goals and unresolved questions
- Không thêm mock runtime metrics vào `ST-13` hay gộp `Flow` với `Lifecycle`.
