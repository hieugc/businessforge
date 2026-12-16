# BF-STUDIO-UI-01 · Kế hoạch kiểm Support adoption

Ảnh reference quyết định visual intent. Expected data lấy độc lập từ [Business Definition](../../architecture/business-baseline.md), [Studio contracts](../../contracts/frontend-studio.md), dữ liệu fixture và permission của API. Mỗi dòng ở [mapping](support-adoption-mapping.md) có predicate hành vi và trạng thái theo candidate migration. QA pin SHA, spec hash, lệnh, actor và fixture trước khi chạy.

## Lệnh và fixture theo surface

Trong Bash, chọn Node 22 bằng `source scripts/quality/node22.sh && bf_select_node22`. Dùng pinned SDK trong global.json, `dotnet restore --locked-mode` và Playwright đã pin trong repo. Với browser smoke cũ cần `BF_SMOKE_PLAYWRIGHT_MODULE`, trỏ tới package hiện có ở `quality/performance/frontend/node_modules/playwright` nếu không resolve tự động. Dùng `BF_SMOKE_URL`, `BF_SMOKE_USERNAME`, `BF_SMOKE_PASSWORD` cho smoke API thật theo script, chỉ trỏ vào fixture cô lập. Dùng `BF_SMOKE_EVIDENCE_DIR` cho evidence ngoài source. Xác minh env trước khi chạy và không in credentials.

Dùng runner được liệt kê ở từng AC. `studio-support-adoption.cjs` kiểm primitives cho ST-06 và ST-16. Với fixture G hoặc A, chạy `node tests/E2E/studio-support-capabilities.cjs` để kiểm toàn bộ điểm vào thiếu capability hoặc dùng `--surface ID` để khoanh một màn. Script kiểm rail desktop, drawer mobile, palette, breadcrumb và navigation dự án với phiên Admin và Viewer thật. Thiếu môi trường cô lập trả exit 2. Kết quả absence và acceptance toàn màn được ghi riêng.

| Fixture | Nguồn và cách xác nhận |
| --- | --- |
| P | Hai workspace A/B, có Admin/Editor/Viewer thật, project có slug và tên cố định chỉ trong B, A rỗng ở một lượt. Dùng login/me thật; khi thử create xác nhận danh sách và DB sau reload, idem và 403 với zero mutation. Dùng Playwright delay chỉ trong test race, không giả response ở runtime. |
| M | Project có immutable revision/digest trong PostgreSQL, entity/foreign key, fixture grant thay đổi và hai phiên Editor cùng base, Admin review. Match draft/canonical JSON qua API và persisted head. Không ghi lên dữ liệu thật. |
| F | Request graph Start → branch → End thuộc fixture M; chuẩn bị supported và invalid graph độc lập. Xác nhận editor trace trên API thật và 422, deny role từ server. Checkpoint scope audit trước khi mở destination riêng. Durable Flow cần contract đã review. |
| J | Chạy real worker trên project/revision ghim, hai attempts và artifacts, trường hợp thiếu receipt. Đọc job, download, digest, DB/job stage và denial. Validate DB-only inputs theo factory contract. |
| W | Spec approved và spec draft, task và agent history trong Metadata PostgreSQL. Ghi version/SHA bên QA nếu có, kiểm approval/transition, assignment, spec ID và reload bằng scoped GET/persisted row. Persisted SHA pin trên đường tạo task qua Studio là gap. |
| O | Workspace có AgentEvent/Checkpoint/tool policy/evaluation sạch; check expired, 403 và cross-workspace. Health dùng field có thật. Kiểm so khớp DB với scoped GET khi claim persisted. |
| L | Sign-in thật để vào shell nếu feature yêu cầu; kiểm local preferences/descriptors/presentation qua reload, document state và accessibility. Chỉ ghi PASS cho đúng chức năng local, không gán PostgreSQL acceptance. |
| G | Kiểm menu, palette, breadcrumbs và actions không chứa destination chưa có capability. Chạy authenticated Chromium trên build thật, bao gồm cả Admin. PASS của absence check không nâng full surface khỏi BLOCKED. |
| A | Fixture G cộng ca API Admin thực và denied role. Không có Studio journey Admin cho Users ở base; kết quả API thu riêng. |
| X | Luồng clean-room Studio → ZIP → generated React/API/PostgreSQL độc lập. APP-01 dùng semantics fixture generated công khai; InvoiceFlow là visual sample. |

### AC-ST-01

