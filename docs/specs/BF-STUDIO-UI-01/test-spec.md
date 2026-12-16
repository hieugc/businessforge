# Independent Test Specification — BF-STUDIO-UI-01

## Source of expected behavior

Lấy kết quả mong đợi từ actor/workspace, revision được ghim, grant, job receipt và bản ghi DB do fixture chuẩn bị trước. Ảnh gốc dùng để so bố cục, thứ bậc, icon và trạng thái visual.

## Test matrix

| ID | Tình huống | Kết quả quan sát được |
| --- | --- | --- |
| AC1 | Mở shell ở desktop, mobile và zoom 200% | Nav hiện mục đang chọn, drawer trả focus, form/CTA không tràn trang. Dashboard thiếu nguồn trend ẩn trend. |
| AC2 | Đăng nhập đúng, sai, endpoint 404; Viewer thử tạo | Chỉ login và xác nhận phiên thành công mới mở workspace. Phân biệt sai thông tin, dịch vụ lỗi và thiếu quyền; create bị từ chối không có bản ghi mới. |
| AC3 | Hai workspace A/B, chọn B khi request A chậm; DB trống hoặc có project chỉ tồn tại trong DB | Không lộ hàng/count A. DB trống hiển thị empty. Project mới xuất hiện theo scope; không cần thêm tên vào UI. |
| AC4 | Thêm entity có field bắt buộc, thêm FK, mở ERD và bảng thay thế | Cùng ID/quan hệ trên cả hai view. Đổi zoom không làm dirty. Liên kết không hợp lệ báo đúng field. |
| AC5 | Hai Editor cùng base revision; commit lần hai stale; refresh rồi generate và tải ZIP | Giữ draft xung đột. Chỉ enqueue revision hợp lệ. Không trộn attempt cũ, từ chối tải khác workspace, xác minh digest của artifact tải về. |
| AC6 | Service template tắt; Admin hủy thu hồi; đổi VI/EN, Dark/System rồi mở Guide | Hiện unavailable đúng chỗ, hủy không gửi request, tên project giữ nguyên, đóng Guide về đúng tab và focus. |
| AC7 | Dùng bàn phím để chọn tab, đọc lỗi, thao tác entity và ERD; tắt WebGL, bật reduced motion | Focus dễ thấy, form lỗi có nhãn, thứ tự đọc hợp lý, thông tin graph/Guide vẫn khả dụng. |
| AC8 | App sinh chỉ có metadata; panel MCP thiếu bridge | App hiển thị capability thực có, không xuất hiện CRUD suy đoán. MCP báo thiếu host, không báo job thành công. |

## Original reproduction / exit predicate

Khi BUILD từng unit, pin ca cụ thể, fixture và lệnh từ [kế hoạch kiểm Support adoption](support-adoption-verification.md). Chạy lại cùng ca trên candidate để đối chiếu focus/layout và request/response, revision hoặc DB record của đúng scope. Với lỗi backend hay persistence, dùng API thật và dữ liệu thử cô lập. Lưu kết quả visual và runtime riêng theo từng surface.

## RED proof

Khi triển khai, viết ca độc lập cho thay đổi tương ứng. Ví dụ đổi workspace trước khi response cũ về phải phát hiện nếu hàng của A được render trên B.

## GREEN proof

Ghi commit, viewport, locale, role, workspace thử, bằng chứng UI/API/DB và kết quả. Support screenshots theo [mapping 48 surfaces](support-adoption-mapping.md) là điểm so visual của migration. Mục tiêu nghiệp vụ cần response hoặc receipt của đúng phiên.

## Regression and independence

Kiểm theme sáng/tối, empty/error/success, tab/drawer bằng bàn phím, dirty/conflict, denial và generated app độc lập. Trạng thái hiện tại của ma trận là chưa chạy nghiệm thu UI.
