# Phụ lục · Tabs, luồng bổ sung và bề mặt riêng

53 mục theo dõi không cộng thẳng vào 43: gồm alias, bước, dialog, tabs và bề mặt khác. Bố cục dùng [chuẩn chung](shared-ui-contract.md) cùng spec cha; chưa chứng minh từng tab có API/runtime riêng. Từng dòng ghi bố cục và một kiểm chứng cụ thể.

## ST-UI · luồng Studio ngoài hoặc chồng với Master

| ID | Vùng | Bố cục | Hành vi/tiêu chí |
| --- | --- | --- | --- |
| ST-UI-001 | Màn đăng nhập | Auth · desktop hai vùng, form bên phải tối đa 440 px; mobile full-width form. Copy ‘Tên đăng nhập / Username’, ‘Mật khẩu / Password’, ‘Đăng nhập / Sign in’. | Auth login → session; 401 lỗi chung, giữ username, focus trở lại; không thêm reset mật khẩu nếu chưa có contract. |
| ONB-WIZ | Wizard khởi tạo Project | Form dọc và stepper ở trên; bước Project, definition, profile, kiểm tra và xác nhận; mobile stepper gọn và một cột. | Gắn ST-02/ST-13/ST-18; thất bại sau save không tạo project hoặc job lần hai; quay lại đúng bước còn thiếu. |
| ONB-TOUR | Tour và trợ giúp theo tính năng | Overlay gắn anchor hiện có, title/nội dung/step/Next/Back/Close; fallback đọc hướng dẫn dạng chữ khi không có target. | Không tự mở tính năng không có quyền; đóng/trở lại giữ draft và focus. Đặc tả thẻ tour riêng theo feature-onboarding-tours.md. |
| SES-MENU | Menu tài khoản và hết phiên | Menu từ header, hiển thị danh tính/workspace đã xác minh, VI/EN/theme theo nơi đang có và Sign out; không hiện credentials. | Hết phiên dừng thao tác ghi, xóa phạm vi nhạy cảm; xử lý draft theo chính sách lưu hiện hành chứ không tự upload. |
| ST-UI-008 | API Validation | Inspector editor ST-09; input mẫu bên trái, expected/diagnostics bên phải; filter lỗi theo field. | POST revisions/validate không ghi DB; offline là chưa xác minh, không phải pass. |
| ST-UI-009/010/011/012 | Graph, Impact, ERD và Sequence | Tab trên canvas, panel node/edge bên phải, list tương đương dưới khi mobile; cùng selection theo stable ID. | Sequence chưa bind hiện ‘Chưa có dữ liệu thực thi / No execution data’; không coi mô hình là run thật. |
| ST-UI-013 | Rule Tests / Scenario Designer | Danh sách case, form input/expected và bảng actual dưới; hiển thị revision/hash ở header. | Chạy trên exact revision; dirty hoặc chưa save chặn run, không suy bằng chứng runtime từ local validation. |
| ST-UI-014/015 | JSON Source / Revision Comparison | Tabs source/diff; hai cột local/remote desktop, mobile chọn bản nhưng giữ context; label revision và unresolved conflicts. | JSON lỗi giữ nguyên input, Viewer read-only; 409 hiện local/base/head; không auto-merge. |
| ST-UI-016/017 | Permission Diff và Stored Review | Bảng Before/After/Added/Removed, badge local hoặc receipt đã lưu; hành động duyệt quanh exact revision. | Local diff không phải approval; role thiếu quyền/receipt stale không được approve. |
| ST-UI-019 | Template Catalog | Toolbar tìm/lọc, list version/metadata, inspector và Create khi service cho phép. | GET/POST /api/templates theo hợp đồng; unavailable/403 khác empty, không thêm nút xóa template. |
| ST-UI-020 | Factory Views Inventory | Bảng descriptor tên/loại/tình trạng; panel giải thích khác app đã sinh. | Đọc descriptor, không launch app từ slug; chỉ nối tới runtime có receipt hợp lệ. |
| ST-UI-021 | Guide Modal / Guide Workbench | Header Help, modal mục lục và vùng hướng dẫn, fallback văn bản; editor guide là subview riêng theo quyền. | Thiếu WebGL vẫn có chữ và keyboard; Escape khôi phục focus; schema validation trước import. |

