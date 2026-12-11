# AW-04 · Handoff OpenPencil: Chi tiết Task

**DRAFT · có thể dựng frame nháp; chưa duyệt frame, chưa READY cho BUILD.**
Phạm vi: [AW-04](aw-04.md), dùng chung panel với AW-02/IMP-04. Bổ sung [spec bố cục gốc](../task-detail-screen-spec.md), không tạo màn/route thứ hai.

## 1. Nguồn cần mở trước khi vẽ

- **Hình thức:** [Factory 06](../concepts/factory-06-showcase.png), ô Implementation Factory cho rail navy và phân cấp desktop; [Factory 08](../concepts/factory-08-ui-board.png), ô Implementation Factory/Agent Workbench cho dark; [Factory 07](../concepts/factory-07-ui-kit.png) cho controls và badges. Không lấy số liệu hoặc logo minh họa làm nội dung thật. Mobile theo đặc tả dưới đây, không suy từ thumbnail.
- **Hành vi:** checkout HEAD `83791b7526fc408862c8b145244143674355cf11` + working tree tại thời điểm đọc. [Workbench](../../../../src/BusinessForge.Studio/src/features/agent-workbench/AgentWorkbench.tsx) → [panel](../../../../src/BusinessForge.Studio/src/features/agent-workbench/ImplementationFactoryPanel.tsx) → [selectors](../../../../src/BusinessForge.Studio/src/features/agent-workbench/implementation-task-state.ts), [API client](../../../../src/BusinessForge.Studio/src/shared/api/agent-platform-api.ts) → [endpoints](../../../../src/BusinessForge.ControlApi/Endpoints/AgentWorkbenchEndpoints.cs) → [store](../../../../src/BusinessForge.ControlApi/Persistence/AgentWorkbenchStore.cs). Đây là nguồn tham chiếu tại lúc soạn, chưa phải revision đóng dấu cho BUILD.
- **Entry:** sidebar `Agent Workbench` → tab `Implementation Factory (n)` → `4. Task Board` mặc định khi panel mount. `A/tasks` chỉ là ID/đích IA, không đưa lên thanh địa chỉ. Không thêm Search, Sort, Claim, Back, phân trang hay route chi tiết trong pilot; list hiện theo thứ tự tạo trong workspace, không hứa lọc theo Project.

## 2. Bố cục frame và component

| Vùng | Desktop 1440 × 900 | Mobile 390 × 844 / reflow 320 |
| --- | --- | --- |
| Shell | Rail navy x0/w224; topbar x224/y0/w1216/h64. Nội dung x256/y88, gutter phải 32. Giữ PageHeader, lifecycle strip, tab Workbench, rồi tab Factory theo thứ tự. | Dùng shell hiện có; gutter 16 → w358 (390), w288 (320). Tabs wrap hoặc cuộn trong vùng riêng, không cuộn ngang cả trang. |
| Board | x256/y320 là mốc, đẩy xuống nếu vùng trước wrap; trái w373, gap16, phải x645/w763. Cả hai canh đỉnh; panel padding 20, radius 12. | Một cột: list → detail cùng trang, gap16/padding16. Chọn task không chuyển màn. Ở ≤768px metadata và form cũng một cột. |
| List | `Panel` → heading → form tạo (theo quyền) → trạng thái hoặc danh sách. Form gap8, cách list12; row padding12, gap8, title wrap, badge status, dòng agent/retry ở dưới. | Row ≥44 px; text wrap. Task được chọn có viền/indicator và phải phân biệt được không chỉ bằng màu. |
| Detail | `Panel` → metadata task → metadata agent → blocker nếu có → evidence → Changed Files/Tests → form/action theo quyền. Gap12 giữa nhóm; actions gap8, wrap. | Giữ nguyên thứ tự. Path/JSON wrap trong vùng; cảnh báo minh họa trên, text dưới. Không để JSON đẩy ngang viewport. |

Dùng lại `PageHeader`, `Tabs`, `Panel`, `Button`, `Badge`, `StatusMessage` và hàng chọn hiện có làm cơ sở; không vẽ một UI kit thứ hai. Form có label thực; đối chiếu `FormField` khi handoff phần input phù hợp, không giả định có shared Select/Textarea. Text theo [chuẩn chung](shared-ui-contract.md): Inter/system, H1 28/700, panel title 20/600, body 16/400, label 14, metadata 12–13; path/JSON monospace. Dùng semantic tokens `surface/text/border/primary/selected/focus/warning/warning-bg` trong [tokens.css](../../../../src/BusinessForge.Studio/src/shared/design-system/tokens.css), không tô cứng hai theme. Sidebar navy #102744 là đích concept; light bg/surface/text #F5F7FB/#FFFFFF/#162239; dark #0B1120/#131C31/#F1F5F9. Giữ focus nổi bật, thứ tự Tab theo DOM; Enter/Space chọn task; detail đổi không cướp focus (đích thiết kế, chưa test).

