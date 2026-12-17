# Task Contract — BF-WORKSPACE-ADMIN-01

## 1. Metadata
- Title: Workspace, Users & Repository Administration (ST-03, ST-04, ST-05)
- Kind: fullstack
- Owner: antigravity
- Source task: `docs/specs/BF-STUDIO-UI-01/support-adoption-contracts.md` / `BF-WORKSPACE-ADMIN-01`
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a` (main)
- Contract revision/SHA: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (support_businessforge)

Status: DRAFT

- Shared context index: `docs/guides/agent-context.md`
- Canonical manifest and current acceptance evidence: `docs/specs/BF-STUDIO-UI-01/support-adoption-mapping.md` (`ST-03`, `ST-04`, `ST-05` ở trạng thái Absence PASS)

## 2. Business outcome
- **ST-04 (Users & Roles)**: Admin quản lý danh sách thành viên trong workspace hiện tại, tạo user mới, đổi vai trò (`Viewer`/`Editor`/`Admin`) và xóa user qua `/api/users` thật. Viewer/Editor bị chặn ở API (403) và không thấy thao tác tạo/đổi/xóa trong Studio.
- **ST-03 (Workspaces)**: Người dùng xem danh sách workspace mà mình có membership; Admin tạo workspace mới với slug duy nhất; người dùng chuyển workspace hoạt động qua API trả token/session phạm vi mới mà không rò rỉ dữ liệu project giữa hai workspace.
- **ST-05 (Repositories)**: Editor/Admin cấu hình và cập nhật repository binding cho project qua `/api/projects/{projectId}/repository-binding` với optimistic concurrency (`ExpectedVersion`), trạng thái unconfigured/connected lấy từ DB thật, không giả lập trạng thái Connected hay dry-run mock.

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| Admin | Xem/tạo/đổi role/xóa user trong workspace; xem/tạo workspace; đọc/cập nhật/xóa repository binding | Thao tác user hoặc project ngoài workspace hiện tại | Workspace hiện tại từ JWT claim `workspace_id` |
| Editor | Xem workspace có membership; chuyển workspace của mình; đọc/cập nhật repository binding của project trong workspace | Mọi thao tác `/api/users` (403); tạo workspace (403); xóa repository binding (403) | Workspace hiện tại |
| Viewer | Xem workspace có membership; đọc repository binding của project trong workspace | Mọi thao tác `/api/users` (403); tạo/đổi workspace (403 nếu không có membership); ghi repository binding (403) | Workspace hiện tại |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| UC-WA-01 | Admin mở Users & Roles (`ST-04`) | JWT hợp lệ có role `Admin` | Tải danh sách user thuộc `workspace_id` từ `GET /api/users` | R-WA-01 | `RequireAdmin` |
| UC-WA-02 | Admin tạo user hoặc đổi role (`ST-04`) | Username chưa tồn tại; role thuộc `{Viewer, Editor, Admin}` | `POST /api/users` trả 201; `PUT /api/users/{userId}/role` cập nhật cả user store và `WorkspaceMembershipService` | R-WA-02 | `RequireAdmin` |
| UC-WA-03 | Admin xóa user (`ST-04`) | Target user tồn tại và thuộc cùng `workspace_id`, không tự xóa chính mình | `DELETE /api/users/{userId}` trả 200; khác workspace trả 404 | R-WA-03 | `RequireAdmin` |
| UC-WA-04 | Người dùng mở Workspaces (`ST-03`) | JWT hợp lệ | `GET /api/workspaces` trả các workspace user có membership; không lộ workspace tenant khác | R-WA-04 | Authenticated |
| UC-WA-05 | Admin tạo hoặc user chuyển workspace (`ST-03`) | Slug hợp lệ, chưa trùng; target workspace có membership | `POST /api/workspaces` trả 201; `POST /api/workspaces/{workspaceId}/switch` cấp session mới | R-WA-05 | `RequireAdmin` (create) / Member (switch) |
| UC-WA-06 | Editor/Admin gắn repository binding (`ST-05`) | Project thuộc workspace; `ConnectionId` và `RepositoryId` hợp lệ | `PUT /api/projects/{projectId}/repository-binding` lưu binding có `Version` tăng dần | R-WA-06 | Editor/Admin |

## 5. Invariants and data effects
- Stable IDs to preserve: `User.Id` (string/Guid), `WorkspaceId` (Guid), `ProjectId` (string), `ConnectionId` (Guid), `RepositoryId` (long).
- Data created/updated/deleted:
  - `ST-04`: User records trong `IdentityService` / `FileUserStore` và `WorkspaceMembershipService` (`src/BusinessForge.ControlApi/Endpoints/UserEndpoints.cs:32-162`).
  - `ST-03`: Bảng `workspaces` và `workspace_memberships` trong PostgreSQL Metadata DB (`PROPOSED`).
  - `ST-05`: Bảng `repository_bindings` trong PostgreSQL Metadata DB thay cho `ConcurrentDictionary` hiện tại (`src/BusinessForge.ControlApi/GitHub/RepositoryBindingService.cs:26`).
- Transaction boundary: Cập nhật user + membership phải nhất quán; bind/update repository dùng transaction và kiểm tra `ExpectedVersion`.
- Idempotency/concurrency behavior: `PUT /api/projects/{projectId}/repository-binding` kiểm `ExpectedVersion` → mismatch trả `409 Conflict` (`ProblemDetails`).
- Rejected/denied request leaves DB unchanged: YES — mọi `400`/`403`/`404`/`409` trả về trước khi ghi DB.
- Audit/event side effects: Ghi audit event workspace khi tạo/đổi role/xóa user, tạo workspace, hoặc thay đổi repository binding (`PROPOSED`).

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Validation failure | Username trống, role lạ, slug workspace sai format, `RepositoryId <= 0` | `400 Bad Request` (`ProblemDetails`) | Unchanged | Yes after fix |
| Permission denied | Viewer/Editor gọi `/api/users*` hoặc `POST /api/workspaces`; Viewer gọi `PUT .../repository-binding` | `403 Forbidden` | Unchanged | No |
| Stale revision/concurrency | `PUT .../repository-binding` gửi `ExpectedVersion` cũ | `409 Conflict` (`REPOSITORY_BINDING_CONFLICT`) | Unchanged | Yes after reload |
| Duplicate/idempotent request | Tạo user trùng username hoặc workspace trùng slug | `409 Conflict` | Unchanged | No |
| Dependency unavailable | PostgreSQL Metadata mất kết nối khi đọc/ghi workspace hoặc binding | `503 Service Unavailable` (`ProblemDetails`) | Unchanged | Yes |

## 7. Scope and non-goals
- In scope: Studio UI cho `ST-04` gắn `/api/users` đang có; đề xuất API + UI cho `ST-03` Workspaces và `ST-05` Repository Bindings; hardening kiểm tra `WorkspaceId` ở `DELETE /api/users/{userId}`.
- Explicitly out of scope: Xác thực OAuth/MFA enrollment flow (cột MFA trong Support chỉ hiển thị `Not enrolled` nếu backend chưa có MFA); GitHub App OAuth installation flow mới; đẩy code tự động lên remote (thuộc `MainPublisher`).

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| AC-WA-01 | Admin đăng nhập vào workspace A; Viewer đăng nhập vào workspace A | Admin mở Users & Roles, tạo user mới và đổi role sang Editor; Viewer gọi `GET /api/users` | Admin thấy user mới và role sau reload; Viewer nhận `403` và không thấy thao tác admin | `T-WA-01`, `T-WA-02` | Playwright + Integration test |
| AC-WA-02 | Admin ở workspace A, user B thuộc workspace B | Admin workspace A gọi `DELETE /api/users/{userB}` | Server trả `404`, user B không bị xóa | `T-WA-03` | Integration test |
| AC-WA-03 | User có membership ở workspace A và B | Mở Workspaces (`ST-03`), chuyển sang workspace B | Token/context đổi sang B; danh sách project chỉ hiển thị project của B | `T-WA-04` | Playwright + Integration test |
| AC-WA-04 | Project chưa có repository binding | Editor mở `ST-05` (hoặc panel binding), lưu binding mới với `ExpectedVersion = null`; sau đó gửi lại `ExpectedVersion = 0` cũ | Lần 1 trả `200` với `Version = 1` và giữ nguyên sau reload; lần 2 trả `409` | `T-WA-05`, `T-WA-06` | Playwright + Integration test |

## 9. Approved assumptions and open questions
- Approved assumptions: `UserEndpoints.cs` (`GET/POST /api/users`, `PUT /api/users/{userId}/role`, `DELETE /api/users/{userId}`) là hợp đồng đang chạy cho `ST-04`.
- Blocking questions:
  1. `ST-03`: Khi user chuyển workspace qua `POST /api/workspaces/{workspaceId}/switch`, backend cấp JWT mới hay dùng header `X-Workspace-Id` kèm kiểm tra membership?
  2. `ST-04`: Có cần mở rộng `UserEndpoints` thêm trường `displayName` / `email` hay Studio chỉ render `username`, `role`, `workspaceId` theo DTO hiện tại?
  3. `ST-05`: Có cần endpoint `GET /api/git-connections` để chọn `ConnectionId` hay nhập/chọn từ danh sách connection đã cấu hình trong workspace?
- Behavior changes requiring approval: Thêm 3 endpoint `workspaces`, thêm 3–4 endpoint `repository-binding`, migration PostgreSQL cho `workspaces` và `repository_bindings`, và sửa `DELETE /api/users/{userId}` kiểm tra `WorkspaceId`.

## 10. Traceability
`Support ST-03/04/05 → UC-WA-01..06 → UserEndpoints / IRepositoryBindingPort / WorkspaceEndpoints (PROPOSED) → ControlApi → PostgreSQL → T-WA-01..06`