## AW-01 · 11 tab Specification Factory

| ID | Vùng | Bố cục | Hành vi/tiêu chí |
| --- | --- | --- | --- |
| SPE-01 | Inbox | List/công cụ tạo trái; card yêu cầu và quick actions phải. | Tạo xong chọn đúng record server trả về; lỗi không mất form. |
| SPE-02 | Analysis | Brief/draft đầu, danh sách ràng buộc và khối xác nhận cạnh editor. | Không biến phân tích chưa xong thành Approved; lộ blocker và next step. |
| SPE-03 | Research | Danh sách nguồn/giả định cạnh editor; mỗi mục có provenance. | Nguồn trống ghi ‘Chưa có nguồn / No source’; không tự suy kết quả nghiên cứu live. |
| SPE-04 | Arena | So sánh hai phương án cạnh nhau; mobile xếp theo phương án. | Không cho chọn khi thiếu trade-off hoặc không có evidence; UI hiện có thể dùng panel chung. |
| SPE-05 | Candidates | Bảng candidate/version/estado, inspector assumptions/diff. | Chọn A không lấy evidence của B. |
| SPE-06 | Review | Notes và tiêu chí theo từng bản; decision có role và timestamp. | Không tự duyệt; quyết định không có receipt chỉ là draft. |
| SPE-07 | Prototype | List artifact/preview/phạm vi minh họa và hộp giới hạn. | Không có runtime receipt → ghi prototype, không ‘Delivered’. |
| SPE-08 | Spec Editor | Editor và outline/revision, validation dưới; save có trạng thái busy. | Lỗi giữ input; revision đã duyệt không bị ghi đè. |
| SPE-09 | Validation | Bảng rule/path/severity, focus đến trường lỗi, trạng thái chưa chạy. | Mất service không hiện Pass; Verify khác Save. |
| SPE-10 | Approval & History | Phần exact spec revision, Approve/Reject theo quyền; timeline phía dưới. | Lỗi stale/self approval không thêm dòng Success. |
| SPE-11 | Execution Plan | Dependency list/steps và spec revision header; khóa next action khi chưa duyệt. | Plan khác kết quả thực thi; không hiển thị export receipt nếu chưa có. |

## AW-02 · 11 tab Implementation Factory

| ID | Vùng | Bố cục | Hành vi/tiêu chí |
| --- | --- | --- | --- |
| IMP-01 | Approved Specs | Danh sách revision đã duyệt, panel ID/hash trạng thái. | Draft/rejected không tạo implementation plan. |
| IMP-02 | Impl Plans | List plan và thứ tự bước, inspector revision/profile. | Plan không chạy ≠ job chạy. Không bịa endpoint. |
| IMP-03 | Dependency DAG | Canvas ở giữa, inspector và danh sách dependencies keyboard-accessible. | Chưa có DAG UI độc lập trong panel hiện tại; mock chỉ dựa vào dependency contract sau xác nhận. |
| IMP-04 | Task Board / Chi tiết Task | Dùng đầy đủ spec AW-04, list và chi tiết một trang mobile. | Task status và agent state tách; Viewer không thấy write. |
| IMP-05 | Agent Assignment | Task và target agent bên trái; form grant/ownership ở detail. | Agent không còn eligible thì disable/refetch, không suy claim thành công. |
| IMP-06 | Worktrees | List worktree và revision; detail ownership/path rút gọn. | Không lộ path nội bộ ngoài scope và không thêm xóa/reset worktree. |
| IMP-07 | Execution Monitor | Timeline có step, attempt và nguồn evidence, blocker kế tiếp. | Không hiện percent tự ước tính nếu không có mẫu số. |
| IMP-08 | Build & Tests | Bảng outcome và check log theo exact candidate. | NotRun, Skip, Blocked không thành Pass. |
| IMP-09 | Code Review | Diff summary, exact candidate, notes/decision có grant. | Không cho approve khi candidate đã đổi. |
| IMP-10 | Evidence | Receipt/artifact list, preview có digest và scope. | Không nhập evidence lạ hoặc cũ như bằng chứng task hiện tại. |
| IMP-11 | Releases | Candidate và readiness, receipt và xác nhận khi đủ gate. | Không biến tab Releases thành pipeline deploy; Admin/accepted theo hợp đồng thật. |

