# Task Contract — BF-GENERATED-APP-DESIGNER-01

## 1. Metadata
- Title: Generated Application UI Designer (ST-14, AP-01–08)
- Kind: fullstack
- Owner: antigravity
- Source task: `docs/specs/BF-STUDIO-UI-01/support-adoption-contracts.md` / `BF-GENERATED-APP-DESIGNER-01`
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a` (main)
- Contract revision/SHA: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (support_businessforge)

Status: DRAFT

- Shared context index: `docs/guides/agent-context.md`
- Canonical manifest and current acceptance evidence: `docs/specs/BF-STUDIO-UI-01/support-adoption-mapping.md` (`ST-14`, `AP-01..08` ở trạng thái Absence PASS)

## 2. Business outcome
- **ST-14 (App Designer Hub)**: Cung cấp điểm vào tập trung cho 8 công cụ thiết kế ứng dụng sinh ra (`AP-01..08`), hiển thị cấu trúc màn hình được lập kế hoạch từ `planGeneratedAppScreens` (`src/BusinessForge.Studio/src/features/generation/generated-app-designer.ts`) theo đúng Business IR đang chọn.
- **AP-01..08**: Mọi cấu hình Page/Nav (`AP-01`), Layout (`AP-02`), Form (`AP-03`), Table/Search (`AP-04`), Dashboard/Report (`AP-05`), Generated App Theme (`AP-06`), Component-API Binding (`AP-07`), và Permission/Extension Slots (`AP-08`) đều là **metadata gắn vào canonical Business IR** (`ProjectRevision`), được validate cùng Business Definition và được ModelGen emitter hiện có tiêu thụ khi sinh mã.
- **Bất biến cốt lõi**: UI action/button/route/column chỉ được phép sinh ra khi operation, field, và permission grant tương ứng tồn tại trong Business IR; không tạo compiler thứ hai, không tạo schema rời ngoài `BusinessDefinition`.

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| Admin | Xem/chỉnh/validate/commit mọi metadata UI trong Business IR; duyệt revision | Sửa project ngoài workspace | Project trong workspace hiện tại |
| Editor | Xem/chỉnh/validate/commit cấu hình `AP-01..08` trong Business IR của project | Thay đổi runtime Studio theme (`ST-16`) làm ảnh hưởng generated theme hoặc ngược lại | Project trong workspace hiện tại |
| Viewer | Đọc preview `ST-14` và cấu hình `AP-01..08` | Commit revision (`403 Forbidden`), enqueue generation (`403`) | Project trong workspace hiện tại |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| UC-GD-01 | Mở `ST-14` / `AP-01` / `AP-02` | Manifest đã tải; entity/feature tồn tại | Preview cây route/page và breakpoint layout khớp `planGeneratedAppScreens`; lưu thứ tự nav/layout vào Business IR | R-GD-01 | Editor/Admin |
| UC-GD-02 | Chỉnh Form/Table/Dashboard (`AP-03..05`) | Field và query operation đã khai báo trong entity/feature | Validate field/operation hợp lệ (`422` nếu trỏ field không tồn tại) và commit revision mới | R-GD-02 | Editor/Admin |
| UC-GD-03 | Chỉnh Theme/Binding/Slots (`AP-06..08`) | Token contrast đạt AA; slot ID hợp lệ | Lưu `uiTheme` / `extensionSlots` vào Business IR; regeneration bảo toàn custom slot bytes | R-GD-03 | Editor/Admin |

## 5. Invariants and data effects
- Stable IDs to preserve: `ProjectId`, `RevisionId`, `EntityId`, `FeatureId`, `OperationId`, `SlotId` (`crm.leads.summary`).
- Data created/updated/deleted: Metadata `uiDesign` / `presentation` nằm bên trong `ProjectRevision` (`POST /api/projects/{projectId}/revisions`). Không tạo bảng DB riêng cho page/form draft.
- Transaction boundary: Commit qua `POST /api/projects/{projectId}/revisions` với `baseRevisionId` và SHA-256 như Workbench.
- Idempotency/concurrency behavior: Stale `baseRevisionId` trả `409 Conflict`, giữ nguyên draft trong Studio.
- Rejected/denied request leaves DB unchanged: YES.
- Audit/event side effects: Revision mới được ghi theo pipeline hiện có.

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Validation failure | `AP-03`/`AP-04`/`AP-07` trỏ tới field hoặc operation không có trong Business IR | `422 Unprocessable Entity` | Unchanged | Yes after fix |
| Permission denied | Viewer gửi commit revision hoặc enqueue generation | `403 Forbidden` | Unchanged | No |
| Stale revision/concurrency | Commit cấu hình `AP-*` trên `baseRevisionId` cũ | `409 Conflict` | Unchanged | Yes after reload |
| Contrast violation | `AP-06` chọn cặp màu generated app dưới ngưỡng WCAG 2.2 AA | `422` / inline validation block | Unchanged | Yes |

## 7. Scope and non-goals
- In scope: `ST-14` và `AP-01..08` gắn với Business IR + ModelGen templates hiện có (`ResourceScreens.tsx`, `QueryShell.tsx`, `CreateForm.tsx`, `EditForm.tsx`, `PermissionActions.tsx`, `extensionRegistry.ts`, `tokens.css`).
- Explicitly out of scope: Tạo compiler/code-generator thứ hai; tạo SQL/schema riêng cho page builder ngoài `BusinessDefinition`; cho phép kéo thả component tự do gọi endpoint không có trong Business IR; role preview switcher giả lập quyền.

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| AC-GD-01 | Entity chỉ có `List` (không có `Create`) | Mở `ST-14`/`AP-01` và sinh code | Không có nút/route `Create`; custom slot `crm.leads.summary` được giữ nguyên sau regen | `GAD-T01`, `GAD-T02` | Studio unit + ModelGen tests |
| AC-GD-02 | Editor chỉnh cột hiển thị ở `AP-04` trỏ tới field không tồn tại | Gọi `POST /revisions/validate` | Server trả `422` với diagnostic path chính xác | `GAD-T03` | Integration test |
| AC-GD-03 | Editor chỉnh `AP-06` Theme hoặc `AP-03` Form layout và commit | Reload Studio và chạy Generation job | Cấu hình `AP-03/06` giữ nguyên; ZIP sinh ra phản ánh đúng cấu hình | `GAD-T04`, `GAD-T05` | Playwright + Generation E2E |

## 9. Approved assumptions and open questions
- Approved assumptions: `ModelGen/templates/frontend/*` và `generated-app-designer.ts` là nền tảng duy nhất để mở rộng.
- Blocking questions:
  1. `AP-01..08`: Phần metadata trình bày (`uiDesign`) lưu trực tiếp trong `BusinessDefinition` JSON schema hiện tại (cần nâng schema version có kiểm) hay tách thành section `presentation` tùy chọn trong cùng manifest?
  2. `AP-06`: Generated app theme editor có giới hạn ở tập semantic tokens cố định (`primary`, `surface`, `radius`) để đảm bảo deterministic regen không?
- Behavior changes requiring approval: Mở rộng Business IR schema cho `uiDesign` (`AP-01..08`), cập nhật ModelGen frontend templates để đọc metadata mới, và mount `ST-14`/`AP-01..08` vào Studio.

## 10. Traceability
`Support ST-14/AP-01..08 → UC-GD-01..03 → Business IR (ProjectRevision) → ModelGen templates/frontend/* → GAD-T01..05`
