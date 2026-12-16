# BF-STUDIO-UI-01 · Support UI adoption

**Owner approved visual baseline · 14/12/2026.** Áp dụng giao diện Support cho BusinessForge Studio theo từng lát cắt. [Production tại 5ee0f961](https://github.com/hieugc/businessforge/tree/5ee0f961bda5f75145e0020eb4f2788e173b2c70) quyết định nghiệp vụ và điểm nối. [Support tại aa317213](https://github.com/hieugc/support_businessforge/tree/aa3172134644e29f2a4c09d5a335e7585cda9f1c) là nguồn chính cho bố cục, navigation, tokens, component appearance và interaction patterns. Ba showcase và các concept trong bundle hiện tại giữ vai trò tham chiếu lịch sử.

| Nội dung | Đọc |
| --- | --- |
| 43 master screens và 5 surfaces bổ sung | [Mapping, ảnh, điểm vào production và AC](support-adoption-mapping.md) |
| Thiết kế, navigation, hành vi và API | [Quyết định UI và hợp đồng](support-adoption-contracts.md) |
| Thứ tự, ranh giới file và điều kiện dừng | [Các unit triển khai có thể kiểm chứng](support-adoption-units.md) |
| Lệnh, fixtures và báo kết quả | [Kế hoạch kiểm độc lập](support-adoption-verification.md) |

## Hợp đồng và phạm vi

- Viewer đọc những capability được cấp. Editor duy trì project/draft, quy tắc và thao tác được cấp; Admin chỉ được thấy hành động màn hình phù hợp khi hook/gateway xác nhận điều kiện, và API vẫn là nơi quyết định quyền. Reviewer/approver theo policy của từng hợp đồng. Dữ liệu thuộc phiên, workspace, project và revision được ghim. Actor, rule và kết quả lấy từ [business baseline](../../architecture/business-baseline.md) và [Studio contracts](../../contracts/frontend-studio.md).
- Giữ backend, business logic, kiến trúc, định dạng request/response, authentication, authorization và persistence. Giữ màn/template/inventory/guide có thật dù Support thiếu ví dụ. Definition export, ZIP có thể chạy độc lập, implementation Task Release và product publication có nghĩa riêng.
- Các yêu cầu backend chưa có nằm trong mapping và danh sách khoảng trống. Giao diện chỉ kết nối capability đã xác minh; mọi đề xuất mở thêm hợp đồng phải có SPEC riêng được review trước.
- Chọn chuyển dần trên Studio hiện tại. Việc lắp toàn bộ shell prototype vào production sẽ kéo theo route state, role preview, mock gateway và định nghĩa workflow riêng. Cách lắp từng lát cắt giữ hook, boundary và test hiện có, với chi phí đối chiếu destination, focus và legacy style trong từng unit.
- Giữ `tasks/tasks.json` và trạng thái các task hiện tại. U01–U09 là đơn vị kiểm trong spec này. Dùng lại BF-UI-CONTRAST-01, BF-THEME-01 và BF-STUDIO-PREFS-01 cho token/preferences, UIX-04 và task ST-01 cho Projects, BF-FLOW-STUDIO-01 cho Flow, BF-AGENT-WORKBENCH-01 và spec Chi tiết Task cho Agent, BF-FACTORY-APP-DESIGNER-01 và BF-MCP-READ-01 cho các ranh giới tương ứng. Mã ST của backlog và mã ST của Support có cùng hình thức nhưng khác namespace.

## Kết quả SPEC và điểm chặn

So khớp source hai repository tại hai SHA trên. Kiểm đủ 48 ID, route, component, AC và unit; kiểm 192 file PNG được khai báo trong registry ảnh Support, gồm cả diff. Ở baseline SPEC, visual là `NotRun` cho cả 48 surfaces; runtime có 19 `BLOCKED` với lý do từng dòng và 29 `NotRun`. Ảnh Support có báo cáo kiểm prototype riêng. Các kết quả kiểm Studio được ghi theo phạm vi của ca đã chạy.

Owner duyệt trực tiếp JSX, component, CSS, assets, source và ảnh tại SHA Support đã pin. Với surface có cả source và screenshot trong mapping, [baseline Support](support-adoption-contracts.md#visual-handoff-từ-support) đáp ứng visual handoff. Chuẩn bị local qua `bash scripts/bootstrap/clone-references.sh --support-studio`. Review kỹ thuật, reservation, `ready` và runtime acceptance áp dụng theo từng unit.

U01 đã port token active rail, cấu trúc trình bày của Modal và kiểu bảng vào các component hiện có. Kiểm ST-06 và ST-16 bao phủ preference cục bộ và primitives. Hai màn tham chiếu đầy đủ vẫn chưa có acceptance toàn màn. [Kết quả U01](support-adoption-verification.md#kết-quả-u01)
