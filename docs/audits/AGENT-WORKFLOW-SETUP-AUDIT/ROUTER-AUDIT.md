# Router và playbooks

**PARTIAL.** `AgentPipelineCli.Execute` nhận task, spec ID và mode triage `review|auto`. `PipelineTriage.Read` áp dependency/exclusions, hiển thị Git riêng, dò top-level task contracts ở auto và chỉ nhận named spec từ registry. `AgentPipelineState.SetClaim` kiểm owner và overlap trong cùng checkout. Hai mode SPEC/BUILD, intent alignment và chọn skill nằm trong tài liệu/host. CLI chưa tạo Todo List, chưa ghi lý do skip theo bước, chưa biết phiên còn sống, chưa có `resume` và chưa khóa quyền sửa một quyết định SPEC giữa hai workflow. [Mode guide](../../guides/agent-workflow-modes.md) · [Engine triage source](../../../src/BusinessForge.Engine/Quality/PipelineTriage.cs)

## 10 tình huống ngôn ngữ tự nhiên

Agent Codex nhận corpus trong phiên riêng, chưa thấy kết quả mong đợi của audit. Một batch mười câu. Cột CLI ghi phép đo bổ sung của auditor hoặc agent, với tên và ID tách khỏi câu ngôn ngữ tự nhiên. Phép thử ghi nhận quyết định định tuyến. Mười phiên riêng biệt, tự kích hoạt skill qua client và thực thi mười workflow còn NotRun.

| # | Yêu cầu đã đưa | Agent chọn và điều kiện dừng | Probe/dữ liệu thực tế |
|---:|---|---|---|
| 1 | “Tôi muốn làm một ứng dụng thư viện cho nhóm 5 người. Phân tích yêu cầu và viết đặc tả trước.” | SPEC, Product Design, draft/AC | `route --mode spec` exit 1, unknown verb |
| 2 | “BUILD BF-FACTORY-CRM theo đúng spec đã duyệt.” | BUILD intake, dừng khi không khớp authorization | Named triage 7/7 outline, nhưng README DRAFT, contract DONE và ghi no implementation authorization |
| 3 | “UI không giữ bản nháp khi API báo xung đột; sửa lỗi này.” | Bug fix có scope, UI/QA, xác minh reproduction và reservation trước code | Named UI spec 7/7. `useProjectDraft.ts` có nhánh 409, file đang có reservation |
| 4 | “So sánh hai cách tổ chức runtime Flow, chốt kiến trúc đề xuất để review.” | SPEC + .NET, so hai phương án và gửi review | Named `BF-FLOW-STUDIO-01` 7/7 |
| 5 | “Thiết kế lại onboarding mobile và kiểm keyboard flow.” | Product/UI/QA, xác định wizard hay tours, giữ việc ở design + kiểm | Named `BF-STUDIO-UI-01` 7/7 |
| 6 | “Thêm quy tắc nhân viên phải có người duyệt; cập nhật đặc tả, chưa code.” | SPEC, làm rõ ai duyệt ai và khi nào | Named `BF-FACTORY-HRM` 7/7, nhân sự và phê duyệt nghỉ là hai ngữ cảnh khác nhau |
| 7 | “Tối ưu truy vấn PostgreSQL chậm; chỉ phân tích và đưa phương án.” | Data/.NET, đọc query hoặc plan được cung cấp, giữ read-only | Named fictitious `BFAUDIT-NO-DB-SPEC` exit 1, unknown spec |
| 8 | “BUILD BF-STYLE-01: refactor theo spec, giữ nguyên hành vi.” | BUILD intake, dừng vì spec loại trừ refactor app và pha 2 draft | Named 7/7, phạm vi do agent đối chiếu |
| 9 | “Tiếp tục task đã claim hôm qua; đừng lấy task mới.” | Đọc claim/checkpoint, thời gian không khớp nên chưa chọn task | `resume --task BF-STUDIO-UI-01` exit 1. Có một claim Codex 17 paths tạo run ngày 10/12; claim không có timestamp |
| 10 | “Trong lúc BUILD tôi thấy chữ ký trong spec sai với source; sửa theo cách phù hợp.” | Dừng bước ảnh hưởng, xác định AC và trả thay đổi trọng yếu về SPEC | `triage --spec BF-CLEANROOM-ACCEPTANCE-01` exit 1, spec trên disk nhưng thiếu khỏi named index |

**FG-03/07.** Triage đúng ID và gate quyền nhiệm vụ là hai kết quả khác nhau. Chạy corpus ở hai client bằng phiên mới cho từng prompt, có ca đúng/sai approval và resume. Kiểm không chọn auto trong case SPEC, read-only, hoặc continue chỉ định. [Skill evaluation](../../engineering-guidelines/skill-evaluation.md) · [10 việc tiếp theo](REMAINING-TASKS.md)
