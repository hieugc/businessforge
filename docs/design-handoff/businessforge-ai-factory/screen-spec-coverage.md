# BusinessForge · Ma trận đủ/thiếu spec từng màn

Đã bổ sung [spec nháp theo ID](screen-specs/README.md) và [ma trận đối chiếu 34 nhóm nghiệp vụ](../../specs/BF-APPLICATION-FACTORY-01/business-spec-coverage.md). Ma trận dưới theo dõi khoảng trống về frame/review/runtime, không có nghĩa chưa có file.

Baseline source e9e630f. Đây là **kiểm kê và danh sách lỗ hổng**, không phải 43 spec hoàn chỉnh. Master IA có 25 ST + 10 AW + 8 AP = **43 ID màn/vùng**, không phải 43 route. Các ID dưới đây lấy đúng tên từ [Master IA](../../specs/BF-APPLICATION-FACTORY-01/studio-information-architecture.md).

Không đem danh mục này giao BUILD. “Chưa khóa spec” nghĩa là chưa đủ đầu ra chung Pencil/Codex/Anti; không phủ nhận tài liệu UX hoặc code đã có. Tại lát cắt đã rà, [Chi tiết Task](task-detail-screen-spec.md) là bản nháp, chưa có frame đã duyệt. Ảnh concepts quyết định hình thức; source/contract quyết định hành vi và quyền.

### Studio · 25 ID

| ID | Màn/vùng | Trạng thái handoff | Phần còn thiếu cần ghi rõ |
| --- | --- | --- | --- |
| ST-01 | Overview | DRAFT · chưa chốt frame/hand-off | Chốt vị trí sidebar/header/card và quy tắc ẩn metric chưa có nguồn. |
| ST-02 | Projects | DRAFT · chưa chốt frame/hand-off | Tách danh sách, tạo, mở và sửa; ghi rõ slug trùng, persistence và bước onboarding. |
| ST-03 | Workspaces | DRAFT · chưa chốt frame/hand-off | Chốt picker/modal, đổi workspace và mặt nạ loading; chưa giả định API chuyển workspace đã sẵn sàng. |
| ST-04 | Users & Permissions | DRAFT · chưa chốt frame/hand-off | Tách roster, sửa role và xác nhận thu hồi; nối quyết định đến quyền server. |
| ST-05 | Repository Connections | DRAFT · chưa chốt frame/hand-off | Vẽ danh sách và connection detail; chưa có đủ hợp đồng kết nối thật, không vẽ auth như đã chạy. |
| ST-06 | Settings | DRAFT · chưa chốt frame/hand-off | Tách tùy chọn cá nhân / project / workspace; ghi field, quyền và save của từng phạm vi. |
| ST-07 | Business Definition | DRAFT · chưa chốt frame/hand-off | Đặc tả cây bên trái, editor, trạng thái draft, lưu, JSON và điều hướng khi chưa lưu. |
| ST-08 | Entities & Relationships | DRAFT · chưa chốt frame/hand-off | Chốt cây entity, editor field, quan hệ và ERD; ghi ID, keyboard, lỗi dangling. |
| ST-09 | Features & Rules | DRAFT · chưa chốt frame/hand-off | Tách Query/Command/Rules; field/operator, kiểm mẫu, lỗi và nguồn operation ID. |
| ST-10 | Permissions | DRAFT · chưa chốt frame/hand-off | Tách edit grant, diff, phê duyệt và receipt; exact revision, 403/409. |
| ST-11 | Workflow Designer | DRAFT · chưa chốt frame/hand-off | Đặc tả lifecycle, trạng thái, guard, transition và lỗi; khác execution flow. |
| ST-12 | Execution Flow | DRAFT · chưa chốt frame/hand-off | Chốt palette/canvas/inspector/trace, thao tác keyboard, undo/redo, giới hạn validate/simulate/emit. |
| ST-13 | Architecture Profiles | DRAFT · chưa chốt frame/hand-off | Chốt chọn profile, phiên bản, so sánh, lý do không tương thích và nguồn capability. |
| ST-14 | Application Designer | DRAFT · chưa chốt frame/hand-off | Bổ sung shell builder, split preview/inspector và luồng author/save/preview; xem AP-01–08, không coi là chạy thật. |
| ST-15 | Component Catalog | DRAFT · chưa chốt frame/hand-off | Chốt filter, component detail, biến thể, availability Studio/generated/MCP; không gộp với Templates. |
| ST-16 | Design System | DRAFT · chưa chốt frame/hand-off | Chốt trang token/component, Light/Dark/System, sources và contrast; không gộp AP-06. |
| ST-17 | Generation Pipeline | DRAFT · chưa chốt frame/hand-off | Chốt DAG/stage list, legend, dependency/blocked, nguồn event theo job; không giả stage runtime. |
| ST-18 | Generation Jobs | DRAFT · chưa chốt frame/hand-off | Tách danh sách job và chi tiết; khóa scope/attempt, terminal/polling, phân trang nếu API hỗ trợ. |
| ST-19 | Build & Test Results | DRAFT · chưa chốt frame/hand-off | Chốt thứ tự bảng check, kết quả NotRun/Skipped/Blocked/Pass/Fail và evidence drawer. |
| ST-20 | Artifacts | DRAFT · chưa chốt frame/hand-off | Chốt list/detail/preview/download, ZIP/hash, unsupported/expired/denied; scope job vs cross-job. |
| ST-21 | Release & Acceptance | DRAFT · chưa chốt frame/hand-off | Tách candidate review, clean-room, release confirmation và receipt; khóa revision/hash và vai trò. |
| ST-22 | Logs | DRAFT · chưa chốt frame/hand-off | Chốt filter, paging, trace/detail, redaction, empty/denied; log query phải có nguồn thật. |
| ST-23 | Observability | DRAFT · chưa chốt frame/hand-off | Chốt metric, time range, stale/unavailable, drill-down, bảng thay biểu đồ. |
| ST-24 | Security Audit | DRAFT · chưa chốt frame/hand-off | Chốt event list, immutable detail, scope/role, redaction và audit truy cập. |
| ST-25 | System Health | DRAFT · chưa chốt frame/hand-off | Giữ liveness Control API tách khỏi readiness; quy tắc unknown/stale và thời điểm cập nhật. |

