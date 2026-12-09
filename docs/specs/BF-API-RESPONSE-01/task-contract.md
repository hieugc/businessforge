# Task Contract — BF-API-RESPONSE-01

## 1. Metadata
Status: DRAFT

- Kind: fullstack; owner chưa phân công; chưa tạo task thực thi.
- Business rule: giữ nguyên xác thực, vai trò và workspace hiện có. Đây là hợp đồng HTTP của nền tảng, không sửa Business IR hay manifest của app được sinh.

## 2. Business outcome
Người dùng chỉ mở Studio. Studio phân biệt sai thông tin đăng nhập với lỗi đường dẫn, lỗi mạng và phiên không hợp lệ. Thông báo không hiển thị exception thô hoặc đổ lỗi cho người dùng khi API cấu hình sai.

## 3. Actors and permissions
Khách chỉ gọi login; người có token hợp lệ mới gọi được me. Thành viên phải giữ nguyên workspace và quyền do server xác định.

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| UC-AUTH-01 | Gửi form | Studio một origin | Chỉ tạo phiên sau khi login và me đều thành công | R-AUTH-01 | Anonymous → authenticated |
| UC-AUTH-02 | Request lỗi | Có hoặc không có body lỗi | Thông báo theo giai đoạn và loại lỗi | R-AUTH-02 | Không nâng quyền |

## 5. Invariants and data effects
Không migration, không đổi password, không tạo user/workspace. Không tự retry POST login; không lưu token tạm nếu me thất bại. Không đổi hành vi các API ngoài auth ở lát cắt đầu.

## 6. Error and edge cases
Xem ma trận HTTP ở [backend](backend-spec.md) và ma trận UI ở [frontend](frontend-spec.md).

## 7. Scope and non-goals
Chuẩn phản hồi dùng chung, triển khai đầu tiên trên login/me và lỗi tuyến trong quá trình đăng nhập. Những nhóm API khác áp dụng từng lượt sau, không đổi success payload, artifact/download hay API của ứng dụng sinh ra.

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| AC-01 | Admin hợp lệ | Đăng nhập cùng origin | Mở workspace với đúng vai trò | T-01 | NotRun |
| AC-02 | Credentials bị từ chối | POST trả 401 | Báo sai thông tin, không tạo phiên | T-02 | NotRun |
| AC-03 | Login hoặc me không tới đúng tuyến | Trả 404 hoặc HTML | Báo lỗi dịch vụ, xác định đúng bước | T-03/T-04 | NotRun |
| AC-04 | Có 403, 429, 5xx, mất mạng hoặc huỷ | Request kết thúc | Xử lý riêng, không lộ dữ liệu, không tự retry | T-05/T-06 | NotRun |
| AC-05 | API từ chối hoặc trả body lỗi lạ | UI nhận response | HTTP status được giữ; không hiện nội dung thô | T-07/T-08 | NotRun |

## 9. Approved assumptions and open questions
Không kết luận vì sao từng lần trả 404 trước khi kiểm cả hai request. Bootstrap hiện bỏ qua user đã có, nên thay .env.local không tự đổi mật khẩu.

## 10. Traceability
UC-AUTH-01/02 → [typed boundaries](interface-contract.md) → login/me → không ghi DB → [T-01..08](test-spec.md).