Fixture P. `node tests/E2E/studio-support-navigation.cjs` kiểm Overview và navigation ở hai viewport. Đặt `BF_SMOKE_EVIDENCE_DIR` để lưu ảnh. Đặt `BF_SMOKE_URL` và credentials của fixture cô lập để chạy cùng assertions với Control API thật, rồi đối chiếu hai revision head và số bản ghi PostgreSQL.

### AC-ST-02

Fixture P. Chạy `node tests/E2E/studio-support-projects.cjs` với `BF_SMOKE_EVIDENCE_DIR` để chụp desktop/mobile. Thêm `BF_SMOKE_URL` và credentials của Admin fixture để chạy luồng tạo project qua Wizard rồi tải lại danh sách. Đối chiếu revision head trong PostgreSQL và xác minh Viewer bị từ chối tạo project.

### AC-ST-03

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface ST-03`. Visual và full runtime của destination chưa có điểm vào.

### AC-ST-04

Fixture A. `node tests/E2E/studio-support-capabilities.cjs --surface ST-04`. Visual và full runtime của destination chưa có điểm vào. Kiểm API bổ trợ: `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~RoleEnforcementTest' -nodeReuse:false`.

### AC-ST-05

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface ST-05`. Visual và full runtime của destination chưa có điểm vào.

### AC-ST-06

Fixture L. `node tests/E2E/studio-support-adoption.cjs --surface ST-06 --mode visual` và `node tests/E2E/studio-support-adoption.cjs --surface ST-06 --mode runtime`.

### AC-ST-07

Fixture M. `node tests/E2E/studio-support-projects.cjs` với API thật và thư mục evidence chụp bố cục Workbench desktop/mobile. `node tests/E2E/studio-revision-real-browser-smoke.cjs` dùng hai Editor fixture (`BF_SMOKE_EDITOR_USERNAME`, `BF_SMOKE_SECOND_EDITOR_USERNAME`) để kiểm HTTP 422, hai lần lưu đồng thời (201/409), draft của Editor gặp conflict và đầu revision khi tải lại.

### AC-ST-08

Fixture M. `node tests/E2E/studio-support-entities.cjs` với API thật, Editor qua `BF_SMOKE_USERNAME` và Viewer qua `BF_SMOKE_VIEWER_USERNAME`, cùng mật khẩu fixture qua `BF_SMOKE_PASSWORD`. Kiểm palette và canvas cùng ID qua reload, FK sai bị từ chối, quan hệ hợp lệ được lưu qua HTTP 201 và Viewer chỉ đọc. Đặt `BF_SMOKE_EVIDENCE_DIR` để ghi ảnh canvas và inspector desktop/mobile. Kiểm thêm draft bằng `node tests/E2E/studio-model-draft-browser-smoke.cjs`, rồi đối chiếu revision cha, quan hệ và HTTP 403 trong fixture PostgreSQL.

### AC-ST-09

Fixture M. `node tests/E2E/studio-support-projects.cjs` ghi ảnh danh mục rule desktop/mobile. `node tests/E2E/studio-revision-real-browser-smoke.cjs` kiểm draft validate 200/422 không đổi head, sau đó lưu, tải lại và chạy test case gắn revision. Chạy `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~Acceptance_case_uses_immutable_expectation_with_explicit_repin_and_isolated_permissions' -nodeReuse:false` để kiểm policy phía API.

### AC-ST-10

Fixture M. `node tests/E2E/studio-support-projects.cjs` ghi ảnh quyền khai báo desktop/mobile. `node tests/E2E/studio-revision-real-browser-smoke.cjs` kiểm tải quyền hiệu lực và Admin duyệt đúng revision vừa commit. Chạy `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~GenerationJobRoutesIntegrationTests' -nodeReuse:false` để kiểm denied/stale và số approval receipts.