## Evaluation và Operations · 11 tab

| ID | Vùng | Bố cục | Hành vi/tiêu chí |
| --- | --- | --- | --- |
| EV-01 | Comparison | Toolbar chọn model/config và bảng so sánh cột metric, output caption. | Thiếu run có cùng fixture ghi unavailable, không ranking từ số giả. |
| EV-02 | Model Registry | List model/provider và capability detail, không hiển thị secret. | Registry không đồng nghĩa provider có key hoặc model live. |
| EV-03 | Benchmarks | List scenario, input fixture version, expected và criteria panel. | Đổi fixture tạo phiên bản mới, không sửa kết quả cũ. |
| EV-04 | Runs & Scorecards | List run/candidate, detail case/pass/failed/skipped và nguyên nhân. | Không hiện PASS từ sample/missing receipt. |
| EV-05 | Token & Cost | Filter run/time, summary có đơn vị và bảng theo run. | Không tính chi phí nếu provider không trả usage/rate. |
| EV-06 | Skill Effectiveness | Danh sách skill, control/baseline và so sánh fixtures. | Không đủ cặp so sánh thì kết luận NotRun, không suy cause. |
| EV-07 | Regressions | Bảng delta giữa baseline/candidate, chỉ rõ threshold/test. | Không so khác fixture hoặc metric unit. |
| OPS-01 | System Health | Card liveness/readiness tách nhau, timestamp, refresh. | Readiness unknown không hiện Healthy toàn hệ thống. |
| OPS-02 | Checkpoints & Resume | List checkpoint, detail scope/owner/base SHA/spec. | 422 hết hạn giữ context hiện tại; không resume khác ID. |
| OPS-03 | Observability | Time range, bảng events redacted, trace link nếu có. | Forbidden khác empty, không render raw secret. |
| OPS-04 | Tool Policies | Bảng policy và form Admin, read-only view nếu có grant. | Viewer không submit; backend thực thi quyền, UI chỉ phản ánh. |

## App standalone và MCP host

| ID | Vùng | Bố cục | Hành vi/tiêu chí |
| --- | --- | --- | --- |
| GEN-UI-01 | Shell và tài nguyên | Sidebar/nav + main, mobile menu dialog; nhãn ‘Tài nguyên / Resources’. | Chỉ hiện tài nguyên được generate và cấp; không dùng Studio auth/cookie/route. |
| GEN-UI-02 | Danh sách dữ liệu | Toolbar truy vấn, bảng/list, pager chỉ khi contract hỗ trợ; nút Create theo capability. | Không suy search/sort từ field; loading/empty/error khác nhau. |
| GEN-UI-03 | Chi tiết bản ghi | Header ID/tên, nhóm field theo DTO, link quay lại list; trạng thái not-found. | 404 không tự mở form Create. |
| GEN-UI-04 | Tạo bản ghi | Form có field label, required, enum helper và submit pending. | Chỉ báo đã tạo sau khi persist response; 403 không rò dữ liệu. |
| GEN-UI-05 | Sửa bản ghi | Form dữ liệu gốc và lỗi conflict; preserve input khi stale. | Không auto-merge hoặc thêm Delete nếu không có contract. |
| GEN-UI-06 | Dashboard/báo cáo/workflow tùy chọn | Card/chart có bảng thay thế, nguồn/timeframe; non-supported ẩn. | Chỉ render nếu typed declaration, handler, receipt tồn tại. |
| GEN-UI-07 | Theme, trạng thái và extension slots | Token độc lập Studio; variants có slot ID/version rõ; empty/denied/conflict. | Regenerate giữ custom-owned source; slot version không tương thích có diagnostic. |
| MCP-UI-01 | Panel MCP | Cột descriptor trên, diff/evidence bên dưới; compact host, disconnected state. | Proposed; action Generate/Review/Attach chỉ khi bridge và grants thật. |