### Agent Workbench · 10 ID

| ID | Màn/vùng | Trạng thái handoff | Phần còn thiếu cần ghi rõ |
| --- | --- | --- | --- |
| AW-01 | Specification Factory | DRAFT · chưa chốt frame/hand-off | Lập mô tả riêng cho 11 tab trong source; ghi tab dùng chung editor, không gọi là chức năng độc lập. |
| AW-02 | Implementation Factory | DRAFT · chưa chốt frame/hand-off | Lập mô tả riêng cho 11 tab; Task Detail có bản nháp, các tab dùng chung panel vẫn cần xác định đích. |
| AW-03 | Agent Dashboard | DRAFT · chưa chốt frame/hand-off | Tách danh sách agent và inspector; nguồn last action, block/next, tools/skills và số liệu không biết. |
| AW-04 | Task Board | DRAFT · [Chi tiết Task](task-detail-screen-spec.md) | Chốt lọc/order, item chọn, dependency, claim và chọn/narrow; tham chiếu spec Chi tiết Task dưới scope giao nhau AW-02/AW-04. |
| AW-05 | Agent Runs | DRAFT · chưa chốt frame/hand-off | Tách run list, step timeline, output; checkpoint resume và điều kiện cancel thật. |
| AW-06 | Skills Registry | DRAFT · chưa chốt frame/hand-off | Chốt list, detail, source/version, skill thực nạp vs có sẵn; chưa cam kết gateway. |
| AW-07 | Tool Registry | DRAFT · chưa chốt frame/hand-off | Chốt grants/effective permissions, tool detail/schema, MCP/server scope và quyền; không lộ token. |
| AW-08 | Memory & Context | DRAFT · chưa chốt frame/hand-off | Chốt checkpoint list/detail, hết hạn, đổi model, scope/owner và dữ liệu nhạy cảm; cross-model không suy từ UI. |
| AW-09 | Review & Approval | DRAFT · chưa chốt frame/hand-off | Chốt queue/timeline/diff, exact spec/candidate revision, self-approval và stale-state. |
| AW-10 | Evaluation Results | DRAFT · chưa chốt frame/hand-off | Tách run list/scorecard và đối chiếu; map bảy tab Evaluation thật bên dưới; chạy live không suy từ mock. |