## 3. Copy, state và fixture

Cột hiện tại dùng nguyên văn cho frame đối chiếu; EN dưới đây là bản dịch **đề xuất**, không tuyên bố UI có i18n đầy đủ. Giữ nguyên IDs/trạng thái API như `Planned`, `Blocked`.

| Vùng/state | Copy hiện tại hoặc mẫu đang render | EN đề xuất / điều kiện |
| --- | --- | --- |
| List / Detail | Danh sách Task triển khai · Chi tiết Task | Implementation tasks · Task details |
| Form tạo | Approved Spec · Implementation Task · Generate Plan Task; placeholder `e.g. Implement API + tests`; nếu thiếu spec: Chưa có spec đã duyệt | Chỉ Editor/Admin; dropdown chỉ Approved/HandedOff, có version; submit disabled khi busy/không có spec. Không bịa thao tác phê duyệt ở đây. |
| List loading / detail loading | Đang tải danh sách task từ Control API... · Đang tải chi tiết task... | Loading implementation tasks… · Loading task details…; không hiện Empty. |
| Read error | Không thể tải Implementation Tasks: {error} · Lỗi tải chi tiết task: {error} | Could not load implementation tasks/details. Fixture lỗi an toàn; không đưa raw payload hoặc secret vào frame. |
| Empty | Chưa có task triển khai · Chưa chọn task | No implementation tasks · No task selected. Writer được hướng dẫn chọn spec đã duyệt; Viewer được hướng dẫn liên hệ Editor/Admin. |
| Ready metadata | Agent: {id} · Worktree: {path} · Retries: {n}; Bước cuối thành công: · Trạng thái Agent: | Last completed step · Agent status; thiếu liên kết: Chưa liên kết / Not linked. |
| Blocker | Blocked · Nguyên nhân: {reason} · Bước kế tiếp: {next} | Reason · Next step. Đừng đổi badge task từ Planned sang Blocked chỉ vì agent bị chặn. |
| Evidence | Chưa có bằng chứng · Chưa có bằng chứng kiểm thử hoặc nghiệm thu liên kết với task này. / Bằng chứng nghiệm thu: {value} | No evidence yet / Acceptance evidence; có field không đồng nghĩa có bằng chứng hợp lệ. |
| Diag | Changed Files: · Tests: | Hiện nội dung scope của task; fixture để trống hoặc dữ liệu giả rõ ràng, không trình bày thành PASS. |
| Form detail | Assigned Agent · Worktree Path · Code Review / Evidence Notes | Chỉ Editor/Admin; không đưa credentials/đường dẫn cá nhân vào frame. |
| Mutation | Planned implementation task "{title}". · Task "{title}" -> {status} (retries={n}). | Chỉ dùng khi API trả dữ liệu; khi lỗi hiện StatusMessage lỗi, không giả thành công. |

Fixture dùng spec `Invoice Export (v1)`, task `Build Invoice API` ở `Planned` (retry 0), agent `coder-1` ở `Blocked`, last step `Run unit tests`, reason `Waiting for schema lock`, next `Release lock`; evidence `{}`. Đây là dữ liệu giả tương thích ca browser, không phải job đã chạy. Dùng ba asset hiện có trong [Studio public/assets](../../../../src/BusinessForge.Studio/public/assets): `empty-no-task.png`, `empty-no-evidence.png`, `state-task-blocked.png` (88×88, trang trí, alt rỗng; text luôn độc lập).

## 4. Quyền, API và giới hạn

