# Hợp đồng dùng chung · BusinessForge

Các hồ sơ task dùng trang này để tra nguồn hợp đồng. Control API sở hữu identity, phạm vi workspace và vòng đời job. ModelGen biên dịch manifest thành IR và sinh model. Ứng dụng sinh ra có API, persistence và giao diện riêng. [Kiến trúc và ranh giới hệ thống](../01-architecture.md#platform-separation)

## Nguồn hợp đồng hiện hành

| Phạm vi | Nguồn tham chiếu |
|---|---|
| Manifest, entity, field, quan hệ và kiểu tùy chỉnh | [Hướng dẫn schema](../02-business-schema.md) · [JSON Schema v1](../../business/schema/project-manifest-v1.schema.json) |
| Typed Business IR, stable ID và revision diff | [Trình biên dịch IR](../../src/BusinessForge.ModelGen/IR/BusinessIrCompiler.cs) · [B-08](tasks/B-08.md) |
| Project settings và dữ liệu job | [Hợp đồng project](../../src/BusinessForge.Application/Features/Projects/ProjectContracts.cs) · [GenerationJob](../../src/BusinessForge.ControlApi/Persistence/Models/GenerationJob.cs) |
| Xác thực và phân quyền | [Đặc tả xác thực và quyền workspace](../../specs/001-workspace-authentication-permissions/) · [Chính sách bảo mật](../09-security-and-operations.md) |
| Công cụ, phiên bản và giấy phép | [Danh mục dependency](../11-resources.md) · [Quy tắc sinh mã](../13-dependency-first-code-generation.md) |
| Trạng thái và tiêu chí nghiệm thu task | [Task registry](../../tasks/README.md) · [Quy tắc nghiệm thu](../../tasks/ACCEPTANCE.md) |

## Quy ước đề xuất cho các hợp đồng mới

- Giữ stable ID xuyên revision. Source reference lưu repository hoặc project, commit SHA, đường dẫn tương đối và span. Với index mới, dòng và cột bắt đầu từ 1, điểm cuối nằm ngoài span.
- Dùng PascalCase trong C# và camelCase cho DTO JSON. Giữ Guid dạng chuỗi chuẩn, thời gian UTC dạng ISO 8601 và phân biệt giá trị nullable với giá trị mặc định. Tính SHA-256 trên biểu diễn UTF-8 chuẩn hóa. Giữ thứ tự của các danh sách có ý nghĩa nghiệp vụ.
- Dùng trường optional cho thay đổi tương thích với v1. Khi thay đổi cần dữ liệu mới để hiểu đúng, tăng phiên bản schema và chuẩn bị adapter đọc v1 cùng fixture migration. Giữ stable ID khi đổi tên.
- Xác định workspace từ principal và kiểm quyền trước khi thực thi. Với API mới, chọn mã lỗi theo hợp đồng của task. Khi sửa endpoint hiện có, đối chiếu hành vi thực tế và đặc tả trước khi đổi mã lỗi. [Xác thực và quyền](tasks/F-04.md) · [Metadata và job](tasks/F-05.md)
- Truyền `CancellationToken` từ caller. Giới hạn transaction trong cùng ranh giới dữ liệu và gọi HTTP bên ngoài transaction. Khi thiết kế thao tác có thể retry, ghi rõ phạm vi idempotency, fingerprint và cách xử lý kết quả chưa xác định. Giữ bản nháp để người dùng so sánh khi xảy ra conflict.

## Hệ thống giao diện

- Dùng kiểu chữ, màu, khoảng cách và layout đã có trong Studio. [Stylesheet Studio](../../src/BusinessForge.Studio/src/app/style.css)
- Xử lý các trạng thái loading, empty, error, forbidden và success tại vùng thao tác. Giữ dữ liệu nháp khi có `409`. Cho phép retry khi thao tác hỗ trợ lặp lại.
- Dùng button, form, label và bảng có ngữ nghĩa để hỗ trợ bàn phím và focus. Khi đổi workspace, bỏ cache theo workspace và hủy request cũ.

## Ba fixture xuyên suốt

| Domain | Manifest | Kịch bản đề xuất để nghiệm thu factory |
|---|---|---|
| CRM | [CRM](../../business/projects/crm.json) | AssignLead kiểm quyền, xác thực owner qua fixture HRM, commit và gửi thông báo qua outbox. |
| Inventory | [Inventory](../../business/projects/inventory.json) | Kiểm tra SKU duy nhất, precision của giá và rule số lượng khi được khai báo. |
| HRM | [HRM](../../business/projects/hrm.json) | Kiểm tra quyền chuyển trạng thái đơn nghỉ theo role và các ví dụ nghiệp vụ. |

Bổ sung rule, handler hoặc policy vào manifest và acceptance examples trước khi sinh test cho kịch bản mới. Kiểm tra từ dữ liệu khai báo để cùng bộ sinh áp dụng được cho mỗi project.
