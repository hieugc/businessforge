# Frontend Technical Specification — BF-API-RESPONSE-01

## 1. Screen and route
Studio tại /; cùng origin cho /api. Giữ layout, token và StatusMessage hiện tại; không thêm nút/link sang cổng API.

## 2. Component tree
SignIn → form username/password → StatusMessage. Thành công đi vào workspace hiện có qua callback, không tạo màn hình mới.

## 3. State ownership
Form sở hữu inputs/pending/error; shared API sở hữu lỗi có kiểu. App chỉ nhận Session hoàn chỉnh. Khi thất bại giữ username, xóa password với sai credentials, không persist password/token tạm.

## 4. User actions and function call graph
Submit → login() → POST login → GET me → callback; Fail → ApiError(stage,status,code,traceId?) → StatusMessage. Nút submit tránh gửi trùng trong pending.

## 5. API contract
[Backend AUTH.LOGIN và AUTH.ME](backend-spec.md). Parse JSON đúng kiểu, nhận ProblemDetails mới và hỗ trợ lỗi legacy dạng error ngắn như dữ liệu nội bộ; không hiển thị chuỗi do server/proxy cung cấp trực tiếp. Network không có HTTP status; response 200 HTML hoặc thiếu field bắt buộc là INVALID_API_RESPONSE.

## 6. Permission matrix
Anonymous có thể gửi form; không render workspace nếu me không hợp lệ, không biến đổi vai trò do API cấp.

## 7. Required UI states
| Tình huống | Thông báo |
|---|---|
| Login 401 | Tên đăng nhập hoặc mật khẩu không đúng. |
| Me 401 | Phiên đăng nhập không còn hợp lệ. Vui lòng đăng nhập lại. |
| 404, 405, HTML hoặc response thành công sai shape | Studio không kết nối đúng dịch vụ đăng nhập. Vui lòng thử lại hoặc báo quản trị viên. |
| 403 | Tài khoản chưa có quyền vào workspace này. |
| 429 | Bạn đã thử quá nhiều lần. Vui lòng chờ rồi thử lại. |
| Mất mạng, 5xx | Không thể kết nối dịch vụ đăng nhập. Vui lòng thử lại. |
| Request bị huỷ do unmount | Không hiện lỗi. |

Hiển thị mã hỗ trợ traceId nếu hợp lệ; không kể URL nội bộ hoặc in ApiError.toString(). Không tự động gửi lại credentials.

## 8. Accessibility and interaction
Dùng vùng báo lỗi được screen reader thông báo; giữ focus hợp lý, thao tác Enter và trạng thái pending bằng bàn phím.

## 9. Browser acceptance
[T-01..T-06](test-spec.md): xác minh network cho cả hai request cùng origin, không hiện chuỗi HTTP thô, không tạo session nếu một bước hỏng.

## 10. Reuse and ownership
SignIn + StatusMessage, shared/api; tránh sao chép parser vào từng feature.

## 11. Non-goals and unresolved questions
Không redesign, không đổi luồng logout hay API base chỉ để né lỗi.
