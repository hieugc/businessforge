# Interface and Function Contract — BF-STUDIO-UI-01

## Boundary declaration

Session client sở hữu login, danh tính hiện hành và lỗi HTTP. Project catalog sở hữu query/filter. Workbench sở hữu revision và bản nháp. Explorer sở hữu job, attempt, artifact đang chọn.

## Method inventory

Các lời gọi đã có gồm `login`, `listProjects`, `createProject` và `ProjectRevisionGateway.load/commit/enqueue`. Đọc job và artifact qua gateway của Explorer. Dashboard dùng tập dữ liệu đã được cấp quyền. KPI tổng workspace chưa có hợp đồng trong bộ này. [Điểm nối Studio](../../architecture/ui/05-studio-screen-specifications.md)

## Function call graph

Chọn project → load → edit draft → validate → commit với base revision và digest → enqueue → theo dõi job → tải artifact. Request đọc mang tín hiệu hủy. Kết quả thuộc session/project/attempt cũ bị bỏ.

## Dependency rules

UI lấy role, capability và workspace từ phiên đã xác nhận. Các URL nghiệp vụ của app sinh lấy từ hợp đồng đã xuất. Chỉ chấp nhận dữ liệu lỗi đã lọc trước khi hiển thị.

## Compile and contract checks

Kiểm response login và `/me`, tạo dự án trùng slug, save revision stale, tải artifact sai workspace và capability vắng. Ràng buộc theo schema/DTO hiện có. [Spec lỗi API](../BF-API-RESPONSE-01/README.md)
