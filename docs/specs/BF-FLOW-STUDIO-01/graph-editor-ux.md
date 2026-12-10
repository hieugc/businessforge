# Graph: xem tĩnh trước, chỉnh trong editor riêng

Phạm vi: bước Đối chiếu mô hình trong [panel tiến trình Project](../BF-STUDIO-UI-01/project-process-panel.md). Hành vi đích, chưa nghiệm thu. Ảnh review cho thấy thanh +If/+While hiện ngay ở tab ERD, zoom ở cả hai tầng, Inspector trống và thông tin kỹ thuật chiếm chỗ của sơ đồ. Tiêu điểm cần đổi từ công cụ sang mô hình của người dùng.

## Hai chế độ

| Vùng | Xem mặc định | Chỉnh sửa |
| --- | --- | --- |
| Tiêu đề | Tên sơ đồ, Project, Bản nháp/Revision, nút **Chỉnh sửa Flow** nếu được phép | Modal rộng, nút **Toàn màn hình / Thu nhỏ**, **Áp dụng vào bản nháp**, **Đóng** |
| Canvas | Sơ đồ chỉ đọc; cho pan/zoom/fit nhưng không kéo node, nối cạnh, xóa hoặc thay đổi data | Một thanh công cụ zoom/fit, undo/redo; minimap thu gọn và không che node, có thể bật khi cần |
| Hai bên | Không hiện palette, Inspector và nút debug; chú giải gọn xuất hiện khi có nhiều kiểu cạnh | Trái: kho khối có tìm kiếm. Phải: thuộc tính theo khối/cạnh được chọn; mặc định đóng nếu chưa chọn |
| Chi tiết | Đưa SHA, nguồn, impact và diagnostics vào **Chi tiết kỹ thuật**. Chỉ hiện cảnh báo trên canvas khi nó ảnh hưởng đến sơ đồ đang xem | Lỗi gắn đúng khối hoặc cổng; có danh sách lỗi mở đến đúng vị trí. Validate/Simulate chỉ bật khi backend hỗ trợ |

ERD đọc từ entity và quan hệ, không hiển thị khối Start/If hoặc sửa Flow trong tab ERD. Chỉnh quan hệ chuyển về Entity Designer. Business Graph và Sequence giữ vai trò phép chiếu chỉ đọc; không chuyển chúng thành runtime Flow. Nếu chưa có Flow, hiện trạng thái trống và hành động **Tạo Flow** cho người có quyền, không dựng node Start giả trong ERD.

## Editor: palette và biểu thức

- Xếp nhóm **Bắt đầu/Kết thúc**, **Rẽ nhánh** (If/Else, Switch), **Vòng lặp** (While, Do While) và **Hành động/dữ liệu** (chỉ callable và bindings được khai báo trong Project). Khối chưa được compiler/runtime hỗ trợ có nhãn lý do và không được kéo vào phiên bản chạy thật.
- Thao tác kéo chỉ là một đường vào. Cho bấm để thêm, chọn cổng nguồn → đích bằng bàn phím, đặt nhãn nhánh Đúng/Sai rõ ràng ngay trên cổng; không dùng một dropdown “Nhánh nối” chung để đoán cạnh. Chặn cổng sai hướng hoặc sai kiểu với lý do cụ thể. Chọn cạnh để sửa/xóa cạnh.
- Với If/While/Do While, Inspector có **Toán hạng trái → Toán tử → Toán hạng phải**. Mỗi toán hạng chọn trường, biến, đầu ra tương thích hoặc giá trị nhập tay có kiểu; riêng NOT chỉ có một toán hạng. Ví dụ: `Tổng tiền (số) > 10.000.000 (số)`. Nhóm đề xuất: so sánh `=`, `≠`, `>`, `≥`, `<`, `≤`; logic AND/OR/NOT; số học cộng/trừ/nhân/chia khi schema cho phép. Ánh xạ và phiên bản theo [hợp đồng toán tử](operators-and-loops.md), không thêm cú pháp script tùy ý hay toán tử frontend không có backend.
- While kiểm điều kiện trước; Do While chạy thân trước. Các nhánh thân/thoát có nhãn riêng. Chỉ biểu diễn vòng lặp có cấu trúc; giới hạn lượt chạy và ngữ nghĩa lỗi theo hợp đồng.

## Lưu, đóng và phân quyền

Mở editor không đổi Project hoặc revision. Preview và editor dùng chung biểu diễn typed hiện có, nhưng thay đổi trong modal là bản nháp chỉnh sửa riêng cho đến khi áp dụng. Phân biệt **Áp dụng vào bản nháp** với **Lưu revision**; không tạo generation job từ modal. Đóng khi có thay đổi phải cho giữ editor hoặc bỏ thay đổi; Escape giữ quy tắc đó. Trả focus về nút mở; nút Toàn màn hình có thể dùng bố cục chiếm viewport nếu browser Fullscreen API không khả dụng. Viewer không có thao tác ghi. Không thêm renderer hoặc thư viện graph thứ hai; kiểm tra lại hỗ trợ của FlowCanvas và compiler trước khi bật tính năng.

## Kiểm thử Playwright

| ID | Thao tác và bằng chứng |
| --- | --- |
| GE-01 | Mở ERD và preview Flow: không có palette, Inspector hay handle chỉnh sửa. Kéo thử không thay đổi draft. ERD không hiện Start/If. |
| GE-02 | Editor mở dialog → fullscreen → thu nhỏ → đóng. Tab không thoát dialog, Escape trả focus; màn hẹp vẫn có cách mở palette và Inspector. |
| GE-03 | Thêm If bằng click và nối bằng phím. Chọn hai toán hạng số với phép lớn hơn; assert AST gửi qua API thật và hai nhánh đúng với dữ liệu hai phía ngưỡng. Ca UI fixture ghi riêng, không tính thay API thật. |
| GE-04 | Thử cổng sai kiểu, toán tử không hỗ trợ và vòng lặp sai cấu trúc. Có lỗi tại node/cổng và chặn áp dụng bản nháp không hợp lệ. |
| GE-05 | Sửa rồi đóng không áp dụng → preview không đổi. Áp dụng và lưu → revision mới thuộc đúng Project. Viewer không sửa được. |
| GE-06 | While với điều kiện sai từ đầu chạy 0 lượt; Do While chạy 1 lượt; giới hạn dừng cho kết quả rõ. Chỉ nghiệm thu khi backend hỗ trợ phiên bản đó. |

Tham khảo [bố cục và panel theo ngữ cảnh của draw.io](https://www.drawio.com/docs/manual/editor/) và [canvas cùng cổng dữ liệu của Langflow](https://docs.langflow.org/concepts-overview). Tham khảo cách thao tác, không sao chép giao diện hay runtime.
