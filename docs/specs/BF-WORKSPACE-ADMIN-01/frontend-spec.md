# Frontend Technical Specification — BF-WORKSPACE-ADMIN-01

## 1. Screen and route
- App: BusinessForge Studio (`src/BusinessForge.Studio`)
- Route and route params: Tích hợp vào navigation shell của `WorkspaceDashboard.tsx`:
  - `ST-03` Workspaces (`section: 'workspaces'`, hoặc selector/directory từ topbar)
  - `ST-04` Users & Roles (`section: 'users'`, chỉ hiện khi `session.role === 'Admin'`)
  - `ST-05` Repositories (`section: 'repositories'` hoặc trong Project settings/workbench)
- Entry point and owning feature folder: `src/BusinessForge.Studio/src/app/shell/WorkspaceDashboard.tsx`, `src/features/users/`, `src/features/workspaces/`, `src/features/projects/`.
- Existing screen/component to reuse: `AppShell`, `PageHeader`, `DataTable`, `FormField`, `Modal`, `Badge`, `Button`, `StatusMessage`, `Panel`, `project-catalog.ts` (`describeRepositoryBinding`, `loadRepositoryBinding`, `saveRepositoryBinding`).
- Supported viewport sizes: `1440x900` (desktop) và `390x844` (mobile).

- Surface and state of evidence: Support prototype (`ST-03`, `ST-04`, `ST-05`) tại `references/support_businessforge/src/features/overview/StudioCoreScreens.tsx:571-960`.
- Layout preset, dimensions and semantic tokens: Theo `tokens.css` của Studio (`--bf-color-surface`, `--bf-color-text`, `--bf-color-primary`, `--bf-color-border`).
- Exact baseline revision and one proposed visual test/fixture ID: Support `@aa317213` — `tests/E2E/studio-support-admin.cjs` (`PROPOSED`).

### UI design handoff (OpenPencil route only)

- Route: Direct BUILD from approved Support visual handoff (`BF-STUDIO-UI-01` pinned screenshots tại `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-03`, `ST-04`, `ST-05`). OpenPencil fields marked N/A because Support screenshots serve as the owner-approved visual reference.
- Revision binding: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (`ST-03`, `ST-04`, `ST-05`).
- Frames:
  - `ST-03`: `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-03/desktop-1440x900.png` & `mobile-390x844.png`
  - `ST-04`: `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-04/desktop-1440x900.png` & `mobile-390x844.png`
  - `ST-05`: `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-05/desktop-1440x900.png` & `mobile-390x844.png`
- Existing token/component mapping and reusable assets: `DataTable`, `FormField`, `Modal`, `Badge`, `Button`, `StatusMessage` từ `src/BusinessForge.Studio/src/shared/ui/`.
- Review and fallback: Fallback local screenshots nằm ngay trong `references/support_businessforge/docs/frontend/acceptance/screenshots/ST-0{3,4,5}/`.
- Verification: `AC-WA-01`, `AC-WA-03`, `AC-WA-04` kiểm bằng Playwright thật ở `1440x900` và `390x844` kèm a11y.

## 2. Component tree
```text
WorkspaceDashboard
├── AppShell (navigation + workspace context)
├── WorkspacesView (ST-03, PROPOSED)
│   ├── PageHeader + CreateWorkspaceButton (Admin only)
│   ├── WorkspaceCardGrid / Panel
│   └── CreateWorkspaceModal (Modal + FormField)
├── UsersAdminView (ST-04, PROPOSED, Admin only)
│   ├── PageHeader + CreateUserButton
│   ├── DataTable (users: username, role select, actions)
│   └── CreateUserModal (Modal + FormField)
└── RepositoryConnectionsView (ST-05, PROPOSED)
    ├── PageHeader + ConnectRepositoryButton (Editor/Admin)
    ├── Panel / StatusMessage (unconfigured vs configured binding)
    └── BindRepositoryModal (Modal + FormField)
```

## 3. State ownership
| State | Type | Owner | Source | Lifetime | Update function | Reset condition |
|---|---|---|---|---|---|---|
| `users` | Server/query | `UsersAdminView` | `GET /api/users` | Active section | `refreshUsers()` | Sign-out / switch workspace |
| `workspaces` | Server/query | `WorkspacesView` | `GET /api/workspaces` | Session | `refreshWorkspaces()` | Sign-out |
| `repoBinding` | Server/query | `RepositoryConnectionsView` | `GET /api/projects/{id}/repository-binding` | Active project | `saveRepositoryBinding()` | Project change / sign-out |

## 4. User actions and function call graph
| Action ID | User action | Component handler | Function | API operation | Success state | Failure state |
|---|---|---|---|---|---|---|
| FE-A01 | Admin tạo user | `handleCreateUser` | `usersApi.createUser` | `POST /api/users` | Đóng modal, reload list | Inline error `StatusMessage` |
| FE-A02 | Admin đổi role user | `handleRoleChange` | `usersApi.updateUserRole` | `PUT /api/users/{id}/role` | Badge/select cập nhật | Khôi phục role cũ + báo lỗi |
| FE-A03 | User chuyển workspace | `handleSwitchWorkspace` | `workspacesApi.switchWorkspace` | `POST /api/workspaces/{id}/switch` | Cập nhật session, reload projects | Báo lỗi 403/404 |
| FE-A04 | Editor lưu repo binding | `handleSaveBinding` | `saveRepositoryBinding` | `PUT /api/projects/{id}/repository-binding` | Hiển thị origin/branch/version | 409 conflict giữ form + nút reload |

