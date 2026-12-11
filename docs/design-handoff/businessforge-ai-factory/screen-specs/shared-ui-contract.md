# Chuẩn UI dùng chung (DRAFT)

Concepts quyết định hình thức; source và hợp đồng API quyết định chức năng/quyền.
Ảnh runtime chỉ đối chiếu hành vi. Không sao chép số liệu, logo khác biến thể,
route hoặc nút không có contract từ hình minh họa.

- Desktop 1440×900: rail x0/w224; topbar x224/y0/h64; main x256/w1152; right gutter 32.
  Tablet 1024×768, mobile 390×844, reflow tới 320px và zoom 200%. Mobile gutter 16.
  Dùng auto layout; tọa độ y trong mỗi spec là mốc, nội dung trước được đẩy dòng
  sau xuống. Viewport không phải chiều cao full-page. Nếu spec riêng AW-04 khác,
  áp dụng spec Chi tiết Task.
- Token gốc: [tokens Studio](../../../../src/BusinessForge.Studio/src/shared/design-system/tokens.css).
  Font Inter/system sans, monospace cho hash/path; H1 28/700, title 20/600, body
  16/400, small 14/400, caption 12/400. Light bg #F5F7FB, surface #FFFFFF, text
  #162239, primary #3157A7; Dark bg #0B1120, surface #131C31, text #F1F5F9,
  primary #3662E3; sidebar #102744. Semantics warning/error/success từ theme.
  Nhịp 4/8/12/16/20/24/32; panel pad 20 desktop/16 mobile, radius 12; control
  radius 6–8. Concept Violet là tham chiếu, màu mới cần mapping và review.
- Copy VI/EN trong spec là đích thiết kế. Không dịch stable ID hay dữ liệu người
  dùng. Dùng primitive hiện có; app sinh không import Studio internals.
- Loading không thành empty; no-results khác empty; 403 không lộ scope khác;
  error giữ input và retry an toàn; conflict giữ draft và nhận diện base/head;
  success phải có receipt thật. Trạng thái có chữ/icon, không chỉ dựa màu.
- Kiểm focus theo thứ tự DOM, Tab, Escape/focus return, reduced motion, contrast,
  44px cho vùng chạm chính; canvas/biểu đồ có đường thao tác/đọc thay thế.
- Prototype chỉ dùng fixture có nhãn. API thiếu hoặc đề xuất: không giả hành
  động đã chạy. Không dùng ảnh làm UI. Mỗi frame phải có spec hash, reviewed
  frame ID/export SHA-256 trước BUILD. Visual và Playwright/API/role là hai loại
  bằng chứng. Mọi AC ở đây là NOT RUN, test cũ ghi làm điểm nối không phải PASS.