| Luồng | Nguồn hiện có và ràng buộc cho frame |
| --- | --- |
| Load | GET `/api/agent/specifications`, `/api/agent/implementations`, `/api/agent/agents` cùng lượt; Viewer trở lên. Selected theo ID, fallback task đầu hoặc empty; linked agent theo `assignedAgentId === agentKey`. Scope workspace do API cưỡng chế. |
| Tạo | POST `/api/agent/implementations` với specTaskId, title, agent/path tùy chọn; Editor/Admin, spec ngoài workspace/không có → 404, chưa Approved/HandedOff → 422. UI chọn ID server trả sau refresh; không tạo thao tác bulk. |
| Chuyển trạng thái | POST `/api/agent/implementations/{id}/transition`; Assign → Queued, Start/Resume/Retry → Running (Retry tăng count), Pause → Paused, Submit Review → ReviewPending. Viewer không có form/action. Admin mới thấy Accept → Accepted, Reject → Rejected, Release → Released; Release chỉ enabled khi Accepted và không busy. Không mô tả thêm state guards mà endpoint chưa cưỡng chế. |
| Lỗi/quyền | Khi đọc lỗi không rơi vào empty; 401 có thể đưa về sign-in theo shell, 403 không vẽ như workspace trống. Không đưa nút retry xong giả lập khi chưa có handler. |

**Chặn BUILD phần review/release:** nguồn đang có payload mẫu trong Submit Review (`Program.cs`, một test pass) và Accept (`verified: true`). Không chuyển chúng thành evidence thật, không coi chuỗi status là kiểm thử/duyệt độc lập. Frame có thể ghi chú vị trí các nút như hiện trạng; muốn triển khai cổng nghiệm thu thật phải có task riêng và hợp đồng evidence được xác nhận. Không thêm luồng claim/lease/checkpoint từ mô hình IA vào frame của pilot.

## 5. Frame manifest và tiêu chí kiểm

Dựng layer chỉnh sửa được: text riêng, component instances cho control dùng chung, auto-layout, không dán ảnh dashboard làm nền. Giao tiếp qua cùng một bộ frame cho Codex/Anti:

| Tên frame đề xuất | Fixture / điểm đối chiếu |
| --- | --- |
| AW04-D1440-LIGHT-EDITOR-BLOCKED | Hai cột, badge Planned và Blocked độc lập, missing evidence. |
| AW04-M390-DARK-EDITOR-BLOCKED | Cùng task và thứ tự dữ liệu; list trước detail, actions wrap; kiểm lại tại 320px. |
| AW04-D1440-LIGHT-VIEWER-EMPTY | Hai phần empty; không có form tạo hoặc actions. |
| AW04-M390-LIGHT-EDITOR-LOADING | Loading riêng list/detail, không thấy empty. |
| AW04-D1440-DARK-VIEWER-ERROR | Lỗi đọc riêng; không hiện empty hay dữ liệu workspace khác. |
| AW04-D1440-LIGHT-ADMIN-ACCEPTED | Hiện action Admin và điều kiện Release; đặt nhãn fixture, không tạo approval. |

Với mỗi export lưu: ID frame, tên, viewport/theme/role/state, path file chỉnh sửa được, path PNG, SHA-256 của spec và export, source revision + thay đổi liên quan, người duyệt và ngày duyệt. **Chưa có frame ID, export hay người duyệt.**

| AC | Điều cần quan sát | Lệnh/điểm nối và khoảng trống |
| --- | --- | --- |
| AW04-P01 | Admin fixture tạo task đúng ID; Planned + agent Blocked + thiếu evidence đồng thời; ba ảnh state load; 500 không hiện empty. | `node tests/E2E/impl-task-detail-e2e.cjs`; có fixture PostgreSQL riêng và probe 500; bổ sung assert badge Planned trong detail theo scope, không suy từ screenshot. |
| AW04-P02 | 1440 Light và 390 Dark thật; 320/zoom 200% không tràn cả trang; list trước detail; keyboard giữ focus/selection. | Cùng script mới check overflow 390; cần assert theme thực vì chọn dark có catch, DOM order/reflow và focus. Không dùng tên PNG để chứng minh theme. |
| AW04-P03 | Viewer không thấy nút ghi và POST bị server từ chối; Editor không có Accept/Reject/Release; Admin ngoài Accepted không Release. | Cần bổ sung fixture 3 role và assertion UI + API, không suy từ ảnh Admin hiện tại. |
| AW04-P04 | Frame đúng concept, có layer chỉnh sửa, đủ 6 biến thể, không thêm UI/API ngoài phạm vi; spec/export ghim hash. | Review OpenPencil thủ công, tách khỏi Playwright; ghi sai khác và quyết định duyệt. |

**NOT RUN** cả bốn AC trong lượt sửa docs. Không đổi trạng thái 42 mục còn lại; nhân mẫu này sau khi AW-04 được duyệt, không sao chép các endpoint hay quyền sang màn khác.
