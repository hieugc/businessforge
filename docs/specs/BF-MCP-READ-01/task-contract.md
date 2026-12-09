# Task Contract — BF-MCP-READ-01

## 1. Metadata
Status: DRAFT

- Kind: backend; owner chưa phân công. Nguồn: [business baseline](../../architecture/business-baseline.md) và [audit MCP](../../architecture/ui/07-mcp-app-ui.md).
- Bằng chứng hiện tại: Engine stdio có `tools/list` trả 4 tên, không trả lời `initialize`; `tools/call describe_project` trả placeholder tool/server, không phải descriptor.

## 2. Business outcome
Agent được cấp quyền dùng 1 tool để biết đúng project, revision và manifest digest trong workspace hiện có, thay vì nạp cả repo hoặc đoán dữ liệu. Kết quả phải khớp Studio trên cùng snapshot.

## 3. Actors and permissions
| Actor | Allowed | Denied | Boundary |
|---|---|---|---|
| Người vận hành local | Chọn bằng cấu hình host một actor + workspace được phép | Tự tạo quyền bằng tool arguments | Host do người dùng kiểm soát, không mở cổng |
| Viewer/Editor/Admin đang active | `describe_project` | Sinh/áp dụng code, raw manifest, workspace khác | Server kiểm tra membership hiện hành |
| Actor thiếu, bất hoạt hoặc sai workspace | Không gọi tool nghiệp vụ | Mọi dữ liệu dự án | Fail closed |

## 4. Use cases and business rules
MCP-UC01: host khởi động và negotiate, chỉ hiện một tool. MCP-UC02: actor hợp lệ mô tả project trong workspace. MCP-UC03: input sai, quyền bị thu hồi, dữ liệu không có hoặc storage lỗi → trả lỗi có mã, không lộ dữ liệu.

## 5. Invariants and data effects
Không tạo job, ZIP, migration, project, branch/commit, approval hoặc file trong repo. Đọc theo targeted workspace/project. Metadata dùng database dev hiện có nếu được cấu hình, không tạo DB thứ hai. Mỗi descriptor là một snapshot nhất quán; không trộn entityCount cũ với revision mới.

## 6. Error and edge cases
INVALID_ARGUMENTS, FORBIDDEN, NOT_FOUND, DEPENDENCY_UNAVAILABLE, INTERNAL_ERROR; cancellation theo protocol. Project chỉ tồn tại workspace khác và project không có phải trả cùng NOT_FOUND sau khi caller đã được xác thực.

## 7. Scope and non-goals
Pha 1: stdio local, một host thật dùng fixture; một tool chỉ đọc. Không MCP Apps UI, không HTTP remote, không generic shell/file/SQL access, không write tools, không onboarding connector bên ngoài. Pha 2 đề xuất `pipeline_triage` đọc dữ liệu từ CLI canonical; pha 3 đề xuất review/generation có scope và approval riêng. Các pha sau không thuộc triển khai của spec này.

## 8. Independent acceptance criteria
| AC | Outcome | Tests |
|---|---|---|
| MCP-AC01 | Host negotiate thành công, list chỉ có describe_project | MCP-T01/T07 |
| MCP-AC02 | Một call trả descriptor đúng revision/manifest và count | MCP-T02/T03 |
| MCP-AC03 | Scope không thể bị thay bằng arguments; revoked bị chặn | MCP-T04 |
| MCP-AC04 | Không ghi dữ liệu/không tool ghi; lỗi safe machine-readable | MCP-T05/T06 |

## 9. Approved assumptions and open questions
Đây là spec, chưa phê duyệt implement. Chọn host thật đầu tiên ở pha review (Codex nếu hỗ trợ stdio); Antigravity là compatibility check riêng, không suy diễn đã connect.

## 10. Traceability
MCP-UC01..03 → [interface](interface-contract.md) → stdio → read port → [tests](test-spec.md).
