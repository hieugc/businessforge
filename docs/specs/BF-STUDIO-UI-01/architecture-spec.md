# Architecture and Ownership Specification — BF-STUDIO-UI-01

## Placement and verification

UI trong BusinessForge.Studio sở hữu shell, giao diện theo feature và các tương tác cục bộ. API kiểm quyền và điều phối request. Application sở hữu ca sử dụng, Domain sở hữu quy tắc, Infrastructure triển khai persistence. Engine và ModelGen sở hữu việc sinh app.

## Actual project graph

Studio → session client → Control API → revision/job theo workspace → worker → artifact. App giải nén có frontend, API và database riêng. MCP phụ thuộc capability của host. [Luồng nền tảng](../../architecture/engine-blueprint.md)

## Dependency matrix

Feature UI có thể dùng contract và component shared. Shared không import màn hình. Designer nhận model và callback, Workbench sở hữu draft. Studio chỉ đọc dữ liệu nghiệp vụ qua gateway có scope.

## Ownership

Các màn và selector thuộc feature tương ứng. Token thuộc design system. Template và file generated do generator sở hữu. Spec này liên kết spec chi tiết của từng nhóm qua [catalog](screens.md).

## Impact graph

Đổi palette có thể ảnh hưởng focus, contrast, badge, ERD và ảnh chụp ở cả hai theme. Đổi project hoặc session ảnh hưởng toàn bộ cache, selection và request đang chạy.

## Required checks

Kiểm entry point/import, keyboard, responsive, role và scope. Kiểm app độc lập sau khi giải nén. Bộ màn hình chỉ được đánh dấu đã nghiệm thu sau khi có bằng chứng ở [test-spec](test-spec.md).
