# Task Contract — BF-FLOW-STUDIO-01

## 1. Metadata
Status: DRAFT

- Kind: fullstack; owner chưa phân công. Áp dụng Studio hiện có, không đổi Business Definition gốc.
- Nguồn: [Flow baseline](../../architecture/platform/v2-flow-upgrade.md), [manifest schema](../../../business/schema/project-manifest-v1.schema.json), [fixture](../../../business/examples/flows/crm_flow.json). Baseline source kiểm tại HEAD 6e02054.
- Phân biệt Execution Flow (node/edge), entity Workflow (chuyển trạng thái) và GenerationPlan (build DAG). Không dùng một editor để sửa nhầm ba loại đó.

## 2. Business outcome
Người dùng mở đúng project, thêm khối từ kho, nối cổng, cấu hình và thấy lỗi ngay tại khối; mô phỏng bằng dữ liệu mẫu trước khi lưu revision. Không bắt chỉnh JSON cho luồng cơ bản.

## 3. Actors and permissions
| Actor | Allowed | Denied | Scope |
|---|---|---|---|
| Viewer | Mở Flow đã lưu, xem graph và node details | Sửa, validate draft, mô phỏng draft, lưu, sinh gói | Workspace của phiên |
| Editor/Admin | Cấu hình draft, validate, simulate, lưu theo revision và quyền hiện có | Live callable/remote connector trong lát cắt này | Workspace/project do API xác nhận |
| Chưa đăng nhập/sai workspace | Không đọc/write project | Mọi thao tác | 401 chưa có phiên, 404 không lộ project khác |

## 4. Use cases and business rules
UC-F01 mở project và Flow; UC-F02 thêm/chọn/kéo node, nối branch, cấu hình, undo/redo; UC-F03 validate và mô phỏng fixture, xem trace; UC-F04 lưu revision bất biến hoặc đối chiếu conflict; UC-F05 nghiệm thu riêng luồng sinh/tải gói hiện có từ revision không chứa executable Flow chưa hỗ trợ.

## 5. Invariants and data effects
Event kéo tọa độ không đổi canonical digest; topology/parameter mới đổi draft. Chỉ hành động Lưu gửi commit. Validate/simulate không ghi DB hay gọi callable; server tái validate và CAS khi save. Chạy hai tab không ghi đè. Project cũ không có businessFlows giữ digest.

## 6. Error and edge cases
401/403/404/409/422/503 hiển thị khác nhau; error node/edge có link focus. Mạng timeout/hủy giữ draft, tap thêm/nối thay dragging ở touch và keyboard. Không hiện Completed như bằng chứng file tải được.

## 7. Scope and non-goals
Pha A: kiểm API hiện hành qua origin Studio trên fixture PostgreSQL, sửa contract sai theo test riêng nếu được duyệt. Pha B: canvas Start/End/If/Switch, kiểm và lưu; mô phỏng fixture tận dụng ModelGen, tách trace khỏi log. Callable được phép hiển thị read-only nếu có trong manifest, nhưng không thao tác thực. Chưa hỗ trợ live execution, loops/parallel, scheduler, webhook, plugin n8n hay tự động publish.

## 8. Independent acceptance criteria
- AC-F01 → F-01/F-02: route/method/types/status/body đúng, kiểm caller/workspace/DB, case chưa chạy ghi NotRun.
- AC-F02 → F-03/F-04: thêm/nối bằng drag và không cần drag; undo layout/semantic khác nhau và không ghi mạng trước thao tác rõ ràng.
- AC-F03 → F-05/F-06: compiler định vị lỗi và trace nhánh đúng; mô phỏng không gọi dịch vụ thật.
- AC-F04 → F-07: một tab lưu 201, một tab nhận 409 và giữ draft.
- AC-F05 → F-08: kiểm metadata và content riêng; SHA/size khớp, thiếu file có diagnosis, không suy ra ZIP runnable từ job status.

## 9. Approved assumptions and open questions
Thư viện canvas là đề xuất cần kiểm policy; chỉ cho triển khai sau review. Auth/manifest smoke hiện tại không đủ để kết luận mọi API đúng. Không dùng DB dev đang làm việc làm fixture ghi/xoá.

## 10. Traceability
UC-F01..05 → Flow manifest/revision → [typed ports](interface-contract.md) → [endpoint matrix](backend-spec.md) → [case và evidence](test-spec.md).
