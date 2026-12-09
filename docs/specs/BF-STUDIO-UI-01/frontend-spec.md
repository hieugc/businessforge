# Frontend Technical Specification — BF-STUDIO-UI-01

## 1. Screen and route

[Catalog chi tiết](screens.md) xác định entry, bố cục, thao tác, quyền và trường hợp lỗi. Vùng chính gồm đăng nhập, dashboard, projects, workbench, designer, graph, generation, templates, factory và quản trị. Nav có thể chọn panel hiện hữu trong shell.

## 2. Component tree

Shell sau đăng nhập gồm Sidebar + Header + Main + vùng status/dialog. Workbench gồm toolbar revision, navigation theo feature và panel detail. Designer gồm danh sách entity, inspector và canvas/bảng quan hệ. [Bố cục và token](visual-system.md)

## 3. State ownership

Session ở App; workspace và project ID định phạm vi cho tải dữ liệu. Tìm kiếm/lọc ở catalog tương ứng. Draft ở Workbench; theme/ngôn ngữ theo preference cá nhân. Không lưu credential vào preference.

## 4. User actions and function call graph

Projects → Open → Workbench → Entity → ERD → Save → Generate → Explorer. Điều hướng khỏi draft bẩn cần lựa chọn rõ. Modal trợ giúp và panel tài khoản khôi phục focus và giữ ngữ cảnh.

## 5. API contract

[Giao diện API](backend-spec.md) quy định endpoint được dùng. Dữ liệu chưa có hiển thị trống, unavailable hoặc ẩn tính năng theo [catalog](screens.md).

## 6. Permission matrix

Viewer đọc catalog, revision và artifact trong scope. Editor quản lý draft, commit và gửi job khi được cấp quyền. Admin quản lý user trong workspace. App sinh dùng quyền của chính app.

## 7. Required UI states

Mỗi màn phân biệt loading, thành công có dữ liệu, thành công trống, không có kết quả lọc, denied, lỗi, retry và stale khi áp dụng. Thông báo lỗi giữ phần input người dùng có thể sửa.

## 8. Accessibility and interaction

Đáp ứng bàn phím, focus return, reflow 320 px, reduced motion, ngôn ngữ VI/EN và screen reader. Canvas có bảng thay thế. Bảng trên màn hẹp ưu tiên tên và hành động. [Quy tắc thị giác](visual-system.md)

## 9. Browser acceptance

Kiểm desktop 1440, tablet 1024, mobile 390 và 320, zoom 200%. Ghi screenshot cho Sign In lỗi, Overview, Projects, Workbench, Entity, ERD và Explorer. [Kịch bản kiểm thử](test-spec.md)

## 10. Reuse and ownership

Giữ React/Vite, session client và semantic token. Dùng template khi thay đổi app sinh. Link owner từng vùng đã có trong [kiến trúc giao diện](../../architecture/ui/README.md).

## 11. Non-goals and unresolved questions

Ba ảnh là định hướng visual. Tỷ lệ hoàn thành, notification count, tab không có schema, thao tác thiếu API và ảnh demo không được dùng làm dữ liệu chính thức.