### Generated App Designer · 8 ID

| ID | Màn/vùng | Trạng thái handoff | Phần còn thiếu cần ghi rõ |
| --- | --- | --- | --- |
| AP-01 | Page and Navigation Builder | DRAFT · chưa chốt frame/hand-off | Chốt tree page/route, field/label, thêm/xóa/reorder, trùng route và quyền; binding đề xuất. |
| AP-02 | Layout and Responsive Preview | DRAFT · chưa chốt frame/hand-off | Chốt desktop canvas/inspector và breakpoint switcher, reorder keyboard, trạng thái preview; binding đề xuất. |
| AP-03 | Form Designer | DRAFT · chưa chốt frame/hand-off | Chốt palette/field inspector, required/validation/save và error từ server; binding đề xuất. |
| AP-04 | Table and Search/Filter Builder | DRAFT · chưa chốt frame/hand-off | Chốt cột, search/filter/sort/page, operators theo API và empty/denied; binding đề xuất. |
| AP-05 | Dashboard, Chart and Report Builder | DRAFT · chưa chốt frame/hand-off | Chốt KPI/chart/report, nguồn query, typed axes, table thay thế và điều kiện export; binding đề xuất. |
| AP-06 | Theme Editor | DRAFT · chưa chốt frame/hand-off | Chốt editor token, mode Light/Dark/System, contrast, reset và preview; binding đề xuất. |
| AP-07 | Component and API Binding | DRAFT · chưa chốt frame/hand-off | Chốt màn mapping version/component/IR/OpenAPI và lỗi kiểu/missing, khi nào chặn emit. |
| AP-08 | Permission-aware Actions and Extension Slots | DRAFT · chưa chốt frame/hand-off | Chốt hành động theo grant và extension slots, quyền server, tương thích regenerate và bảo toàn custom. |

## Những phần 43 ID không đếm hết

Không cộng thẳng các mục dưới đây vào 43: một số là alias/chiếu con của cùng màn. Mục nào có hành vi riêng cần spec dưới ID cha hoặc ID bổ sung, có cột loại: route / tab / inspector / dialog / biến thể.

