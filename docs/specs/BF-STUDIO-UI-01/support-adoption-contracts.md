# BF-STUDIO-UI-01 · Thiết kế và hợp đồng adoption

## Sources và quyền sở hữu

State dự án, dirty guard và shell composition đi qua [WorkspaceDashboard](../../../src/BusinessForge.Studio/src/app/shell/WorkspaceDashboard.tsx). [ProjectWorkbench](../../../src/BusinessForge.Studio/src/features/business-definition/ProjectWorkbench.tsx) giữ draft, revision, graph và generation của một project. `AppShell` hiện ở `shared/ui`; giữ một export `AppShell`, tách rail, topbar/breadcrumb và drawer thành phần trình bày nhỏ, nhận dữ liệu/handler qua props. Các quy tắc visibility, context và navigation nằm ở `app/shell`. `shared/ui` không import `app` hoặc feature. Feature chịu trách nhiệm hook và IO, kể cả khi action được gọi qua palette.

| Edge | Kiểu và hành vi cần giữ |
| --- | --- |
| App → Shell | `Session`, `StudioSection`, `WorkspaceDashboardProps` và `AppShellProps` hiện dùng. Xác thực qua POST `/api/auth/login`, GET `/api/auth/me`; sign-out và lifecycle session theo [App](../../../src/BusinessForge.Studio/src/app/App.tsx). |
| Project catalog → Workbench | `useProjectCatalog`, `Project`, project ID theo workspace; GET/POST `/api/projects`. Các nút tạo/sửa mở `OnboardingModal` hiện có. Create dùng API; edit hiện chỉ chuyển metadata sửa cục bộ khi mở Workbench. Cùng một guard cho sidebar, breadcrumbs, palette và selector; confirm discard sau khi có intent, giữ lại draft khi cancel. |
| Workbench → Revision | `projectRevisionGateway` → `getProjectManifest` / `commitProjectRevision`; GET `/api/projects/{projectId}/manifest`, POST `/api/projects/{projectId}/revisions`. Dùng base revision, canonical snapshot và SHA-256. Endpoint validate revision riêng tồn tại; giữ call path đang dùng của API Validation Designer. GET `/api/projects/{projectId}/revisions/{revisionId}/permission-review`, POST `/api/projects/{projectId}/revision-approvals`. |
| Workbench → Business tests | `ScenarioDesigner` dùng GET/PUT `/api/projects/{projectId}/revisions/{revisionId}/acceptance-cases/{caseId}`, POST cùng path thêm `/run`. Scope Editor, chỉ hiện trên saved revision hợp lệ. |
| Graph → Flow | `GraphViews` → `FlowEditorDialog` → `flow-api.ts`, `FlowDraftState` hiện trong `ProjectWorkbench`. `FlowEndpoints` dùng Editor policy và kiểm project theo workspace hiện tại trước validate/simulate. API revision đã được kiểm lưu graph `businessFlows` chuẩn vào PostgreSQL. Studio ánh xạ Flow 1.0 được hỗ trợ vào bản nháp Business Definition. Đích riêng và các operator ngoài phạm vi vẫn chưa có binding. Giữ ERD, lifecycle Workflow và GenerationPlan là ba mô hình riêng với execution Flow. |
| Workbench → Generation | `enqueueGeneration` dùng saved digest và idempotency key. `getGenerationJob`, artifact preview/download dùng `jobId`/ `artifactId`. Kết quả theo attempt, không suy ra trạng thái từ tên file hoặc chỉ từ job terminal. |
| Agent / Eval / Ops → Control API | Gateway `agentWorkbenchApi`, `agentEvaluationApi`, `operationsApi`; `ControlApiRoutes` đăng ký các nhóm này khi có Metadata connection. API và policy theo các [endpoint](../../../src/BusinessForge.ControlApi/Endpoints). `Session.role` dùng cho UI affordance; kết quả HTTP mới xác nhận thao tác. |
| Templates và standalone | `TemplateCatalogPanel` dùng generated catalog client, routes template và capabilities được cấu hình. `ComponentCatalogPanel` và `STUDIO_COMPONENT_CATALOG` là metadata component. `FactoryViewsInventory` là inventory read-only. Generation ZIP và generated app chạy với contract/auth/theme riêng. |

Nguồn kiểu: [session-api.ts](../../../src/BusinessForge.Studio/src/shared/api/session-api.ts), [agent-platform-api.ts](../../../src/BusinessForge.Studio/src/shared/api/agent-platform-api.ts), [route registration](../../../src/BusinessForge.ControlApi/Composition/ControlApiRoutes.cs). Nhãn tiếng Việt/Anh và layout có thể đổi; request methods, paths, headers, body, policy, persistence và stable ID giữ theo những điểm nối này.

