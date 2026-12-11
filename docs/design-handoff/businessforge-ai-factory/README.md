# BusinessForge AI Factory · UI handoff for Antigravity

[Nguồn chuẩn và quy trình đưa spec vào Pencil](pencil-source-of-truth.md).

[Bộ 43 đặc tả UI nháp và phụ lục](screen-specs/README.md).

[Ma trận đủ/thiếu spec theo từng ID](screen-spec-coverage.md).

[Đối chiếu 34 nhóm business](../../specs/BF-APPLICATION-FACTORY-01/business-spec-coverage.md) · [CRM Lead List dành cho Pencil](crm-lead-list-pencil-spec.md) · [Review EGM](../../guides/businessforge-egm-spec-review.md).

## Nguồn hình và thứ tự ưu tiên

1. `concepts/` là chuẩn cho ngôn ngữ thị giác và vùng bố cục được chỉ định trong spec từng màn. Ảnh không quy định API, số liệu hay tính năng.
2. Source và spec nghiệp vụ hiện tại quyết định route, dữ liệu, hành vi và quyền. `runtime-reference/` chỉ dùng đối chiếu hành vi đã chạy, không chọn phong cách.
3. Với Chi tiết Task, dùng [spec riêng theo màn](task-detail-screen-spec.md); không giao BUILD khi Pencil vẫn là bản nháp.

## Lát cắt đầu tiên

Agent Workbench → Implementation Factory → panel Chi tiết Task. Không thêm mục sidebar hay route Runs chỉ vì mockup có. Ưu tiên cho người dùng đọc nhanh trạng thái task, agent phụ trách, bước cuối thành công, blocker và bước kế tiếp nếu có. Hiển thị bằng chứng chỉ khi gắn được với đúng task/candidate. Không trộn Implementation Task, Agent Record và Generation Job/Artifact thành một record tưởng tượng. Đọc code/API thật; thiếu ghép dữ liệu thì ghi “Chưa liên kết”, thiếu evidence thì ghi “Chưa có bằng chứng”.

Desktop 1440×900: tái dùng shell Studio, phân cấp header/status và phần chi tiết thay vì sao chép mọi card. Mobile 390×844: một cột, tóm tắt trước lịch sử, không tràn ngang. Theme sáng/tối theo token hiện có, màu không là tín hiệu duy nhất, focus và thao tác bàn phím rõ ràng. Không dùng cả screenshot làm UI; dùng component React và icon hiện có. Không thêm nút retry/deploy khi không có contract. Không gửi source/private data sang Stitch.

## Prompt cho Antigravity

Đọc README này và mở ảnh trong concepts/ và runtime-reference/. Kiểm git status và code Workbench/API hiện tại trước khi sửa. Dùng businessforge-spec chốt đúng một panel, mapping nguồn từng trường và AC; dùng businessforge-build tái sử dụng shell, tokens và React components, nối API thật. Kiểm desktop 1440×900, mobile 390×844, loading/empty/error, keyboard và Viewer không thấy thao tác sửa. Trả ảnh app đang chạy, test và file đã sửa. Giữ nguyên thay đổi của người khác. Không commit/push/publish nếu chưa được yêu cầu.

## Concept series hoàn tất và cách dùng

Bộ GenImage gốc gồm 8 ảnh, từ factory-01 đến factory-08. Ảnh factory-04-dashboard và factory-06-showcase dùng để tham khảo layout toàn Studio. Ảnh factory-07-ui-kit và factory-08-ui-board là bảng tham chiếu component và ngôn ngữ thị giác, không phải các asset đã tách riêng. Ảnh factory-03-asset-board là tham chiếu cho phong cách minh họa/brand. Giữ hướng Dark Navy + Electric Blue + Violet cho concept; nếu code hiện tại dùng token khác, ghi mapping hoặc đề xuất thay đổi riêng, không đổi toàn bộ theme vì một ảnh.

Khi triển khai, các nút, bảng, badge, inputs, chart, DAG và timeline phải là component React thật; dùng icon vector hiện có. Chỉ dùng ảnh riêng cho nhận diện đã duyệt hoặc minh họa trống, không dùng toàn bộ screenshot làm giao diện. Ưu tiên sinh lẻ 3 minh họa: chưa có task, chưa có bằng chứng, và đang bị chặn. Mỗi asset một file, nền trong suốt, không chứa chữ hoặc thành phần giao diện.
