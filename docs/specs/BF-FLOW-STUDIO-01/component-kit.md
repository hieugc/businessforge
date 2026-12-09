# Kho component và hợp đồng frontend ↔ backend

## Hiện có và còn thiếu

Starter đã có đường sinh **React/Vite và .NET**. `FrontendGeneration.EmitFrontend` phát resource metadata, OpenAPI và client, dùng template QueryShell, CreateForm/EditForm theo operation; app chạy không cần Studio. Không phải mọi backend profile hoặc manifest export có frontend. Các slot tùy chỉnh đang có được mô tả ở [FE-05](../../contracts/frontend-studio.md#fe-05). **Chưa có** catalog component được ghim phiên bản để người dùng chọn, preview và ghép vào sản phẩm theo typed contract; phần dưới là mục tiêu.

## D09 · Hai bộ UI, một đường contract

```mermaid
flowchart LR
  S["Studio: chon shape va component"] --> D["Screen definition co kieu"]
  B["Business IR va operation grant"] --> C["OpenAPI contract va typed DTO"]
  D --> V{"Kiem binding"}
  C --> V
  K["UI Kit da pin version"] --> V
  V -->|khop| F["Sinh React / Vite"]
  C --> A["Sinh backend .NET"]
  F --> P["Goi starter full-stack"]
  A --> P
  V -->|thieu endpoint hoac sai props| X["Chan preflight; chi ro field"]
```

**Studio UI** dùng để tác giả ghép màn hình và xem preview. **Starter UI Kit** là bộ component được mang vào app được xuất, không import Studio lúc chạy, không dùng CDN/pull package ngầm. Có thể dùng chung semantic token nguồn chuẩn bằng snapshot versioned, không copy nguyên toàn bộ Studio.

## Catalog đề xuất và versioning

| Nhóm | Thành phần v1 | Ghép khi |
|---|---|---|
| Design tokens | contrast Light/Dark/System, semantic status, spacing/type/focus, locale keys | Có bản snapshot/kiểm contrast riêng trong app |
| Shell/navigation | app shell, sidebar/nav, header/screen heading, sign-in wrapper nếu profile hỗ trợ | Role/capability/profile có contract |
| Primitive | Button, FormField, Select, Checkbox, Dialog, Tabs, Panel, Icon | Mặc định an toàn và có keyboard/focus; icons có tên khi điều khiển |
| Feedback | Loading, Empty, Error, Forbidden, Validation summary; mã hỗ trợ | Do trạng thái typed API; không hiện raw exception |
| Data components | ResourceTable, DetailsPanel, EntityForm, Pagination nếu query hỗ trợ | Field DTO/operation khớp và được cấp quyền |
| Extensibility | Slot list/detail hiện có, asset pack cho phép; form/field slot sau review | Config/props có version, Custom vùng riêng, không sửa file generated |

Đề xuất `ComponentDescriptor {id,version,kind,propsSchema,requiredCapabilities,assetRefs}`, `ScreenDefinition {screenId,kind,featureId,componentId,componentVersion,bindings}`, `OperationBinding {operationId,requestMap,responseMap}`. UI catalog chỉ nhận component/asset từ phiên bản đã duyệt; asset local, có license/ownership và hash. Không thực thi plugin cài từ URL, không biến arbitrary HTML/JavaScript thành form. Palette asset logo/icon của Studio không mặc nhiên được export thành brand của app khách.

## Interaction và binding kỹ thuật

1. Trong bước **Mô hình và màn hình**, người dùng chọn preset “Danh sách”, “Chi tiết”, “Tạo”, “Sửa”; picker chỉ hiện component tương thích. Dropdown không có lựa chọn mơ hồ “Tất cả API”.
2. Chọn **resource/operation** từ manifest và profile hỗ trợ. Inspector hiển thị fields, quyền, route/verb, request/response schema và preview fixture. Cho đổi vị trí cột/field, order, template preset; không cho nhập chuỗi URL tùy ý.
3. **Danh sách:** binding GET + response collection + stable record id; query/filter/pagination chỉ bật khi contract có. **Chi tiết:** GET + id. **Form tạo/sửa:** command request shape, field validation, role, status 201/200 đúng contract; chỉ thêm Edit khi có mutation và conflict rules. Server kiểm quyền và validation độc lập với ẩn nút.
4. Validate binding theo đúng candidate: missing endpoint/component/version, field không khớp, props sai, không có auth ở endpoint cần auth → diagnostic chỉ đúng screen/slot, chặn full-stack. Không tự sinh API giả để có nút; preview fixture không được đánh dấu backend thật.
5. Gói full-stack nhúng đúng component pack, tokens/assets và lockfile version; file `frontend/src/generated/` tái sinh deterministic, `frontend/src/Custom/` giữ bytes theo contract được phép. App kiêm API cùng origin ở profile triển khai phù hợp hoặc dùng config explicit, không hard-code Studio base URL/cổng 5173.

Ví dụ không phụ thuộc domain: Project **Thư viện**, entity Book. Nếu có GET list thì chọn ResourceTable. Chỉ khi tạo operation create + DTO + quyền hợp lệ mới mở EntityForm Create. Nếu không có API Edit thì không hiện nút Edit. Toàn bộ là dữ liệu cấu hình và contract, không if theo tên project trong engine.

## CK-T01..06 · Điều kiện nghiệm thu

1. Hai project khác domain cùng khai báo một shape và component phải đi qua cùng đường sinh code; không đổi engine.
2. Generate cùng manifest/profile/kit version hai lần: inventory/hash giống nhau ngoài field được quy định; change kit version có dấu trong report.
3. Contract sai kiểu, API/permission thiếu, unsupported slot hoặc component version không có → fail preflight trước gói.
4. Test app thật từ ZIP: list GET, form POST hợp lệ và invalid, Viewer bị server chặn; không import Studio/node_modules của repo gốc.
5. Regenerate với file Custom cũ giữ nội dung và kiểm render; slot không còn hợp lệ phải báo rõ thay vì âm thầm ghi đè.
6. Smoke Light/Dark/System, VI/EN key fallback, keyboard, empty/error/loading; dùng spec tương phản Studio BF-UI-CONTRAST-01 làm phương pháp tham chiếu, **không tái dùng kết quả Studio làm bằng chứng app xuất**.

Các ca CK chưa chạy. Kho component v1 cần review/change scope riêng trước khi cài package hoặc viết UI runtime.