## Navigation và tương tác

| Surface | Hành vi và dữ liệu mục tiêu |
| --- | --- |
| Navy sidebar | Design 252 px mở, 64 px thu, desktop từ 1024 px; dưới breakpoint mở drawer 276 px tối đa 86vw. Một nav registry ở shell compose từ `StudioSection`, session, selection và capability thực đã pin. Mỗi mục có tên VI/EN và `aria-current`. Template, Factory inventory, Guide và các đường vào production tiếp tục truy cập được. |
| Workspace, Project, Application | Workspace đọc từ session; selector chỉ mở nếu có API list/switch và phiên được cấp. Project dùng `useProjectCatalog`; chọn lại đi qua dirty guard, hủy request cũ, reset object selection và khôi phục focus. Application chỉ là context khi có ID độc lập được trả về và kiểm scope; chưa có ứng dụng list/switch, nên ẩn selector đối với baseline. Không lấy tên mẫu hoặc project đầu tiên để tự ký nhận application context. |
| Favorites và Recent | Lưu preference cục bộ có version và namespace user/workspace. Chỉ ghi Recent sau khi mở target hợp lệ. Đọc lại giao với registry hiện được phép và project đã tải. Entry lưu ID nội bộ; không lưu JWT, auth data, payload nghiệp vụ hoặc dữ liệu diagnostics. Invalid scope, deleted target và sign-out đều bỏ target khỏi tập được render. |
| Breadcrumb và Context Navigation | Hiện Workspace → Projects → project → tên màn theo locale. Các related/previous/next tính từ menu capability, dùng cùng handler và dirty guard. Chỉ giữ leaf trên mobile khi không đủ chỗ cho parent; tiêu đề màn chỉ có một H1. Dùng internal ID cho anchor/test/trace, không render ST/AW/AP/DLG trong nav, headings, breadcrumb hay copy thường. |
| Command Palette | Nút Search và Ctrl/⌘+K. Dùng shared Modal, combobox/listbox có accessible names; mũi tên, Home/End, Enter, Escape; focus trả về opener. Palette chia theo Favorites, Recent và kết quả capability thực. Action gọi handler feature và giữ guard; shortcut không giành focus lúc nhập bằng IME hoặc khi dialog khác đã mở. |
| Workflow Stage Bar | Lấy style của Support và dùng `Tabs` hay nav/list ngữ nghĩa theo tương tác hiện có. Project có Design → Graph → Generate; SPEC/BUILD có stage riêng từ API. Stage thiếu capability có lý do trong spec, không tạo route hay mô phỏng progress. Dirty draft và exact revision gate vẫn chặn generate. |
| Notification Center | Hình thức bell/drawer tham chiếu Support. Chỉ hiển thị recent feedback có nguồn trong phiên nếu unit pin được contract cục bộ; không hiển thị inbox/badge unread nếu thiếu notification list/read API. Toast và live status hiện tại phải còn dùng được. |
| Object Traceability | Drawer theo Support chỉ bật khi đọc được project/revision/digest và object ID từ model, hoặc job/attempt/artifact từ response. Source link cần repo/ref/path đã xác minh. `GraphViews` có props cho nguồn được ghim nhưng đường gọi hiện tại chưa truyền reader. Trường không có nguồn hiển thị unavailable; không biến revision ID thành Git SHA hoặc gán job khác vào task. |
| Developer Diagnostics | Chỉ đưa trạng thái/diagnostic đã có và đã làm sạch vào vùng developer được cấp quyền, sau xác minh contract/policy; phần còn thiếu giữ ẩn. Không trưng raw response, token, stack trace, và không tạo fake role switcher. |
| Mobile và Driver.js | Modal drawer focus vào mục hiện tại hoặc nút Close; Escape/backdrop đóng, trả focus, khóa tab vào drawer, không tràn ngang. Tái sử dụng Driver.js 1.14.0 và các anchor `data-tour`; chỉ chiếu target mounted/được phép, clear overlay khi đổi section/project, tôn trọng reduced motion. Preference dùng `PreferencesProvider`, `PreferencesControls`, `ThemePicker` và selector `data-theme` hiện có. |

Luồng cần kiểm: **điểm vào → xác minh context/capability → dirty guard nếu cần → cùng handler production → thông báo kết quả → focus đến nội dung mới**. Deep link là phạm vi riêng nếu unit sau này bổ sung URL, phải kiểm Back/Forward, missing context, 404/403 và phiên reload trước khi đưa ra menu; route prototype chỉ để đối chiếu.

## Design system

