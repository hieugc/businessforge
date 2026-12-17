# Task Contract — BF-OPS-AGENT-REGISTRY-01

## 1. Metadata
- Title: Operations Audit Feed & Agent Registry (ST-24, AW-06, AW-07, AW-08)
- Kind: fullstack
- Owner: antigravity
- Source task: `docs/specs/BF-STUDIO-UI-01/support-adoption-contracts.md` / `BF-OPS-AGENT-REGISTRY-01`
- Approved Business Definition revision/SHA: `1bd30f8504fa31c9d290aa92fbe97124fe49f69a` (main)
- Contract revision/SHA: `aa3172134644e29f2a4c09d5a335e7585cda9f1c` (support_businessforge)

Status: DRAFT

- Shared context index: `docs/guides/agent-context.md`
- Canonical manifest and current acceptance evidence: `docs/specs/BF-STUDIO-UI-01/support-adoption-mapping.md` (`ST-24` audit feed BLOCKED, `AW-06`/`AW-07` Absence PASS, `AW-08` memory editor BLOCKED)

## 2. Business outcome
- **ST-24**: Admin/Viewer xem được dòng sự kiện kiểm toán bảo mật (`GET /api/operations/audit-events`) phát sinh từ thao tác thật (đổi role, cập nhật tool policy, duyệt revision, tạo/xóa skill), có lọc theo actor/action/thời gian và phân trang; không có badge tuân thủ giả lập.
- **AW-06**: Editor/Admin đăng ký, cập nhật và quản lý danh mục skills theo workspace (`GET/POST/PUT/DELETE /api/agent/skills`), tách bạch rõ với số liệu hiệu quả (`GET /api/evaluation/skills`).
- **AW-07**: Admin khai báo inventory tools (`GET/POST/PUT /api/operations/tools`) gắn với `ToolPolicy` hiện có (`GET/PUT /api/operations/policies`), không tự khám phá hay giả lập remote tool rows.
- **AW-08**: Editor/Admin đọc và chỉnh sửa có kiểm soát các mục ngữ cảnh/bộ nhớ phạm vi workspace (`GET/PUT/DELETE /api/operations/memory-entries` với `expectedVersion`) bên cạnh workflow checkpoints đang có.

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| Admin | Đọc audit feed; CRUD skills, tools, tool policies, memory entries | Đọc/ghi dữ liệu workspace khác | Workspace hiện tại (`workspace_id`) |
| Editor | Đọc audit feed (nếu cho phép) / skills / tools / memory; tạo/sửa skill và memory entry | Ghi tool policy (`403`); sửa/tạo tool inventory (`403`); xóa skill/memory (`403`) | Workspace hiện tại |
| Viewer | Đọc audit feed (theo quyết định mở), đọc skills/tools/memory | Mọi thao tác ghi/xóa (`403`) | Workspace hiện tại |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| UC-OP-01 | Mở Security Audit (`ST-24`) | JWT hợp lệ; lọc tùy chọn `actor`, `action`, `limit` | `GET /api/operations/audit-events` trả audit log thật theo workspace | R-OP-01 | Viewer+ hoặc Admin (cần chốt) |
| UC-OP-02 | Tạo/sửa/xóa skill (`AW-06`) | `skillKey` slug hợp lệ, chưa trùng | Lưu skill vào PostgreSQL, ghi audit event | R-OP-02 | Editor (create/update), Admin (delete) |
| UC-OP-03 | Khai báo tool & policy (`AW-07`) | `toolName` hợp lệ, liên kết `ToolPolicy` | Lưu tool inventory + policy theo workspace | R-OP-03 | `RequireAdmin` |
| UC-OP-04 | Đọc/cập nhật memory entry (`AW-08`) | `entryKey` hợp lệ; `expectedVersion` khớp bản hiện tại | Lưu entry mới/cập nhật version; mismatch trả `409` | R-OP-04 | Editor/Admin (write), Admin (delete) |

