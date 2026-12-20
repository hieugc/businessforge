# BF-GENERATED-APP-DESIGNER-01 · Generated Application UI Designer (`ST-14`, `AP-01`–`AP-08`)

**DRAFT.** Mở rộng đặc tả thiết kế ứng dụng sinh ra cho BusinessForge Studio (`ST-14` App Designer Hub và `AP-01`–`AP-08`), bám chặt trên **Business IR** và **ModelGen templates** hiện có (`ResourceScreens.tsx`, `QueryShell.tsx`, `CreateForm.tsx`, `EditForm.tsx`, `PermissionActions.tsx`, `extensionRegistry.ts`, `tokens.css`), **không tạo compiler hay schema thứ hai**.

- [Task contract](task-contract.md)
- [Reuse decision](reuse-decision.md)
- [Architecture and ownership](architecture-spec.md)
- [Interfaces and call graph](interface-contract.md)
- [Backend and API matrix](backend-spec.md)
- [Frontend and UX states](frontend-spec.md)
- [Tests and acceptance](test-spec.md)
- [OpenPencil integration spike](openpencil-integration-spike.md)

## Phạm vi bổ sung đã chốt với owner

Studio dựng sẵn bản nháp toàn bộ ứng dụng từ Business Definition đã có. Bản nháp bao gồm trang, điều hướng, section, component, binding và các hành động có hợp đồng nghiệp vụ. Studio điền sẵn các đề xuất có đủ dữ liệu nguồn. Designer kiểm tra, sắp xếp và chốt trước khi sinh ZIP.

Canvas dùng thư viện component kéo thả. Mỗi section có lưới tùy chỉnh 2, 3, 4, 5 cột hoặc hơn. Mỗi trang dùng chung một cây component, nội dung và binding cho mọi frame. Desktop, tablet và mobile lưu riêng các cấu hình trình bày như số cột, vị trí và số cột mà component chiếm.

Support là chuẩn giao diện Studio. Ưu tiên lấy component từ shadcn/ui và đối chiếu các nguồn còn lại đã chọn theo nhu cầu. Tiếp nhận component phù hợp vào `shared/ui` sau khi kiểm tra khả năng tái sử dụng, phụ thuộc và giấy phép tại revision được pin. Generator đóng gói bản đã pin của các component dùng được trong app độc lập. Màn sinh ra dùng hợp đồng API và quyền của chính ứng dụng. Mỗi capability CRUD tiếp tục lấy từ Business Definition và hợp đồng đã biên dịch.

Khi Business Definition đổi, Studio tự cập nhật bản nháp theo ID ổn định và bảo toàn bố cục đã chỉnh. Binding trỏ tới field, API hoặc hành động đã bị xóa giữ nguyên component, hiện lỗi tại chỗ và trỏ về đúng bước nguồn để sửa. Designer có thể sửa nguồn, đổi binding hoặc gỡ component. Backend kiểm tra toàn bộ binding trên revision đích trước khi cho release.

Designer được mở Preview ngay từ bản nháp, kể cả khi còn lỗi binding. Cả nhóm dùng chung một sandbox cho từng snapshot được ghim. Các component hợp lệ có thể thử đọc, tạo, sửa, xóa và workflow qua API và quyền thực. Lỗi binding giữ vị trí trên canvas và chặn riêng thao tác tương ứng trong Preview. [Ranh giới sandbox](backend-spec.md#preview-bản-nháp-và-sandbox-chung) · [Ca nghiệm thu bổ sung](test-spec.md#nghiệm-thu-phạm-vi-bổ-sung)

Các quyết định trên xác định phạm vi sản phẩm bổ sung. Runtime Preview chia sẻ, hợp đồng sinh component và kiểm binding lúc release còn cần review kỹ thuật và nghiệm thu. Kết quả của các unit trước áp dụng cho phạm vi đã chạy.

## Phân chia unit kiểm chứng
- **Unit C1 (`ST-14` Hub & `AP-01`/`AP-02` Page/Layout)**: Mở rộng Business IR (`uiPresentation` metadata gắn vào `BusinessDefinition` hiện có, lưu qua `POST /api/projects/{projectId}/revisions`) cho cấu hình Page/Nav/Layout; Studio `AppDesignerHub` + `PageBuilder` + `LayoutPreview` đọc từ `planGeneratedAppScreens` (`generated-app-designer.ts`).
- **Unit C2 (`AP-03`/`AP-04`/`AP-05` Form, Table & Dashboard)**: Cho phép chỉnh thứ tự field form, cột/filter bảng (`resource-screen-model.ts`), và widget/report KPI gắn với declared query operations trong Business IR; ModelGen emitter đọc trực tiếp từ IR.
- **Unit C3 (`AP-06`/`AP-07`/`AP-08` Theme, API Binding & Permission Slots)**: Cho phép chỉnh token theme cho generated app (`ModelGen/templates/frontend/tokens.css` — tách biệt với Studio theme), kiểm soát binding operation (`ApiValidationDesigner`), và khai báo custom extension slots (`extensionRegistry.ts`) bảo toàn qua regeneration.
