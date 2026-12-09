# Reuse Decision — BF-STUDIO-UI-01

Decision: EXTEND

## Search evidence

Điểm mount Studio dùng React/Vite, CSS và token chung. Sign In, Project Catalog, Workbench, Entity Designer và Generation Explorer đã có owner. [Design system](../../architecture/ui/03-design-system.md) · [Spec Sign In/Projects](../UIX-04/README.md)

## Decision rationale

Dùng tab và feature owner hiện hành, mở rộng bằng layout và trạng thái đã mô tả. Dùng token ngữ nghĩa để nhiều màn cùng thay đổi theo theme. Bộ hình tham chiếu không đòi hỏi cài thêm UI kit hay router.

## If creating a reusable tool/template

Bộ đặc tả không thêm template hoặc dependency. App sinh nhận phiên bản token qua generator và kiểm tra quyền sở hữu khi tái sinh. [Thiết kế app sinh](../../architecture/ui/06-generated-app-ui.md)