| Nhóm ngoài hoặc chi tiết hơn master | Phải tách khi lập spec | Ranh giới kiểm chứng |
| --- | --- | --- |
| Đăng nhập, tài khoản và phiên | Sign In, lỗi 401/dịch vụ, session expiry, menu tài khoản, đăng xuất với draft | ST-UI-001, UIX-04; không suy có reset mật khẩu hay Email login. |
| Tạo/mở dự án và tour | Wizard Quick Start/Advanced, chọn profile, từng bước save + enqueue, resume khi lỗi một phần; User Onboarding Tour và Guide entry | OnboardingWizard/OnboardingModal, feature-onboarding-tours.md; tour là overlay, không tự cộng thành route. |
| Business Workbench | API Validation, Rule Tests, JSON Source, Revision Comparison, Declared Permission Diff, Stored Revision Review; Business Graph/Impact, ERD và Sequence | ST-UI-008–017; còn cần chọn alias tới ST-07–12 thay vì tạo hai spec mâu thuẫn. |
| Catalog và trợ giúp | Template Catalog, Factory Views Inventory đọc-only, Guide Modal / Guide Workbench, hướng dẫn 3D và fallback chữ | ST-UI-019–021; không gộp Template Catalog với ST-15. |
| Agent Workbench — Spec Factory | 1 Inbox; 2 Analysis; 3 Research; 4 Arena; 5 Candidates; 6 Review; 7 Prototype; 8 Spec Editor; 9 Validation; 10 Approval & History; 11 Execution Plan | SpecificationFactoryPanel dùng chung một số khối/form theo nhóm tab. Tab name không chứng minh có workflow riêng hoàn chỉnh. |
| Agent Workbench — Impl Factory | 1 Approved Specs; 2 Impl Plans; 3 Dependency DAG; 4 Task Board và Chi tiết Task; 5 Agent Assignment; 6 Worktrees; 7 Execution Monitor; 8 Build & Tests; 9 Code Review; 10 Evidence; 11 Releases | ImplementationFactoryPanel hiện tách Approved Specs, nhiều tab còn dùng chung Chi tiết Task. Không tuyên bố có DAG/monitor/release screen độc lập chỉ từ tab. |
| Agent Evaluation | Comparison; Model Registry; Benchmarks; Runs & Scorecards; Token & Cost; Skill Effectiveness; Regressions | AgentEvaluationPanel. Mỗi tab cần trạng thái đã có dữ liệu / thiếu / bị chặn; live benchmark không được suy từ màn hình. |
| Operations | System Health; Checkpoints & Resume; Observability; Tool Policies | OperationsPanel. Map vào ST-23/25, AW-07/08 mà không gộp Tool Policies với Skills Registry. |
| Generated App runtime | GEN-UI-01 Shell/nav; 02 List; 03 Detail; 04 Create; 05 Edit; 06 Dashboard/reports/workflows có điều kiện; 07 Theme/trạng thái/custom slots | Khác AP-01–08 (builder). Verify app standalone theo profile; login/action chỉ khi có capability. |
| MCP host | MCP-UI-01 descriptor/diff/evidence, mất kết nối/thiếu grants, bridge thực | Khác Studio và Generated App; tài liệu host ghi proposed. |

Nguồn bổ sung: [Studio ST-UI-001–021](../../architecture/ui/05-studio-screen-specifications.md),
[GEN-UI](../../architecture/ui/06-generated-app-ui.md),
[MCP host](../../architecture/ui/07-mcp-app-ui.md),
[Onboarding tours](../../specs/BF-STUDIO-UI-01/feature-onboarding-tours.md).

## Một mục spec được coi là đủ khi

- Có ID, parent/route thật hoặc proposed, vai trò, goal, entry/exit và non-goals; alias có một nơi sở hữu.
- Có ảnh **concept + vùng** ưu tiên, component tree có props/variants, vị trí/kích thước desktop/mobile, copy chính xác VI/EN, fonts, semantic colors/spacing và asset riêng. Không tạo route, dữ liệu hay màu tùy ý từ ảnh tổng.
- Có hành động/keyboard/focus/scroll/reflow; loading, empty, no-results, error, denied, conflict, disabled và retry nếu áp dụng. N/A có lý do.
- Nối UI field/action → canonical API/client/schema/revision và role; nút không có capability không xuất hiện như chức năng chạy được.
- Nối AC-ID → test ID/command → expected output, fixture, viewport và role; ghi visual review tách riêng functional evidence. Frame/export đã duyệt + ID/hash + spec revision trước BUILD. Không cộng ảnh, biến thể hoặc check giả lập thành runtime PASS.

Đợt tiếp theo: triển khai **bộ spec trước, không sửa code từ danh mục này**.
Bắt đầu lập mapping cụ thể cho Studio core, sau đó Generation/Agent Platform,
Generated App Designer và các surfaces không nằm trong master. Chốt spec đầy đủ
của từng màn trước khi yêu cầu Pencil vẽ; không chạy vẽ đồng loạt một prompt.