### AC-ST-11

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface ST-11`. Visual và full runtime của destination chưa có điểm vào.

### AC-ST-12

Fixture F. `bash .businessforge/pipeline-runs/BF-STUDIO-UI-01-ST12-STUDIO/persist-command.sh` kiểm Editor mobile áp dụng Start/End và If boolean vào bản nháp, Save revision trả 201, gửi lại base cũ trả 409. Xác minh hai nhánh trong revision, trace false sau tải lại, Viewer desktop đọc được graph, nội dung và digest khớp PostgreSQL, Flow khác được bảo toàn. `bash .businessforge/pipeline-runs/BF-STUDIO-UI-01-ST12-STUDIO/preview-command.sh` kiểm biểu thức so sánh chỉ giữ trong phiên, 422 khi thiếu End, trace thật, focus và không đổi revision. `bash scripts/quality/studio-tests.sh graph` kiểm giữ nguyên canonical bytes khi chỉ đổi bố cục và bảo toàn Flow không ánh xạ được. Điểm vào Flow riêng tiếp tục theo capability check ST-12.

Chạy `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~ValidateRevisionDraftTests|FullyQualifiedName~FlowEndpointsTests' -nodeReuse:false`. Validate và Simulate trả 404 với project thiếu hoặc ngoài workspace, 400 với slug sai và 403 cho Viewer. API revision lưu `businessFlows` hợp lệ và khớp nội dung, digest và revision cha khi đọc lại từ PostgreSQL. Graph sai nhận 422, yêu cầu lưu từ base cũ nhận 409.

### AC-ST-13

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface ST-13`. Visual và full runtime của destination chưa có điểm vào.

### AC-ST-14

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface ST-14`. Visual và full runtime của destination chưa có điểm vào.

### AC-ST-15

Fixture L. `node tests/E2E/studio-support-operations.cjs` vào Templates bằng login thật, chọn nhóm descriptor bằng phím, kiểm Button và FormField từ canonical catalog. Module chỉ đọc và đứng cạnh danh mục template từ API.

### AC-ST-16

Fixture L. `node tests/E2E/studio-support-adoption.cjs --surface ST-16 --mode visual` và `node tests/E2E/studio-support-adoption.cjs --surface ST-16 --mode runtime`.

### AC-ST-17

Fixture J. `node tests/E2E/starter-worker-browser-smoke.cjs` với Control API/worker thật bật starter executor và yêu cầu database revision. Kiểm POST 202, job ghim revision/digest, danh sách receipt theo attempt và Clean-Room Acceptance hiển thị NotRun. Dùng `BF_SMOKE_EVIDENCE_DIR` để chụp 1440/390. Đối chiếu PostgreSQL và chạy `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~GenerationJobRoutesIntegrationTests' -nodeReuse:false`.

`bash .businessforge/pipeline-runs/BF-STUDIO-UI-01-U07/states-command.sh` chạy cùng browser smoke với `BF_SMOKE_GENERATION_ACTIVE_STATES=1` để quan sát job Running và job thứ hai Pending qua GET thật trên cả hai viewport. Worker hoàn thành job đầu và ZIP khớp SHA-256. Lượt `BF_SMOKE_GENERATION_EXPECT_FAILURE=1` thiếu toolchain trong trusted root cô lập, xác minh Failed, không có artifact, tải lại job trên mobile và đối chiếu ba attempt Failed trong PostgreSQL.

### AC-ST-18

Fixture J. Dùng lệnh browser và API AC-ST-17. Kiểm job thật Completed, tra lại từ Job ID sau reload cùng digest và attempt, 404 khi job lạ hoặc ngoài workspace.

`bash .businessforge/pipeline-runs/BF-STUDIO-UI-01-U07/retry-lookup-command.sh` chạy worker thật và tra job đã hoàn thành ở 390×844. Playwright ngắt đúng một GET để kiểm cảnh báo mất kết nối. Gửi lại cùng Job ID phải tạo request mới, nhận HTTP 200 từ backend, xóa cảnh báo và hiện đúng job `Completed` cùng digest. Đối chiếu row PostgreSQL và SHA-256 của ZIP trong cùng lượt chạy.

### AC-ST-19

Fixture J. Dùng lệnh browser AC-ST-17 để mở test receipt thật và đối chiếu Passed, Failed, Skipped và NotRun. `bash scripts/quality/studio-tests.sh generation,generated-app` kiểm các trạng thái receipt bổ trợ và digest của attempt cũ.

### AC-ST-20

Fixture J. Dùng lệnh browser/API AC-ST-17 để tải ZIP và kiểm SHA-256 theo artifact response; chụp record ZIP ở hai viewport. Kiểm phủ định artifact ngoài workspace và stale riêng bằng integration/generation tests.

