# BF-STUDIO-UI-01 · Đặc tả giao diện BusinessForge Studio

**DRAFT · 10/12/2026.** Bộ này mô tả giao diện đích để thiết kế, triển khai theo từng phần và nghiệm thu. Bắt đầu với [catalog màn hình](screens.md) và [hệ thống thị giác](visual-system.md). Cột “cơ sở” trong catalog phân biệt giao diện đã có điểm nối với giao diện cần hợp đồng mới.

**Bản cập nhật 14/12/2026.** [Support UI adoption](support-adoption.md) là spec chính cho lần migration này. Dùng [mapping 48 surfaces](support-adoption-mapping.md) để tìm ảnh Support, điểm vào production và tiêu chí nghiệm thu. Các showcase và catalog bên dưới ghi lại thiết kế trước khi chốt Support làm nguồn giao diện.

| Người đọc | Tài liệu |
| --- | --- |
| Product và thiết kế | [Hành trình và phạm vi](task-contract.md) · [Danh mục màn hình](screens.md) · [Bố cục, token, component](visual-system.md) |
| Frontend | [Hành vi tương tác](frontend-spec.md) · [Panel tiến trình theo Project](project-process-panel.md) · [Interface và chủ sở hữu state](interface-contract.md) · [Quyết định tái sử dụng](reuse-decision.md) |
| Backend và kiến trúc | [Nguồn dữ liệu và quyền](backend-spec.md) · [Ranh giới 5 tầng](architecture-spec.md) |
| QA và nghiệm thu | [Kịch bản độc lập](test-spec.md) · [Hợp đồng sinh ứng dụng từ database](../factory-acceptance.md) |

### Ba bảng thiết kế gốc

| Bảng | Chi tiết dùng để thiết kế |
| --- | --- |
| [Showcase 1 · Brand và Studio](references/showcase-1.png) | Wordmark, biến thể icon, ba loại ảnh trống, form đăng nhập, shell, Workbench, thanh thuộc tính và sơ đồ ERD. |
| [Showcase 2 · Design system](references/showcase-2.png) | Dashboard tiếng Việt, bốn thẻ số liệu, hai cột gần đây/thao tác nhanh, cây mô hình và Entity Designer hai panel. |
| [Showcase 3 · UI showcase](references/showcase-3.png) | Đăng nhập có lỗi, bộ lọc Projects, tổng quan tiến độ Workbench, badge, controls và nhóm icon nét. |

Các bảng thể hiện những biến thể của cùng một sản phẩm. Dùng “Tổng quan / Overview” làm tên đích chung cho Dashboard. Tên mẫu, số đếm và tỷ lệ trong ảnh là dữ liệu minh họa. Chọn wordmark đã duyệt trước khi xuất asset sản phẩm. Chỉ dẫn nghiệp vụ, quyền và dữ liệu lấy từ hợp đồng hệ thống.

[User Onboarding Tour theo tính năng](feature-onboarding-tours.md).