Nguồn token duy nhất của Studio là [tokens.css](../../../src/BusinessForge.Studio/src/shared/design-system/tokens.css), với bridge tiện ích ở `tailwind.css`. Đối chiếu token và giá trị ở [Support tokens](https://github.com/hieugc/support_businessforge/blob/aa3172134644e29f2a4c09d5a335e7585cda9f1c/src/shared/design-system/tokens.css) và [Support CSS](https://github.com/hieugc/support_businessforge/blob/aa3172134644e29f2a4c09d5a335e7585cda9f1c/src/index.css).

| Support | Đích Studio | Quyết định |
| --- | --- | --- |
| rail bg, ink, muted, active, border | `--bf-color-sidebar-*` | Giữ Navy #102744. Đưa #3662E3 vào active sau khi kiểm cặp chữ trắng, hover, focus ring và disabled. Rail theme-invariant. |
| canvas, surface, dim/low/container/high | `--bf-color-bg`, `--bf-color-surface`, selected/info hoặc surface role mới nếu thật sự cần | #F5F7FB / #0B1120 canvas và #FFFFFF / #131C31 surface đã tương ứng. Ưu tiên ánh xạ role hiện có và tạo semantic role có consumer khi thiếu. |
| primary, primary container, secondary | `--bf-color-primary`, `--bf-color-on-primary`, hover, link, selected | #3157A7 / #3662E3 khớp. Giữ cặp foreground và focus hiện có nếu đạt chuẩn và dùng semantic utilities cho vùng touched. |
| ink, ink variant, outline | `--bf-color-text`, muted, border, control-border | Chọn border cho nền, control-border cho điều khiển; không dùng màu rail cho input. |
| success/warning/error cùng container | `--bf-color-success*`, warning, error và danger tokens | Bảo toàn contrast và trạng thái, kèm text/icon. Dùng một cặp semantic cho mọi badge của cùng trạng thái. |
| grid bg/dot | Token semantic của canvas graph cần chốt ở U04 nếu hiện thiếu | Dùng chung canvas tokens cho ERD/Flow, không dùng màu inline theo node. Màu edge phải có nhãn/shape phù hợp với ý nghĩa. |
| typography, scale, space và radius | `--bf-font-*`, `--bf-type-*`, `--bf-space-*`, `--bf-radius-*` | Giữ font stack production. Dùng nhịp 4 px, 20 px panel desktop, 16 px mobile, 32 px page gutter khi đủ chỗ. Header 28/24 px; bổ sung role responsive tại nơi dùng. |
| topbar/drawer/modal/palette layers; durations | `--bf-z-*`, `--bf-motion-*` | Giữ thứ tự sticky → overlay → dialog → feedback; dọn overlay khi điều hướng. Đổi kích thước lấy reference shell runtime 252/64/276 px vì token Support 224 px khác layout thực. |

Tái dùng `AppShell`, `Button`, `Modal`, `DataTable`, `PageHeader`, `Panel`, `Tabs`, `FormField`, `Badge`, `Icon`, `StatusMessage`, `EmptyState`. Port source Support đã được owner duyệt, adapt sắc thái với token production và merge vào component canonical. Mở rộng props tương thích nếu thiếu slot hoặc trạng thái, đồng thời giữ cơ chế focus và xử lý cũ cho caller. Loại hardcode màu mới và màu trong vùng đã port. Theme hệ thống dùng media query hiện tại và generated-app tokens thuộc generator. Giữ package pins hiện tại, kể cả React/Vite/TypeScript, Driver.js và pnpm. Firebase, Express, Google GenAI và MockBusinessForgeAdapter thuộc nguyên mẫu.

## Visual handoff từ Support

Visual baseline cho các surface đã map là source và ảnh tại checkout detached `references/support_businessforge/` đã pin. Ghi đường dẫn và SHA-256 của ảnh được dùng vào evidence của từng unit. Dùng synthetic fixtures, capture theme/locale và các state loading, empty, error, denied, stale, dirty, focus và mobile theo AC. Review desktop/mobile và ghi các khác biệt chủ ý do bỏ mã kỹ thuật, role switcher, mock status và CTA thiếu API hoặc do bảo toàn chức năng production.

| Approved reference | Viewport | SHA-256 |
| --- | --- | --- |
| [Context selectors](https://github.com/hieugc/support_businessforge/blob/aa3172134644e29f2a4c09d5a335e7585cda9f1c/docs/frontend/navigation/evidence/advanced/01-context-switchers-desktop.png) | Desktop | `4d1f2e0800dd5df60c824ba7d4335c38a8779ff8eb3032697f11fc16f924a0cb` |
| [Mobile drawer](https://github.com/hieugc/support_businessforge/blob/aa3172134644e29f2a4c09d5a335e7585cda9f1c/docs/frontend/navigation/evidence/advanced/10-mobile-drawer-context-390x844.png) | 390×844 | `fc3aae34119ffd514a5e0404d35d9d6b0938fe2f7262c852536f5566db208b3b` |
| [Projects](https://github.com/hieugc/support_businessforge/blob/aa3172134644e29f2a4c09d5a335e7585cda9f1c/docs/frontend/acceptance/screenshots/ST-02/desktop-1440x900.png) | 1440×900 | `817858b63364cb373b5c4bddecd25b06b9e9ef76caac9e294a7edfc12049cf37` |
| [Entities](https://github.com/hieugc/support_businessforge/blob/aa3172134644e29f2a4c09d5a335e7585cda9f1c/docs/frontend/acceptance/screenshots/ST-08/desktop-1440x900.png) | 1440×900 | `08a00798ec761aa61fb8c20724d880013973169406108a3eb2c0180df3a85baa` |

## Khoảng trống cần review

- Workspace directory/switch, Application selector và notification inbox chưa có backend contract đã xác minh. Project binding hiện chỉ có UI trạng thái unconfigured. Users API có Admin policy nhưng thiếu Studio feature binding. Project settings API khác workspace administration.
- Studio chưa có dedicated lifecycle editor, quản trị profile hoặc full App Designer. Generated renderer, wizard, JSON và preview artifacts giữ phạm vi hiện tại. Flow nâng cao vẫn theo canonical JSON hoặc bản xem thử trong phiên.
- Generation chưa có job history list và UI release/deploy trong đường hiện tại. Agent history có theo agent, policy/checkpoint/evaluation có endpoint riêng. Full agent-run explorer, skill/tool registry, report/Audit view, arbitrary memory và telemetry tổng hợp kiểu Support đều thiếu đường production tương đương.
- Host MCP thật theo stdio. Bridge browser có auth/scope và console host chưa được xác minh. Standalone app vào qua artifact handoff, với URL, dữ liệu và auth của runtime sinh ra.

## ST-25 · Health khi Metadata PostgreSQL mất kết nối

`GET /api/operations/health` giữ quyền Viewer trở lên và workspace lấy từ phiên. Khi đọc được các bộ đếm, response HTTP 200 giữ `status: Healthy`, `databaseReachable: true`, bốn số đếm của workspace và `checkedAtUtc`. Khi PostgreSQL không thể cung cấp dữ liệu do lỗi kết nối hoặc lỗi tạm thời từ provider, response HTTP 200 trả `status: Degraded`, `databaseReachable: false` và bốn trường số đếm bằng `null`. `null` biểu thị chưa có số liệu. Khi refresh sau phục hồi, backend tính lại từ dữ liệu thật. Yêu cầu bị hủy và lỗi lập trình/schema tiếp tục dùng xử lý lỗi hiện có.

Studio dùng panel và badge hiện tại, hiển thị `Degraded` và thông báo số liệu chưa có. HTTP lỗi vẫn hiển thị thông báo health không khả dụng. `/health` liveness, xác thực, policy, schema và dữ liệu lưu giữ nguyên. AC tối thiểu gồm 401 cho phiên thiếu xác thực, Healthy có số thật, Degraded khi dừng container PostgreSQL thật, rồi Healthy sau khởi động lại cùng container.

## AW-02 · Khóa revision và SHA cho dispatch qua API

Admin approval ghi version và SHA-256 của đúng UTF-8 `specContent` được duyệt. Spec thiếu nội dung và record đã được duyệt trước khi có receipt cần Admin duyệt lại để dùng khóa. `POST /api/agent/implementations` nhận thêm cặp `expectedSpecVersion` và `expectedSpecSha256`. Cặp thiếu một trường hoặc sai định dạng trả 400. Với cặp hợp lệ, server kiểm tra spec thuộc workspace, trạng thái Approved/HandedOff, version và nội dung khớp approval, rồi ghi task với version, SHA và snapshot nội dung trong cùng transaction. Spec lạ hoặc ngoài workspace trả 404. Spec chưa Approved/HandedOff giữ 422. Approval đã thay đổi hoặc không ghi nhận được trả 409 `SPEC_APPROVAL_CONFLICT`, không tạo task/event.

Caller cũ vẫn gửi được payload chỉ có spec ID. Task từ đường cũ chỉ có khóa nếu có receipt hiện hành khớp. Các task cũ giữ các trường khóa bằng `null` vì lịch sử duyệt chưa được ghi lại. Studio gửi cặp version/SHA của đúng spec đang chọn. Khi nhận 409, form giữ tiêu đề và lựa chọn trong lúc cập nhật dữ liệu, rồi chờ người dùng bấm gửi lại. Spec thiếu receipt cần duyệt lại trước khi Studio cho gửi. Chi tiết task hiển thị version và SHA đã lưu.
