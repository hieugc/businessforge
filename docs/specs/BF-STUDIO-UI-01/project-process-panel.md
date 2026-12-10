# Panel tiến trình theo Project

Quyết định phạm vi: Business Workbench, Entity Designer, Graph/ERD và Generation Explorer là các phần của một Project, không phải bốn mục điều hướng cấp workspace. Tài liệu này thay phần bố cục sidebar cũ trong [danh mục màn hình](screens.md). Chưa xác nhận triển khai hay nghiệm thu.

## Điều hướng và bố cục

- Sidebar cấp workspace giữ **Dự án / Projects** là điểm vào duy nhất cho nhóm này. Ẩn bốn mục riêng trên mọi kích thước màn hình; giữ các mục độc lập của workspace như Tổng quan, Templates, Factory Inventory và Hướng dẫn. Thao tác nhanh cũng vào đúng Project hoặc mở danh sách Project nếu chưa chọn.
- Sau khi chọn Project, hiển thị tiêu đề **Project: <tên>**, liên kết quay lại danh sách, trạng thái lưu và revision đang xem. Một panel nằm bên dưới tiêu đề gồm thanh tiến trình và vùng nội dung; không mở thêm sidebar workspace.
- Dùng ba bước có thể quay lại: **1. Thiết kế** (Business Workbench chứa Entity Designer, quy tắc, API và quyền), **2. Đối chiếu mô hình** (Graph/ERD), **3. Sinh & tải** (Generation Explorer). ERD là bước xem lại, không phải điều kiện bắt buộc phải bấm qua. Không dùng phần trăm tiến độ giả.
- Trên màn hình hẹp giữ tên Project và bước hiện tại; cho chuyển bước bằng bàn phím, có focus rõ và thông báo trạng thái bằng chữ, không dựa vào màu. Dùng token và component có sẵn, hỗ trợ VI/EN và Sáng/Tối/Hệ thống.

## Ranh giới dữ liệu và hành vi

- App shell điều phối điều hướng; Project Workbench sở hữu ngữ cảnh `workspaceId + projectId`, lựa chọn bước và trạng thái bản nháp. Không thêm đường gọi API chỉ để tổ chức lại navigation.
- ERD ghi rõ đang xem **Bản nháp** hay **Revision đã lưu**. Khi đổi Project, bỏ lựa chọn không thuộc Project mới; không để phản hồi cũ, job hay artifact Project A xuất hiện trong Project B. Nếu có bản nháp chưa lưu, dùng guard hiện có trước khi rời Project.
- Bước **Sinh & tải** vẫn cho xem job đã có của Project khi người dùng có quyền. CTA sinh bản mới yêu cầu revision hợp lệ đã lưu; không âm thầm gửi revision cũ khi bản đang sửa chưa lưu. Khi đặt job, hiển thị revision/digest đã ghim và kiểm kết quả thuộc đúng Project. Ràng buộc quyền vẫn do API thực thi.
- Tách rõ **Xuất định nghĩa JSON** và **Tải ứng dụng ZIP**. Job hoàn tất với `manifest.json` không được hiển thị như đã có ZIP. Nếu API hiện chưa có khả năng lọc/phạm vi phù hợp, ghi rõ thiếu gì; không mở rộng quyền hay dùng mock để lấp khoảng trống.

## Nghiệm thu Playwright

| ID | Thao tác | Kết quả phải thấy |
| --- | --- | --- |
| PP-01 | Mở sidebar desktop và hẹp, vào Projects, mở một Project | Không có bốn mục riêng; một panel có tiêu đề Project và các bước. |
| PP-02 | Tạo hai entity có quan hệ, sang ERD rồi quay lại | Không đổi Project; ERD đúng quan hệ, ghi rõ draft/revision; quay lại không mất bản nháp. |
| PP-03 | Thử sinh khi chưa lưu, sau đó lưu revision hợp lệ và sinh | Không gửi job từ revision cũ; job mới ghim đúng Project/revision. |
| PP-04 | Chuyển A → B lúc A đang tải jobs; thử truy cập artifact ngoài phạm vi | Không lẫn job hoặc artifact; quyền kiểm qua API, không chỉ ẩn nút. |
| PP-05 | Một Project trống → thiết kế → ERD → lưu → sinh → tải | Chạy trên API thật; phân biệt JSON và ZIP. Nếu có ZIP, kiểm checksum khi contract cung cấp; nghiệm thu app giải nén theo [clean-room](../BF-CLEANROOM-ACCEPTANCE-01/README.md). |

Các ca trên chưa chạy cho thay đổi panel. Sửa UI theo phạm vi đã được pipeline xác nhận; không ghi PASS chỉ vì có file test.
