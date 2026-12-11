# Elephant–Goldfish trong BusinessForge

**Hướng dẫn review, chưa kích hoạt plugin hay runner mới.** Giữ một entrypoint `/businessforge-pipeline` (SPEC → BUILD → VERIFY), .NET/React/MSBuild và Engine hiện tại. Business Definition versioned là nguồn nghiệp vụ; Business IR là bản typed đã biên dịch của revision đó; GenerationPlan là DAG build, không phải business Flow. Plugin nếu có hỗ trợ tác giả/reviewer, không sở hữu approval và không thay gate.

| Vai trò / skill tham khảo | Bước hiện có | Input → Output |
|---|---|---|
| Elephant: `egm-brainstorm`, `egm-draft` | SPEC | Business baseline + manifest + source thật → scope/roles, kiến trúc, typed interfaces/call graph, UI/copy/tokens, reuse decision và test oracle. Ghi theo templates repo, không tạo một authority song song. |
| Goldfish: `egm-review`, `egm-review-loop` | Review độc lập | Reviewer nhận input bất biến, kiểm business completeness, UI coverage, dependency/interface, reuse, tenant permissions, secret handling và independence của test. Trả finding có evidence và mức độ; không sửa scope hay expected để đạt xanh. |
| `egm-resolve`, `egm-drift-report` | SPEC revision và pre-BUILD | Tác giả xử lý finding, cập nhật spec hash, xin review lại phạm vi ảnh hưởng. So commit, source anchor, edge/interface và API; drift → quay về SPEC. |
| `egm-lite`, `egm-bootstrap` | Tài liệu/việc nhỏ, optional | Tái dùng template và policy hiện có; lite không có nghĩa bỏ qua quyền, lint, scope, review hoặc deploy gates. |
| Engine + VERIFY | BUILD theo hợp đồng | Claim/discover/reserve/ready → typed interface → RED/GREEN → validate; lint Studio chặn trùng primitive. Test kỳ vọng từ business, không sinh expected từ output. Clean-room ZIP là cổng riêng. |

## Hồ sơ trao giữa tác giả và reviewer

- **Input:** capability và use case IDs; business revision/digest hoặc nguồn yêu cầu; spec SHA-256, base/candidate SHA, ownership và file scope; reuse decision/component IDs; typed API/schema/role chính xác; AC → test/command/fixture/expected; frame ID, export hash khi UI yêu cầu. Dùng source links, đánh dấu PROPOSED/BLOCKED/NOTRUN nếu chưa có chứng cứ.
- **Output:** reviewer identity/model, xác nhận độc lập, input digest, finding ID/severity/source, expected/actual và quyết định `PASS / CHANGES_REQUIRED / BLOCKED / NOTRUN`. Nếu spec diff chạm finding trước, review lại. Không đưa dữ liệu thật, token, cấu hình bí mật hoặc fixture khách hàng ra ngoài.
- **Fail closed:** thiếu independent review bắt buộc, scope conflict, hash stale, frame thiếu approval, API chưa chốt hoặc finding chưa xử lý thì không bàn giao BUILD. Tự review không phải Goldfish PASS. Nếu client không thấy plugin/reviewer, giữ Goldfish NOTRUN và chuẩn bị hồ sơ cho một phiên reviewer độc lập. Không tự đặt role/reviewer hoặc báo đã chạy hai model.

## Dùng với repo này

1. Chọn lát cắt từ [ma trận business](../specs/BF-APPLICATION-FACTORY-01/business-spec-coverage.md). Đợt đầu đối chiếu Library CR-LIB-03 và CRM Lead List, không đổi 43 draft thành APPROVED.
2. Dùng `bash scripts/bf-pipeline.sh doctor`, `discover`, `ready`, `validate` theo [lệnh repo hiện có](agent-pipeline.md). Các lệnh chứng minh điều kiện cục bộ, không xác thực nghĩa spec, danh tính reviewer hoặc reproducibility giữa hai model. Đây là checklist, không tuyên bố đã thêm gate kỹ thuật.
3. Chỉ khi chạy thật mới đo cross-model độc lập: cùng input/hash/oracle/toolchain, so finding, thiếu yêu cầu và bytes phần generator deterministic. Không cam kết cùng prose hay mọi custom code giống byte. Tách PASS build, PASS visual, PASS runtime/clean-room và PASS release.

Đọc [audit EGM preflight và drift](../audits/BUSINESSFORGE-EGM-PREFLIGHT/README.md) trước khi chọn scope tích hợp.