### AC-ST-21

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface ST-21`. Visual và full runtime của destination chưa có điểm vào.

### AC-ST-22

Fixture O. Dùng `node tests/E2E/studio-support-operations.cjs` với Admin/Viewer thật. Kiểm bảng event chứa Policy.Updated đã lưu trong workspace hiện tại, ghi ảnh hai viewport.

### AC-ST-23

Fixture O. Dùng `node tests/E2E/studio-support-operations.cjs` kiểm bộ đếm khớp GET events thật, trạng thái rỗng ở workspace thứ hai và không lộ event của workspace đầu. Thử refresh events với HTTP 503 fixture, xác minh bảng cũ biến mất, health vẫn tải được và request thật kế tiếp phục hồi bảng.

### AC-ST-24

Fixture O. Dùng `node tests/E2E/studio-support-operations.cjs` kiểm Admin lưu policy và Viewer đọc lại. Kiểm Viewer PUT trả 403, policy vẫn tồn tại trong PostgreSQL. Audit feed riêng còn BLOCKED.

### AC-ST-25

Fixture O. Dùng `node tests/E2E/studio-support-operations.cjs` kiểm Healthy từ backend thật và thông báo khi gặp HTTP 503. Runner local `bash .businessforge/pipeline-runs/BF-STUDIO-UI-01-ST25-BACKEND/health-degraded-command.sh` dừng rồi khởi động lại cùng PostgreSQL container cô lập. GET `/api/operations/health` trả HTTP 200 với `Healthy` → `Degraded` → `Healthy`. Khi `Degraded`, bốn chỉ số là `null`, Studio hiển thị số liệu chưa có ở 1440×900 và 390×844. `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~AgentPlatformIntegrationTests' -nodeReuse:false` kiểm thêm 401 cho client chưa đăng nhập khi database đang dừng.

### AC-AW-01

Fixture W. Chạy `node tests/E2E/studio-support-agents.cjs` với Control API thật, Admin qua `BF_SMOKE_USERNAME`, Editor qua `BF_SMOKE_EDITOR_USERNAME`, Viewer qua `BF_SMOKE_VIEWER_USERNAME`, dùng cùng mật khẩu fixture. Ghi ảnh desktop/mobile bằng `BF_SMOKE_EVIDENCE_DIR`. Kiểm version, Admin approval, Editor denial và handoff. Chạy `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~AgentPlatformIntegrationTests' -nodeReuse:false` cho policy và persistence bổ trợ.

### AC-AW-02

Fixture W. `bash .businessforge/pipeline-runs/BF-STUDIO-UI-01-AW02-STUDIO/pinned-command.sh` kiểm Studio gửi cặp version/SHA ở desktop/mobile. Admin thay SHA đang duyệt trong khi Editor mobile mở form. Kiểm HTTP 409, giữ tiêu đề và đúng spec đang chọn dù có spec mới hơn, rồi gửi lại thủ công để nhận 201. Đối chiếu spec ID, version, SHA và snapshot qua API và PostgreSQL. Kiểm nút gửi bị khóa với spec thiếu receipt. Lệnh integration AC-AW-01 và runner `bash .businessforge/pipeline-runs/BF-STUDIO-UI-01-AW02-SHA/upgrade-command.sh` kiểm các ca API và nâng cấp dữ liệu cũ.

### AC-AW-03

Fixture W. Dùng lệnh Chromium AC-AW-01. Kiểm đăng ký, reload danh sách và Viewer chỉ đọc. Kiểm độ tương phản của hàng được chọn trên desktop/mobile.

### AC-AW-04

Fixture W. Dùng lệnh Chromium AC-AW-01. Kiểm chọn Task Board bằng bàn phím, gửi review, Admin accept và đọc lại task gắn spec trong PostgreSQL. Ghi ảnh desktop/mobile.

### AC-AW-05

Fixture W. Dùng lệnh Chromium AC-AW-01. Kiểm lịch sử lấy theo agent đã chọn, hai agent với dữ liệu khác nhau và một HTTP response đến muộn sau khi đổi selection. Ghi ảnh vùng Execution History desktop/mobile.

### AC-AW-06

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AW-06`. Visual và full runtime của destination chưa có điểm vào.

### AC-AW-07

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AW-07`. Visual và full runtime của destination chưa có điểm vào.

### AC-AW-08

Fixture O. Dùng `node tests/E2E/studio-support-operations.cjs` kiểm checkpoint thật tạo/resume/tải lại. Checkpoint fixture đã hết hạn hiển thị Expired và backend trả 422. Không mở memory editor.

### AC-AW-09

Fixture W. Dùng lệnh Chromium và kiểm API AC-AW-01. Kiểm Editor không duyệt được spec, Admin độc lập duyệt hoặc từ chối, tự duyệt trả 409, task review giữ assignment/worktree và Admin accept chỉ gửi ghi chú thật. Ghi ảnh vùng approval desktop/mobile.