```mermaid
flowchart TD
    USER["Admin / Editor click"] --> HANDLER["Feature handler"]
    HANDLER --> VALIDATE["Client required validation"]
    VALIDATE --> API["usersApi / workspacesApi / project-catalog"]
    API --> SERVER["ControlApi authorization + DB commit"]
    SERVER --> RESULT["Reload scoped list / update session"]
```

## 5. API contract
| Operation ID | Client function | Method/path | Request | Response | Permission |
|---|---|---|---|---|---|
| `Users.List` | `usersApi.listUsers` | `GET /api/users` | None | `UserSummary[]` | Admin |
| `Users.Create` | `usersApi.createUser` | `POST /api/users` | `{ username, password, role }` | `UserSummary` | Admin |
| `Users.UpdateRole` | `usersApi.updateUserRole` | `PUT /api/users/{userId}/role` | `{ role }` | `UserSummary` | Admin |
| `Users.Delete` | `usersApi.deleteUser` | `DELETE /api/users/{userId}` | None | `{ message }` | Admin |
| `Workspaces.List` | `workspacesApi.listWorkspaces` | `GET /api/workspaces` | None | `WorkspaceSummary[]` | Authenticated |
| `Workspaces.Switch` | `workspacesApi.switchWorkspace` | `POST /api/workspaces/{id}/switch` | None | `{ token, workspaceId, role }` | Member |
| `RepoBinding.Get` | `loadRepositoryBinding` | `GET /api/projects/{id}/repository-binding` | None | `Versioned<RepositoryBinding> \| null` | Viewer+ |
| `RepoBinding.Put` | `saveRepositoryBinding` | `PUT /api/projects/{id}/repository-binding` | `RepositoryBinding + expectedVersion` | `Versioned<RepositoryBinding>` | Editor/Admin |

## 6. Permission matrix
| Role | View | Create | Edit | Delete | Action |
|---|---:|---:|---:|---:|---:|
| Admin | ST-03/04/05 | User, Workspace | User Role, Repo Binding | User, Repo Binding | Switch Workspace |
| Editor | ST-03/05 | None | Repo Binding | None | Switch Workspace |
| Viewer | ST-03/05 | None | None | None | Switch Workspace |

## 7. Required UI states
- Loading: skeleton / disabled controls với `aria-busy`.
- Empty: `EmptyState` rõ ràng (vd. chưa cấu hình repository binding).
- Error / Forbidden (403) / Conflict (409) / Network failure: hiển thị qua `StatusMessage` có `role="alert"`; không dùng demo RBAC banner hay fake connected status.
- Stale 409 trên repository binding: giữ nguyên giá trị đang nhập và cho phép reload binding mới nhất.

## 8. Accessibility and interaction
- Keyboard order and focus return: Mở modal focus vào field đầu tiên; đóng modal (Escape/Cancel) trả focus về nút mở.
- Labels and screen-reader names: Mọi `FormField` và `<select>` role đều có `label` / `aria-label` rõ ràng (vd. `Role for {username}`).
- Focus trap for modal: Dùng shared `Modal` đã có focus trap.
- Error announcement: `StatusMessage` với `role="alert"`.
- Touch target, contrast and motion: Đạt WCAG 2.2 AA (`tokens.css`), không tràn ngang ở `390x844`.

## 9. Browser acceptance
| Test ID | Role | Viewport | Action | Expected UI | Expected API/DB effect |
|---|---|---|---|---|---|
| FE-WA-01 | Admin | 1440 & 390 | Mở Users & Roles, tạo user mới, đổi role sang Editor | Hàng mới hiện đúng role sau reload | User lưu trong store + membership cập nhật |
| FE-WA-02 | Viewer | 1440 | Kiểm tra nav & gọi API | Không thấy Users Admin nav; API trả 403 | DB unchanged |
| FE-WA-03 | Editor | 1440 & 390 | Mở Repositories, lưu binding, thử stale save | Lần 1 hiện Connected/origin; lần 2 báo 409 | Binding lưu trong PostgreSQL |

## 10. Reuse and ownership
| Component/client/hook | Existing path | Reuse or new | Reason | Owner |
|---|---|---|---|---|
| `DataTable`, `FormField`, `Modal`, `Button`, `Badge` | `src/BusinessForge.Studio/src/shared/ui/` | Reuse | Tuân thủ component catalog & frontend-lint | Studio UI |
| `loadRepositoryBinding`, `saveRepositoryBinding` | `src/BusinessForge.Studio/src/features/projects/project-catalog.ts` | Reuse | Đã có client helper chuẩn | Projects feature |
| `usersApi` | `src/BusinessForge.Studio/src/features/users/users-api.ts` | New (`PROPOSED`) | Gắn vào `/api/users` đang có | Users feature |

## 11. Non-goals and unresolved questions
- Không port thanh `RBAC UI Preview (DEMO ONLY)` hoặc `[MOCK / PENDING BACKEND]` từ `StudioCoreScreens.tsx:742,944`.
- Không hiển thị cột `MFA` giả nếu backend chưa có dữ liệu MFA thật.
