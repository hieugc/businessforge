# Task Contract — BF-DESIGN-TOOLS-01

## 1. Metadata
- Title: Lifecycle Designer, Execution Flow Entry & Architecture Profiles (ST-11, ST-12, ST-13)
- Kind: fullstack
- Owner: antigravity
- Source task: `docs/specs/BF-STUDIO-UI-01/support-adoption-contracts.md` / `BF-DESIGN-TOOLS-01`
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a` (main)
- Contract revision/SHA: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (support_businessforge)

Status: DRAFT

- Shared context index: `docs/guides/agent-context.md`
- Canonical manifest and current acceptance evidence: `docs/specs/BF-STUDIO-UI-01/support-adoption-mapping.md` (`ST-11`, `ST-13` Absence PASS; `ST-12` dedicated entry BLOCKED)

## 2. Business outcome
- **ST-11 (Entity Lifecycle)**: Editor xem và chỉnh sửa các state/transition của `workflows` (Stateless state-machine trong canonical Business IR) trên giao diện đồ họa/form rõ ràng, kiểm hợp lệ qua `/revisions/validate` và lưu qua `/revisions`.
- **ST-12 (Execution Flow Entry)**: Người dùng vào Execution Flow trực tiếp từ navigation (không phải đi vòng qua Graph dialog), kiểm/mô phỏng qua `/api/projects/{projectId}/flows/{validate,simulate}` và lưu `businessFlows` vào Business IR.
- **ST-13 (Architecture Profiles)**: Người dùng xem danh mục profile thật từ `GET /api/architecture-profiles` (`ArchitectureProfileCatalog`) và Editor/Admin chọn profile pin cho project qua `PUT /api/projects/{projectId}/settings`.
- **Bất biến kiến trúc**: `Execution Flow` (`businessFlows`), `Entity Lifecycle Workflow` (`workflows`), và `GenerationPlan` là 3 mô hình độc lập trong cùng một Business IR; không tạo compiler hoặc schema thứ hai.

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| Admin | Toàn quyền xem/validate/commit `workflows`, `businessFlows`, và cấu hình `architectureProfileId` trong settings | Sửa project ngoài workspace | Project trong workspace hiện tại |
| Editor | Xem/validate/commit `workflows`, `businessFlows`, và cập nhật project settings (`architectureProfileId`) | Sửa catalog `ArchitectureProfileCatalog` (read-only từ code/IR) | Project trong workspace hiện tại |
| Viewer | Đọc `workflows`, `businessFlows` và `GET /api/architecture-profiles` | Validate/simulate flow (`403`), commit revision (`403`), `PUT .../settings` (`403`) | Project trong workspace hiện tại |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| UC-DT-01 | Editor thêm state/transition trong `ST-11` | Manifest đã tải; entity hợp lệ | Cập nhật `workflows` trong draft, validate và commit revision mới | R-DT-01 | Editor/Admin |
| UC-DT-02 | Editor mở `ST-12` từ nav và chạy Simulate | Project hợp lệ; flow có 1 Start node | `POST /api/projects/{id}/flows/simulate` trả trace theo thứ tự; commit lưu `businessFlows` | R-DT-02 | Editor/Admin |
| UC-DT-03 | Editor đổi Architecture Profile ở `ST-13` | `profileId` + `version` tồn tại trong `ArchitectureProfileCatalog` | `PUT /api/projects/{id}/settings` lưu `architectureProfileId` + `version` mới | R-DT-03 | Editor/Admin |

## 5. Invariants and data effects
- Stable IDs to preserve: `ProjectId`, `RevisionId`, `EntityId`, `WorkflowId`, `FlowId`, `ArchitectureProfileId`.
- Data created/updated/deleted:
  - `ST-11` & `ST-12`: Tạo immutable `ProjectRevision` mới trong PostgreSQL (`POST /api/projects/{projectId}/revisions`).
  - `ST-13`: Cập nhật `ProjectSettings` (`PUT /api/projects/{projectId}/settings` tại `ProjectEndpoints.cs:378`).
- Transaction boundary: Revision commit dùng optimistic base revision + SHA-256; settings update dùng transaction hiện có.
- Idempotency/concurrency behavior: Stale base revision khi commit trả `409 Conflict` và giữ nguyên draft trên Studio.
- Rejected/denied request leaves DB unchanged: YES.
- Audit/event side effects: Ghi nhận revision mới hoặc cập nhật settings theo cơ chế hiện có.

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Validation failure | Workflow thiếu initial state, transition trỏ state lạ, hoặc Flow thiếu/thừa Start node | `422 Unprocessable Entity` | Unchanged | Yes after fix |
| Permission denied | Viewer gọi `flows/simulate`, `revisions`, hoặc `PUT .../settings` | `403 Forbidden` | Unchanged | No |
| Stale revision/concurrency | Commit `workflows`/`businessFlows` với `baseRevisionId` cũ | `409 Conflict` | Unchanged | Yes after reload |
| Unknown profile | `PUT .../settings` gửi `architectureProfileId` không có trong `ArchitectureProfileCatalog` | `400`/`422` (`ProblemDetails`) | Unchanged | Yes |

## 7. Scope and non-goals
- In scope: `ST-11` Lifecycle UI trên `workflows` IR, `ST-12` điểm vào riêng + nâng cấp theo `BF-FLOW-STUDIO-01`, `ST-13` `GET /api/architecture-profiles` + UI gắn `ProjectSettings`.
- Explicitly out of scope: Cho phép user tự tạo/sửa `ArchitectureProfileCatalog` runtime; gộp Flow và Workflow thành một schema; thay đổi `GenerationPlan` compiler.

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| AC-DT-01 | Project có entity `Order` | Editor thêm lifecycle transition trong `ST-11`, lưu và reload | Transition tồn tại trong revision mới; state lạ bị `422` | `T-DT-01`, `T-DT-02` | Integration + Playwright |
| AC-DT-02 | Project đang mở | Mở `ST-12` trực tiếp từ nav, tạo nhánh `If` và bấm Simulate | Trace đúng nhánh; lưu và reload vẫn giữ `businessFlows` | `T-DT-03` | Playwright |
| AC-DT-03 | `ArchitectureProfileCatalog` có profile chuẩn | Viewer xem `ST-13`; Editor đổi profile qua `PUT .../settings`; gửi profile lạ | Profile hợp lệ giữ sau reload; profile lạ bị từ chối; Viewer `403` | `T-DT-04`, `T-DT-05` | Integration + Playwright |

## 9. Approved assumptions and open questions
- Approved assumptions: `FlowEndpoints.cs`, `ProjectEndpoints.cs` (`/revisions`, `/settings`), và `ArchitectureProfileCatalog` (`Program.cs:163`) là hợp đồng đang chạy.
- Blocking questions:
  1. `ST-11`: Editor Lifecycle có cần hỗ trợ `Stateless` guard expression dạng text ngay trong Unit B1 hay chỉ giữ `fromState → trigger → toState` chuẩn trước?
  2. `ST-12`: Ngoài `Start`/`End`/`If` boolean hiện có, Unit B2 có bao gồm ngay `Switch` và các operator ngoài boolean từ `BF-FLOW-STUDIO-01` hay chỉ mở điểm vào riêng trước?
- Behavior changes requiring approval: Thêm endpoint `GET /api/architecture-profiles`, validate `ArchitectureProfileCatalog` trong `PUT /api/projects/{projectId}/settings` (nếu hiện chưa reject profile lạ), và mở route/tab riêng cho `ST-11`, `ST-12`, `ST-13` trong Studio.

## 10. Traceability
`Support ST-11/12/13 → UC-DT-01..03 → Business IR (workflows/businessFlows) / ArchitectureProfileCatalog → ProjectEndpoints / FlowEndpoints → T-DT-01..05`
