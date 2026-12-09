# Hệ thống thị giác và tương tác

### Khung trang

Ở 1440 × 900, dùng sidebar navy rộng khoảng 224 px, top bar 56–64 px và vùng nội dung có lề 24–32 px. Wordmark đặt ở đầu sidebar, nhóm dự án và thiết kế ở giữa, thiết lập ở cuối. Mục đang chọn có nền xanh, nhãn và trạng thái truy cập được qua trình đọc màn hình. Top bar chứa breadcrumb hoặc tiêu đề, tìm kiếm khi có nguồn dữ liệu, trợ giúp và tài khoản. Một tiêu đề H1, mô tả ngắn khi cần, một hành động chính theo màn hình. Cụm tab thuộc về vùng nội dung.

Ở 1024 px giữ sidebar thu gọn khi đủ chỗ cho form. Khi hai panel không còn vừa, inspector chuyển xuống dưới hoặc thành panel mở theo yêu cầu. Ở 390 và 320 px, điều hướng dùng drawer có tên, lề 16 px, card một cột, bảng chuyển sang danh sách có nhãn. Canvas và bảng dữ liệu lớn có vùng cuộn riêng. Đóng drawer trả focus về nút mở. Tại zoom 200% vẫn thao tác được Save, Generate và đóng dialog.

### Brand, chữ và màu

| Thành phần | Quy ước đích |
| --- | --- |
| Logo | Dùng một bộ asset đã duyệt gồm wordmark ngang, app icon sáng/tối và biểu tượng đơn sắc. Wordmark ở Sign In và sidebar mở rộng, icon vuông ở rail thu gọn. Hình khối xanh có thể dùng trang trí ở trang chào, ẩn khỏi cây trợ năng. |
| Chữ | Inter khi có sẵn, sau đó dùng sans-serif hệ thống. Thang tham chiếu trong ảnh gồm H1 32/700, H2 24/700, H3 20/600, body 16/400, small 14/400, caption 12/400. Đối chiếu token hiện hành 36/28 cho display/heading khi review thị giác. Chọn một thang token dùng xuyên các màn. |
| Bề mặt và nhấn | Nền sáng lạnh, card trắng, chữ xanh đen, nút chính xanh cobalt. Dùng token hiện có cho nền #F5F7FB, surface #FFFFFF, chữ #162239, primary #3157A7, focus #3157A7. Vai trò màu của sidebar là navy đậm; xác định giá trị bằng token shell khi triển khai. |
| Feedback | Success #067647, warning #8F4B00 và error #B42318 là màu nội dung theo token nền sáng. Badge có nhãn và icon nếu cần. Với Dark/System, dùng token chủ đề tương ứng và đo lại tương phản. |
| Nhịp và độ nổi | Nhịp 4/8/12/16/24/32 px, khoảng trong card 16–24 px. Control bo 6–8 px, panel 12 px, viền nhẹ. Dùng shadow rõ hơn cho dialog/menu. Tách nhóm bằng khoảng cách trước khi thêm card. |
| Icon và minh họa | Dùng một họ icon nét nhất quán cho Home, Projects, Model, Graph, Code, Run, Settings, Users, Help. Icon thao tác có accessible name và tooltip khi mất nhãn. Ba minh họa trống lần lượt dành cho chưa có dữ liệu, tìm không thấy và chưa có lần sinh. |

Nguồn token và spec giao diện theo phiên bản. [Tokens Studio](../../../src/BusinessForge.Studio/src/shared/design-system/tokens.css) · [Theme contract](../BF-THEME-01/README.md)

### Component và trạng thái

| Component | Hành vi kiểm được |
| --- | --- |
| Button | Primary cho hành động chính, secondary/outline cho hành động phụ, ghost/icon cho công cụ, danger cho thao tác có hậu quả. Có default, hover, focus-visible, pressed, busy và disabled. Khi đang gửi, giữ kích thước và chặn gửi trùng. |
| Form | Label luôn hiện. Input có mô tả hoặc lỗi gắn đúng field, dữ liệu bắt buộc có dấu hiệu bằng chữ. Select dùng tập lựa chọn hợp lệ. Checkbox cho nhiều lựa chọn, radio cho một lựa chọn, switch cho biến boolean có hiệu lực rõ ràng. |
| Search và tabs | Search có tên xác định phạm vi, nút xóa và số kết quả. Tab hiện hành có đường nhấn và trạng thái selected. Arrow keys đổi tab theo mẫu tablist, focus-visible khác với selected. |
| Table, card và badge | Caption hoặc tiêu đề nêu phạm vi. Header dùng nhãn cột, row action có tên kèm đối tượng. Badge đọc được bằng chữ kể cả khi mất màu. Hover không là cách duy nhất để thấy hành động. |
| Loading, empty, success, error | Giữ header khi loading. Database trống gợi ý hành động được phép; không có kết quả tìm kiếm gợi ý xóa bộ lọc; chưa có lần sinh dẫn tới revision đủ điều kiện. Lỗi có nguyên nhân ở mức người dùng và retry phù hợp. Chỉ báo thành công sau khi nhận phản hồi. |
| Dialog và cảnh báo | Dialog có tiêu đề, mô tả hậu quả, focus ban đầu hợp lý, Escape/hủy và focus return. Khi rời draft chưa lưu, giữ lựa chọn “Tiếp tục chỉnh sửa”. Thông báo lỗi đăng nhập ở ngay form, tránh lộ token hoặc chi tiết máy chủ. |

Chữ thường đạt tương phản 4.5:1, chữ lớn và biên điều khiển quan trọng đạt 3:1. Mục tiêu chạm 44 px. Tôn trọng reduced motion, hỗ trợ bàn phím cho tất cả luồng chính. Biểu đồ có danh sách/bảng tương đương. VI/EN đổi nhãn, định dạng số và thời gian theo locale, giữ nguyên tên nghiệp vụ và nội dung người dùng nhập. [Spec tùy chọn Studio](../BF-STUDIO-PREFS-01/README.md)
