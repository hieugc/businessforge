# User Onboarding Tour theo tính năng

Mỗi tour hướng dẫn một việc người dùng đang làm, trên màn hình hiện tại. Không biến sidebar thành danh sách chức năng phụ. Triển khai sau [panel tiến trình Project](project-process-panel.md) và [Graph Editor](../BF-FLOW-STUDIO-01/graph-editor-ux.md), để tour gắn vào điều khiển thật, không nhắc tới mục đã ẩn.

## Cách mở và hành vi chung

- Tên ở thanh công cụ: **User Onboarding Tour / Hướng dẫn tính năng**. Ở trang workspace nút mở tour workspace; trong Project tự chọn tour theo bước/tab; trong modal Graph Editor có nút trợ giúp riêng. Không tự mở lại khi người dùng đổi tab hay mở lại app.
- Bước tour có ID ổn định, target `data-tour` do feature sở hữu, tiêu đề và hướng dẫn VI/EN, vai trò đủ điều kiện và điều kiện hiện tại. Chỉ chọn target đang gắn **và nhìn thấy**; không nhảy âm thầm sang tab khác, không thay Project/revision, không tự click, lưu, generate, chạy mô phỏng hay gửi dữ liệu.
- Tái sử dụng Driver.js đã có. Chỉ một tour hoạt động. Đóng khi đổi Project, đăng xuất, hoặc đóng editor; Escape đóng tour trước và trả focus về nút gọi tour. Hỗ trợ bàn phím, viewport hẹp, theme và reduced motion. Nếu thư viện không thể highlight bên trong native dialog mà vẫn giữ focus, dùng hướng dẫn nội tuyến trong dialog thay vì phá focus trap.
- Vai trò Viewer thấy các bước xem, không thấy chỉ dẫn thực hiện hành động bị cấm. Khi chưa có Project, nút chỉ dẫn vào Dự án. Khi bước hoặc feature chưa có trên giao diện thật, không tạo anchor giả hoặc quảng cáo khả năng chưa chạy.
- Nếu lưu lịch sử đã xem, lưu theo người dùng, workspace, tour ID và phiên bản; không lưu token, dữ liệu Project hay nội dung bản nháp. Luôn cho chạy lại theo yêu cầu.

## Nội dung tour và điểm neo dự kiến

Các ID dưới đây là tên ngữ nghĩa đề xuất; trước khi thêm phải kiểm điều khiển tương ứng, không coi là anchor đã có. Mỗi mũi tên là một bước; text dưới đây là hành vi để viết tooltip VI/EN, không phải nhãn cứng cho API.

| Tour / tính năng | Các bước người dùng cần làm | Phạm vi |
| --- | --- | --- |
| Workspace / Tổng quan | Dự án gần đây → mở Dự án → xem ngôn ngữ và chủ đề | Không đưa bốn mục riêng trở lại sidebar |
| Auth / Đăng nhập | Nhập tài khoản → đăng nhập → đọc lỗi có hướng xử lý | Trợ giúp nội tuyến; không đọc hoặc ghi vào trường mật khẩu |
| Projects / Dự án | Đổi từ danh sách sang Project → nhận diện tên/trạng thái → mở đúng Project | Editor/Admin mới thấy bước tạo |
| Onboarding Wizard | Tên và slug → entity đầu tiên → chọn hành vi rõ ràng → xem lại rồi tạo | Không tự gửi form |
| Business Workbench | Mở Thiết kế → quy tắc/API/quyền → kiểm bản nháp → lưu revision | Nêu rõ viết nháp khác với lưu |
| Entity Designer | Thêm entity → thêm trường có kiểu → tạo quan hệ → xem lại trên ERD | Không nhập dữ liệu mẫu tự động |
| Graph / ERD | Chọn ERD → xem quan hệ → fit diagram → đọc bản nháp/revision | Chỉ đọc; không dùng thao tác Flow trong ERD |
| Workflow Designer / Flow Editor | Mở modal → thêm If → chọn toán hạng/toán tử → nối Đúng/Sai → validate → áp dụng vào nháp | Highlight trong editor; chỉ hiện khối có hỗ trợ |
| Generation Explorer | Kiểm revision → theo dõi job → đọc lỗi → phân biệt JSON và ZIP → tải artifact có quyền | Không nói ZIP tồn tại khi chỉ có manifest |
| Code Explorer | Chọn artifact thuộc revision → tìm file → xem nguồn/liên kết symbol | Chỉ bật nếu màn và artifact thật tồn tại |
| Testing | Chọn revision đã lưu → mở kịch bản → chạy chủ động → xem log/kết quả | Tách mô phỏng/fixture khỏi kết quả API thật |
| Review | Chọn revision → xem diff và thay đổi quyền → đọc evidence → thực hiện hành động nếu đủ quyền | Tour không tự phê duyệt |
| Template Catalog | Tìm/lọc template → xem khả năng tương thích → đọc lý do không khả dụng | Trạng thái dịch vụ tắt không phải danh sách rỗng |
| Factory Inventory | Lọc descriptor → xem contract/phạm vi → phân biệt inventory và route đang chạy | Chỉ đọc |
| Hướng dẫn / Guide | Chọn chủ đề → mở checklist → quay lại đúng màn đang làm | Không thay Project hoặc bỏ bản nháp |

Ví dụ tooltip **Graph/Flow**:
- VI: “Chọn toán tử: khi cả hai toán hạng là số, chọn Lớn hơn (>), rồi nối riêng hai nhánh Đúng và Sai.”
- EN: “Choose an operator: when both operands are numbers, pick Greater than (>), then connect the True and False outputs separately.”

## Nghiệm thu Playwright

| ID | Kỳ vọng |
| --- | --- |
| TOUR-01 | Workspace → Project → ERD → Graph Editor: gọi tour ở từng ngữ cảnh chỉ highlight anchor nhìn thấy của màn đó; không còn anchor sidebar cũ. |
| TOUR-02 | Viewer không được hướng dẫn thao tác ghi; không có phiên bản giả của các bước quyền hạn bị chặn. |
| TOUR-03 | Tiếp/Trước/Escape và focus return hoạt động trên desktop và viewport hẹp, kể cả trong modal editor. |
| TOUR-04 | Chuyển VI/EN và Sáng/Tối/Hệ thống; tooltip không tràn, target không bị che, giảm chuyển động hoạt động. |
| TOUR-05 | Đổi Project khi tour đang mở: tour đóng, không lẫn job, không gửi ghi dữ liệu và không lặp lại tự động. |
| TOUR-06 | Thiếu anchor do trạng thái màn hình/API: bỏ qua có chủ đích hoặc giải thích vì sao tour chưa khả dụng; không treo/hang. |

Chưa chạy các ca trên. Các ca luồng nghiệp vụ thật vẫn theo PP/GE; không thay bằng smoke test tour.