### AC-AW-10

Fixture O. Dùng `node tests/E2E/studio-support-operations.cjs` kiểm evidence thiếu dimension bị chặn trước POST, score thực là 90.35, critical failure bị loại, record trong PostgreSQL và Viewer POST bị từ chối. `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~AgentPlatformIntegrationTests' -nodeReuse:false` kiểm tổng hợp comparison/gating.

### AC-AP-01

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AP-01`. Visual và full runtime của destination chưa có điểm vào.

### AC-AP-02

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AP-02`. Visual và full runtime của destination chưa có điểm vào.

### AC-AP-03

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AP-03`. Visual và full runtime của destination chưa có điểm vào.

### AC-AP-04

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AP-04`. Visual và full runtime của destination chưa có điểm vào.

### AC-AP-05

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AP-05`. Visual và full runtime của destination chưa có điểm vào.

### AC-AP-06

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AP-06`. Visual và full runtime của destination chưa có điểm vào.

### AC-AP-07

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AP-07`. Visual và full runtime của destination chưa có điểm vào.

### AC-AP-08

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface AP-08`. Visual và full runtime của destination chưa có điểm vào.

### AC-AUTH-01

Fixture P. `node tests/E2E/studio-support-operations.cjs` ghi ảnh đăng nhập desktop/mobile, gửi mật khẩu sai đến API rồi đăng nhập hợp lệ bằng hai role. Kiểm wizard và revision thật qua AC-ST-02.

`node tests/E2E/studio-support-session.cjs` dùng Control API loopback cô lập với `Jwt__TokenLifetime=00:00:20`, Admin và project PostgreSQL `crm`. Giữ request đăng nhập thật tại trình duyệt để kiểm một lần gửi bằng Enter và trạng thái bận, sau đó cho request đi. JWT hết hạn tự nhiên trả 401 khi tải lại danh sách project. Admin đổi role của Editor fixture thành Viewer khiến phiên cũ nhận 401 trước hạn. Cả hai ca đều quay lại đăng nhập, xóa session cũ và đăng nhập lại thành công với quyền từ backend. Runner local đã dùng: `bash .businessforge/pipeline-runs/BF-STUDIO-UI-01-U08/session-command.sh`.

### AC-APP-01

Fixture X. `node tests/E2E/p0-customer-management-e2e.cjs` với `BF_SMOKE_EVIDENCE_DIR` trỏ vào thư mục evidence. Chạy Studio → revision → worker → ZIP và đối chiếu SHA-256. Dừng Studio và Control API trước khi chạy app độc lập, kiểm HTTP 201, bản ghi PostgreSQL và reload. Visual của app độc lập chưa có baseline đã review.

### AC-MCP-01

Fixture G. `node tests/E2E/studio-support-capabilities.cjs --surface MCP-01` kiểm bridge vẫn ẩn. `dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~FactoryMcpTransportTests|FullyQualifiedName~CliAndMcpTests' -nodeReuse:false` là kiểm bổ trợ giao thức. Nghiệm thu host và authorization riêng theo BF-MCP-READ-01 còn BLOCKED.

### AC-DLG-01

Fixture M. `node tests/E2E/studio-a11y-browser.cjs` và `node tests/E2E/studio-workbench-guard-browser-smoke.cjs` kiểm focus/Escape và cảnh báo draft. AC-ST-02 xác minh Wizard qua API thật và kiểm revision sau reload.

### AC-COMP-LIB

Fixture L. Dùng cùng catalog, desktop/mobile và keyboard test như AC-ST-15. `node tests/E2E/studio-support-adoption.cjs --surface ST-16 --mode visual` kiểm primitives và themes.

## Shell, a11y và visual regression