## 5. Invariants and data effects
- Stable IDs to preserve: `WorkspaceId` (Guid), `skillKey` (string), `toolName` (string), `entryKey` (string), `auditEvent.Id` (Guid).
- Data created/updated/deleted: Các bảng mới `security_audit_events`, `agent_skills`, `tool_inventory`, `workspace_memory_entries` trong Metadata PostgreSQL DB (`PROPOSED`).
- Transaction boundary: Mọi mutation ghi `agent_skills`, `tool_inventory`, `workspace_memory_entries` phải ghi kèm `security_audit_events` trong cùng EF Core transaction.
- Idempotency/concurrency behavior: `PUT /api/operations/memory-entries/{entryKey}` kiểm `expectedVersion` → `409 Conflict`.
- Rejected/denied request leaves DB unchanged: YES.
- Audit/event side effects: Mọi thao tác ghi thành công đều sinh audit event thật, không tạo audit event giả khi đọc.

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Validation failure | `skillKey`/`toolName`/`entryKey` rỗng hoặc vượt độ dài, `ttlHours <= 0` | `400 Bad Request` (`ProblemDetails`) | Unchanged | Yes after fix |
| Permission denied | Viewer ghi skill/memory; Editor ghi tool/policy | `403 Forbidden` | Unchanged | No |
| Stale revision/concurrency | `PUT .../memory-entries/{key}` gửi `expectedVersion` cũ | `409 Conflict` (`MEMORY_VERSION_CONFLICT`) | Unchanged | Yes after reload |
| Duplicate/idempotent request | `POST /api/agent/skills` trùng `skillKey` hoặc `POST /api/operations/tools` trùng `toolName` | `409 Conflict` | Unchanged | No |
| Dependency unavailable | PostgreSQL Metadata mất kết nối | `503 Service Unavailable` (`ProblemDetails`) | Unchanged | Yes |

## 7. Scope and non-goals
- In scope: `ST-24` audit feed, `AW-06` skills registry, `AW-07` tool registry, `AW-08` workspace memory entries + Studio views gắn vào `OperationsPanel` và `AgentWorkbench`.
- Explicitly out of scope: Vector DB / semantic embedding search cho memory; tự động chạy/execute tool từ xa từ trình duyệt; thay đổi công thức `GET /api/evaluation/skills`.

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| AC-OP-01 | Admin cập nhật một tool policy (`PUT /api/operations/policies`) | Mở `ST-24` Security Audit | Audit event tương ứng xuất hiện từ `GET /api/operations/audit-events` và giữ nguyên sau reload | `T-OP-01`, `T-OP-02` | Integration + Playwright |
| AC-OP-02 | Editor tạo skill `triage-helper` | Mở `AW-06` và reload | Skill xuất hiện từ `GET /api/agent/skills`; Viewer gọi `POST` bị `403` | `T-OP-03`, `T-OP-04` | Integration + Playwright |
| AC-OP-03 | Admin tạo tool `git_status` kèm policy | Mở `AW-07` | Tool hiển thị với policy thật; Editor gọi `POST /api/operations/tools` bị `403` | `T-OP-05` | Integration + Playwright |
| AC-OP-04 | Memory entry `release-notes` đang ở `version = 1` | Editor gửi `PUT` với `expectedVersion = 0` | Server trả `409`, DB giữ `version = 1` | `T-OP-06` | Integration + Playwright |

## 9. Approved assumptions and open questions
- Approved assumptions: `OperationsEcosystemEndpoints.cs` (`checkpoints`, `observability`, `policies`, `health`) và `AgentEvaluationEndpoints.cs` (`/api/evaluation/skills`) là hợp đồng đang chạy.
- Blocking questions:
  1. `ST-24`: Viewer có được đọc `GET /api/operations/audit-events` (như `observability` và `policies`) hay chỉ Admin được đọc?
  2. `AW-06`: Skill trong `agent_skills` có gắn ràng buộc sang danh sách `Agent` đang đăng ký (`/api/agent/agents`) hay độc lập theo workspace?
  3. `AW-08`: Có giới hạn dung lượng `valueJson` mỗi memory entry (ví dụ 64 KB) để tránh phình DB không?
- Behavior changes requiring approval: Thêm 4 nhóm endpoint mới, 4 bảng PostgreSQL mới + EF migration, và mount 4 view trong Studio.

## 10. Traceability
`Support ST-24/AW-06/AW-07/AW-08 → UC-OP-01..04 → OperationsEcosystemEndpoints / AgentSkillsEndpoints (PROPOSED) → OperationsEcosystemStore → PostgreSQL → T-OP-01..07`
