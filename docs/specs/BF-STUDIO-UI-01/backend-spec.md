# Backend Technical Specification — BF-STUDIO-UI-01

## 1. Runtime and architecture context

Hợp đồng target dùng database workspace làm nguồn catalog, revision và seed đã chọn. Backend hiện còn fallback từ file được ghi trong [spec factory](../factory-acceptance.md). Các kiểm tra giao diện dùng dữ liệu theo actor và scope.

## 2. API contract

| Tác vụ | Điểm nối hiện có |
| --- | --- |
| Đăng nhập và danh tính | POST `/api/auth/login`, GET `/api/auth/me` |
| Catalog và tạo project | GET/POST `/api/projects` |
| Load, validate, lưu | GET `/api/projects/{id}/manifest`, GET `…/revisions/head`, POST `…/revisions/validate`, POST `…/revisions` |
| Sinh và tải | POST `/api/projects/{id}/generation-jobs`, GET `/api/generation-jobs/{jobId}`, GET `…/artifacts/{artifactId}/content` |
| Thiết lập project | GET/PUT `/api/projects/{id}/settings` |
| Quản lý thành viên | GET/POST `/api/users`, PUT `/api/users/{id}/role`, DELETE `/api/users/{id}` |

Dấu `…` giữ cùng tiền tố project hoặc job của dòng. Templates cần service được cấu hình. [Endpoint nguồn](../../../src/BusinessForge.ControlApi/Endpoints/)

## 3. Typed interfaces and functions

Giữ contract công khai hiện hành cho session, project, manifest, job và artifact. Các field còn thiếu như ngày cập nhật hoặc lifecycle chỉ trở thành cột hiển thị khi nguồn trả giá trị có nghĩa.

## 4. Actual call graph

Client gửi định danh project → API xác thực actor và scope → đọc/ghi bản được phép → UI áp dụng kết quả vào đúng phiên. Save trả revision mới trước khi người dùng chọn Generate.

## 5. Data model and database effects

CRM, HRM, Inventory là ví dụ record project. Các bảng và form app sinh đọc database của app. KPI theo workspace cần truy vấn có phạm vi và kỳ thời gian rõ ràng.

## 6. Validation, authorization and transaction sequence

401 ở luồng đã đăng nhập yêu cầu xác thực lại. 403 giữ phiên và thông báo thiếu quyền. 404 tài nguyên ngoài scope dùng thông báo không tìm thấy. 409 khi lưu mở so sánh; 422 hiển thị chẩn đoán gắn field.

## 7. Test-first specification

Đặt hai workspace có tên dự án giống nhau nhưng khác ID. Dùng Editor và Viewer kiểm list, create, validate, save và download. Mọi thao tác bị từ chối phải giữ nguyên bản ghi.

## 8. Tool plan

Ưu tiên kiểm hợp đồng với HTTP thật và DB cô lập. Mock đủ cho trạng thái render. Ghi tách hai loại kết quả.

## 9. Generated/custom ownership

Download gắn đúng job/attempt/artifact. App sau giải nén chạy với cấu hình DB riêng; giao diện chỉ mô tả thành công khi receipt đáp ứng điều kiện.

## 10. Observability and security

Hiển thị correlation ID khi được phép và mã lỗi hữu ích. Che credential, bearer và đường dẫn máy chủ khỏi toast, log browser và ảnh nghiệm thu.

## 11. Non-goals and unresolved questions

Search toàn workspace, notification feed, KPI theo tháng, reset mật khẩu và export ERD cần hợp đồng hoặc khả năng thực thi riêng trước khi bật.