| AC | Predicate trên candidate | Lệnh |
| --- | --- | --- |
| DS-01 | Cùng bộ primitive trên desktop, mobile, VI/EN, Light/Dark/System; text tương phản 4.5:1 hoặc 3:1 nếu chữ lớn; essential control, focus indicator và graphical object rõ ≥3:1; không tăng baseline duplicate. | `node tests/E2E/studio-contrast-browser.cjs` và `bash scripts/quality/frontend-lint.sh` |
| NAV-01 | Navy rail, collapse, breadcrumbs, favorites/recent, palette và context chỉ hiện destination từ registry; Templates thật, Factory inventory read-only và Guide vẫn mở được. UI thường ẩn mã kỹ thuật, role switcher và mock capability. | `node tests/E2E/studio-support-navigation.cjs` |
| NAV-02 | 1440×900 và 390×844, 320 CSS px hoặc zoom 200%; no root overflow; modal combo, Tab/Shift+Tab, Escape và focus return; skip link và accessible landmark. | `node tests/E2E/studio-a11y-browser.cjs` và `node tests/E2E/studio-support-navigation.cjs` với evidence directory |
| NAV-03 | Cùng một dirty guard cho sidebar/palette/breadcrumb/context selectors; dữ liệu cũ không xuất hiện sau đổi project hoặc mất quyền. Session/capability thiếu đi vào recovery đã pin. | `node tests/E2E/studio-workbench-guard-browser-smoke.cjs`, `bash scripts/quality/studio-tests.sh projects` và `node tests/E2E/studio-support-navigation.cjs` với API thật. Đặt `BF_SMOKE_VIEWER_USERNAME` và `BF_SMOKE_VIEWER_PASSWORD` để kiểm Viewer thuộc workspace thứ hai. |
| NAV-04 | VI/EN, Light/Dark/System, language/theme persisted; Tour gắn targets mounted/được phép, đóng và trả focus, clean overlay khi đổi surface. Notification/pinned trace chỉ chứa nguồn đã xác minh. | `node tests/E2E/studio-preferences-browser-smoke.cjs` và `node tests/E2E/studio-onboarding-tour-browser.cjs` |

Visual capture dùng Chromium pinned, locale/font/thời gian và fixture cố định, reduced-motion, 1440×900 và 390×844, light/dark. Capture các state có AC, tab focus và empty/error/denied khi có. Review lần đầu đối chiếu từng region với ảnh Support, ghi diff chủ ý và pin bộ ảnh production đã được review. Sau đó so pixel trên fixture ổn định với cùng browser/OS, giữ expected/actual/diff. Mask timestamp hay ID fixture biến động có danh sách đã review; các vùng nav/content/status vẫn được so. Bất kỳ khác biệt ngoài mask phải được triage hoặc review trước khi cập nhật baseline. Tách visual PASS khỏi API/DB PASS.

## Receipt và tình trạng hiện tại

Ghi mỗi surface một dòng theo cùng candidate với visual / behavior / actual API / persistence / permissions / overall, command/exit, viewport/theme/locale, fixture, spec SHA, candidate, evidence paths, expected/actual và reviewer. `PASS` yêu cầu assertions và bằng chứng đúng scope. `FAIL` khi assertion sai. `BLOCKED` ghi missing capability, gate hoặc dependency cùng lệnh cuối. `NotRun` khi chưa chạy. Không mang PASS của prototype, mock browser hoặc bài test một lớp sang lớp khác.

Base verification: `bash scripts/quality/studio-tests.sh shared-ui,auth,projects,workbench,graph,generation,agent-platform,guide` chạy **89/89 pass, 0 skipped** từ 28 files. `bash scripts/bf-pipeline.sh triage` báo 103 task và 0 open; trạng thái registry độc lập với evidence. Ở SPEC, visual regression và live runtime của bản migration đều chưa chạy.

## Kết quả U01

| AC | Phạm vi đã chạy | Kết quả |
| --- | --- | --- |
| DS-01 | Scoped Studio 32/32, Chromium contrast 24/24, lint và không tăng reuse baseline | PASS |
| AC-ST-06 | Chromium 1440×900 và 390×844. Chọn ngôn ngữ bằng bàn phím, kiểm reload và System theo OS. Visual fixture của preference đạt ở cả hai viewport. | PASS trong phạm vi browser preferences. Workspace settings ngoài phạm vi U01. |
| AC-ST-16 | Chromium 1440×900 và 390×844. Token active rail, bảng có caption/columns, Modal thoát bằng Escape và trả focus. So ảnh cùng resolved theme giữa chế độ System và explicit, lưu ảnh light/dark của component fixture. | PASS trong phạm vi shared primitives. Visual toàn màn design system và backend token governance chưa được kiểm. |

Evidence cục bộ ở `.businessforge/pipeline-runs/BF-STUDIO-UI-01-U01/`, có SHA-256 ảnh tham chiếu, tám ảnh candidate và receipt của pipeline. Build, architecture và docs-links chạy local. Các kiểm fixture dùng component production với dữ liệu minh họa và preference browser thật. Mốc này chưa chạy acceptance API/PostgreSQL cho các màn nghiệp vụ.
