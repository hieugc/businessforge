# Đối chiếu tính năng BusinessForge với repo

Baseline `11a11b9` trên Mac, dựa trên danh mục 22 phần người dùng gửi (bản đó ghi baseline `0a3be7b`). Đây là tài liệu định tuyến spec, không phải chứng nhận triển khai. `tasks/tasks.json` có 84 DONE; trạng thái record không thay thế nghiệm thu. Không đổi P0/P1/P2 của agent khác trong lượt này.

**Đọc kết quả:** **Có source** = tìm thấy implementation cụ thể; **Một phần** = có schema, adapter, fixture hoặc UI riêng nhưng chưa đủ hành trình; **Đề xuất** = chưa xác minh runtime ở baseline. Bằng chứng chạy test chỉ tính cho ca đã đo, không suy ra tất cả mẫu/domain.

| # | Nhóm trong danh mục | Nguồn trong repo / giới hạn cần ghi vào spec |
|---|---|---|
| 01 | Workspace & project | [Auth contract](../contracts/workspace-authentication.md), `ProjectRegistry`, `ProjectEndpoints`: có đăng nhập/role/workspace, catalog và revision. Không suy từ đó có đầy đủ UX quản trị nhiều workspace hoặc onboarding nhập DB-only. |
| 02 | Business Definition | [Schema guide](../architecture/business/business-schema.md), manifest schema và Workbench có typed model và validator. Primitive/relationship được schema nhận không có nghĩa mọi thao tác designer đều có UI hoàn chỉnh. |
| 03 | Rules & Workflow | `WorkflowBinder`, rule/scenario preview, permission review: có biên contract. Entity Workflow, Business Flow và GenerationPlan độc lập; không coi typed method/callable là live integration. |
| 04 | Architecture | [Engine blueprint](../architecture/engine-blueprint.md) và validator conformance có profile/plan. Một profile nền tảng không chứng minh multi-profile hay production publication gate. |
| 05 | Database generator | [Backend contract](../contracts/backend-generation.md), generated EF models và tests: có schema/migration path; không gộp migration preview với apply/backup/restore đã chạy production. |
| 06 | Backend generator | Engine emitters/typed OpenAPI: list/detail/mutation, action và validator có lát cắt. Operation phải có contract/profile/grant; kiểm riêng wiring emitter của BE-08 trước khi tuyên bố mọi app có validator. |
| 07 | Frontend generator | [Generated app UI](../architecture/ui/06-generated-app-ui.md), `FrontendGeneration.EmitFrontend`: React/Vite, client typed, template list/detail/form theo operation. Không có đủ generic dashboard/reporting/workflow. |
| 08 | Design System & UI Builder | Có token/ThemePicker của Studio, code tách khỏi app sinh. [Kho component](BF-FLOW-STUDIO-01/component-kit.md) vẫn là đề xuất; chưa xác nhận mọi màn VI/EN, contrast hay đã dùng kit trong ZIP. 21 ID màn/region không bằng 21 route. |
| 09 | Execution engine | [Flow baseline](../architecture/platform/v2-flow-upgrade.md): Flow 1.0 mô phỏng nhánh, callable có thể dùng fixture typed nếu cung cấp; không gọi integration thật. Flow 1.1 kiểm cấu trúc parallel/join; không thực thi parallel trong simulator. Bounded loops/AST đề xuất Flow 1.2, không đổi 1.0/1.1. Job/lease/outbox là luồng riêng. |
| 10 | Visualization | [Code visualization](../contracts/code-visualization.md), Studio GraphViews/RelationshipGraph: có projection/impact. Canvas flow và click-to-source nối Git blob/semantic index phải có nghiệm thu riêng; không suy từ ERD. |
| 11 | Testing/QA | [Execution & testing](../contracts/execution-testing.md), Playwright và .NET tests. Test nền tảng không thay browser/API/DB của đúng app xuất; visual and accessibility gate toàn màn chưa có đủ evidence. |
| 12 | GitHub integration | [Git/CLI contracts](../contracts/git-cli.md), MainPublisher và policy: có adapter/local controls; cần service thật cho credential, branch/version, replay/rollback và production release. |
| 13 | CLI & automation | `scripts/run-feature.sh`, `bf-pipeline.sh`, job worker: có tool sinh/kiểm tra; một tool exit 0 không phải release receipt hay bằng chứng agent tuân thủ mọi bước. |
| 14 | MCP & AI | `FactoryMcpServer.RunStdio` còn stub tool call; typed FactoryTools không thay transport. [BF-MCP-READ-01](BF-MCP-READ-01/README.md) yêu cầu host thật + `describe_project` chỉ đọc, không mở generation/apply. |
| 15 | Packaging & release | `Program.cs` mặc định PinnedManifestGenerationExecutor; starter executor opt-in. [Hành trình đóng gói](BF-FLOW-STUDIO-01/packaging-journey.md) tách manifest, full-stack và API-only đề xuất. [Factory acceptance](factory-acceptance.md) yêu cầu đúng ZIP + build và chạy độc lập. |
| 16 | Log/monitor/recovery | Process logs, traces một phần, worker state. Không có bằng chứng phủ mọi 4xx/5xx, monitor Admin và alert production. Spec BF-OBS-01 và BF-I18N-AUDIT-01 từng được viết nhưng không hiện trong checkout này; không coi là đã đăng ký/triển khai. |

## Quyết định chốt để các spec không chồng phạm vi

1. **Domain-agnostic:** CRM/HRM/Inventory là ba bộ dữ liệu ban đầu, ngang project của người dùng. Thêm project hợp lệ không sửa engine chỉ vì tên project. Một acceptance fixture trung tính (ví dụ Library/Book) giúp bắt lỗi hard-code; không suy ra HRM/Inventory “còn thiếu sản phẩm tích hợp” chỉ từ model mẫu.
2. **Flow version:** giữ 1.0/1.1 đúng nghĩa đã có. 1.1 parallel/join là validation-only trong workflow simulator. While/Do While và condition AST là **1.2 đề xuất**, chưa có schema/handler. Không dùng cụm “Flow 1.1+ runtime” để vô tình claim 1.1 đã chạy.
3. **Thứ tự ưu tiên:** P0 nghiệm thu thực tế Studio → job → artifact → ZIP → app → API/DB. P1 canvas/ops/UX/component và telemetry bổ sung từng lát cắt theo contract. P2 multi-profile/plugin/self-hosting tách review. Các bundle P0/P1/P2 đang tồn tại cục bộ là draft, không coi là đã giao task.
4. **Bằng chứng bắt buộc:** test ID, candidate SHA, API method/status/body/quyền, DB effect hoặc no-write, artifact digest và browser trace khi có; đánh dấu NotRun. Mở link UI hay có schema không đủ.

## Quay lại spec triển khai

- [Flow Studio](BF-FLOW-STUDIO-01/README.md): sơ đồ, toán tử có kiểu, version và ca test.
- [Bảng màu/contrast](BF-UI-CONTRAST-01/README.md): có chuẩn và mẫu token, chưa chứng nhận toàn bộ UI.
- [Tiêu chí đóng gói](factory-acceptance.md) cho output của bất kỳ project hợp lệ nào.
