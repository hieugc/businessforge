# Task Contract — BF-STUDIO-UI-01

## 1. Metadata

Status: DRAFT

Đặc tả thiết kế Studio từ ba bảng ảnh của người dùng. Phạm vi gồm giao diện, các điểm nối dữ liệu và kiểm thử đề xuất.

## 2. Business outcome

Người dùng đăng nhập, mở dự án thuộc workspace, chỉnh sửa định nghĩa, kiểm tra revision và tải ứng dụng đã sinh khi worker trả đủ bằng chứng.

## 3. Actors and permissions

Viewer đọc dữ liệu trong scope. Editor thao tác bản nháp, lưu và sinh theo quyền API. Admin còn quản lý thành viên. Người dùng ứng dụng được sinh có phiên và grant riêng.

## 4. Use cases and business rules

UC1 đăng nhập và chọn project. UC2 sửa entity và xem cùng quan hệ trên ERD. UC3 lưu revision, gửi job và tải artifact. UC4 quản lý template, quyền hoặc tùy chọn trong phạm vi được cấp. Chi tiết từng bước ở [catalog](screens.md).

## 5. Invariants and data effects

Mọi dữ liệu thuộc project gắn workspace và project ID. Thao tác phóng to ERD, chọn tab, lọc list và mở Guide chỉ thay đổi trạng thái giao diện.

## 6. Error and edge cases

Lỗi mạng cho phép thử lại thao tác đọc. Với mutation chưa rõ kết quả, tra lại revision hoặc job trước khi gửi lần nữa. Xử lý 401, 403, 404 và 409 theo [đặc tả backend](backend-spec.md).

## 7. Scope and non-goals

Bao phủ các màn và đích menu trong ba ảnh, các vùng đã có ở Studio, cùng quy tắc bàn giao cho app sinh và MCP. Việc cấp API tổng hợp, thiết kế luồng reset mật khẩu và triển khai runtime thuộc các phạm vi riêng.

## 8. Independent acceptance criteria

AC1 đúng shell và breakpoint. AC2 đăng nhập và phân quyền. AC3 đổi workspace sạch dữ liệu cũ. AC4 sửa mô hình đồng bộ ERD. AC5 revision và job nhất quán. AC6 tra cứu, quản trị và preference. AC7 truy cập bằng bàn phím. AC8 độc lập Studio, app sinh và host. [Ma trận nghiệm thu](test-spec.md)

## 9. Approved assumptions and open questions

Chọn nhãn Tổng quan cho Dashboard, chọn bộ KPI Projects/Entities/Relationships/Generated Apps từ hai bảng. Màu lấy theo token repo. Logo cuối cùng và nguồn số liệu toàn workspace cần xác nhận trước triển khai.

## 10. Traceability

[Ảnh nguồn và mục lục](README.md) · [Kiến trúc UI hiện hành](../../architecture/ui/README.md) · [Luồng dữ liệu từ database](../factory-acceptance.md)
