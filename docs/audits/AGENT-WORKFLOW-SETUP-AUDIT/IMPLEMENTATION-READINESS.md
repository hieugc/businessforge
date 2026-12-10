# Scorecard và điều kiện vận hành

Thang 0–4 theo yêu cầu audit. Điểm 4 chỉ dành cho nhóm đạt kiểm chứng trong phạm vi vận hành đã nêu. Điểm 3 dành cho năng lực đã triển khai nhưng bằng chứng vận hành còn thiếu. Các nhóm giao nhau có thể góp vào nhiều cột, còn Overall tính từng nhóm đúng một lần.

| # | Nhóm | Điểm | Bằng chứng quyết định |
|---:|---|---:|---|
| 1 | Router | 2 | Triage chạy, corpus 10 ý định thực hiện có hướng dẫn. Chưa có mode router cưỡng chế. [Router](ROUTER-AUDIT.md) |
| 2 | Specification Factory | 2 | Pilot tạo 7 tệp. Gate chỉ kiểm outline, chưa kiểm ngữ nghĩa xuyên lớp và approval pin. [SPEC](WORKFLOW-01-AUDIT.md) |
| 3 | Implementation Factory | 2 | Agent độc lập lập kế hoạch. `ready` nhận approval tự khai trong fixture. [BUILD](WORKFLOW-02-AUDIT.md) |
| 4 | Business Skills | 2 | Product design và phân tích nghiệp vụ có hướng dẫn. Chưa có eval riêng cho business lifecycle và exception modeling. [Skills](SKILLS-AUDIT.md) |
| 5 | Architecture Skills | 2 | Có hướng dẫn 5 lớp, typed boundary và pilot ADR. Arena, prototype và cross-model judging chưa chạy. [Poteto](POTETO-METHODOLOGY-GAP.md) |
| 6 | UI/UX Skills | 2 | Có token/a11y guidance và browser tool chạy. Ca Studio có lỗi contrast, visual app pilot chưa chạy. [Verification](VERIFICATION-RESULTS.md) |
| 7 | Fullstack Skills | 2 | Có quy tắc .NET/React/DB và toolchain, thiếu thử vòng đầy đủ qua ZIP. [Skills](SKILLS-AUDIT.md) |
| 8 | QA Skills | 2 | Có cấu trúc test và scoped checks; RED/GREEN chưa cưỡng chế, test DB bị chặn. [Verification](VERIFICATION-RESULTS.md) |
| 9 | Agent Roles | 2 | Hai agent thử handoff có hướng dẫn, thiếu quyền runtime theo vai trò. [Roles](AGENT-ROLES-AUDIT.md) |
| 10 | Tool Registry | 2 | Registry và các probe thực thi được; doctor chỉ kiểm tệp và môi trường mặc định sai SDK. [Tools](TOOLS-AUDIT.md) |
| 11 | Memory & Context | 2 | Kiểm digest và stale receipt; tiếp tục bằng checkpoint thủ công. [Memory](MEMORY-AUDIT.md) |
| 12 | Playbook Engine | 1 | Các steps ở guide/skill. Chưa có planner ghi step state và lý do skip. [Router](ROUTER-AUDIT.md) |
| 13 | Worktree Coordination | 2 | Cô lập file qua Git và reservation nội bộ chạy được, trùng reservation giữa worktree. [Memory](MEMORY-AUDIT.md) |
| 14 | Verification Engine | 2 | Scoped tests, CI và browser chạy. Gate không bắt RED/TDD, ngoài phạm vi hoặc acceptance bằng máy. [Verification](VERIFICATION-RESULTS.md) |
| 15 | Acceptance & Release | 2 | Có chính sách release, receipt local từ chối suy ra release. ZIP E2E chưa chạy, quyền nhánh chưa xác minh đầy đủ. [BUILD](WORKFLOW-02-AUDIT.md) |

| Roll-up | Nhóm tính | Điểm | Quyết định |
|---|---|---:|---|
| Overall | 1–15 | **29/60 (48%)** | **NOT_READY** |
| Workflow 01 | 1, 2, 4, 5, 6, 9, 11, 12 | **15/32 (47%)** | Draft có người review |
| Workflow 02 | 1, 3, 7, 8, 9, 10, 11, 12, 13, 14, 15 | **21/44 (48%)** | Lập kế hoạch và thao tác cục bộ có giám sát |
| Agent Platform | 1, 9–15 | **15/32 (47%)** | Phối hợp và phục hồi thủ công |

**Critical blockers** là FG-01, chưa có clean-room acceptance trên source ZIP, và FG-02, chưa ràng buộc approval vào SPEC version. Hai điều kiện này chặn quyết định READY bất kể điểm.

**Chưa kiểm chứng** gồm 10 phiên activation độc lập, model nhẹ chỉ dùng spec, benchmark chéo model, semantic drift check, RED business bắt buộc, DB/ZIP runtime, resume sau side effect, cross-machine, review độc lập theo candidate và release thực tế. [Ma trận theo năng lực](FEATURE-COMPLETENESS-MATRIX.csv)
