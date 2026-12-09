# Independent Test Specification — BF-UI-CONTRAST-01

## Source of expected behavior
[Palette + threshold](frontend-spec.md), WCAG 2.2. Baseline kiểm trực tiếp từ token: 10 cặp Light + 10 cặp Dark đạt ngưỡng mẫu; tỷ lệ thấp nhất trong nhóm chữ Light 5.69:1/Dark 7.18:1, nhóm viền/focus Light 4.25:1/Dark 4.29:1. System/dark khai báo cùng các giá trị token như Dark explicit. Chưa phải kết quả computed styles/trạng thái trên toàn app.

## Test matrix
| ID | Layer | Scenario | Expected |
|---|---|---|---|
| CT-T01 | Pure unit | Black/white, alpha, threshold 4.499, unsupported | 21:1, blend đúng; fail dưới ngưỡng; unsupported không pass |
| CT-T02 | Token contract | Bg/surface/selected, primary/hover CTA, semantic notice, control border và focus | Đo đúng cặp ở Light/Dark; alias nếu có map về cùng semantic tokens |
| CT-T03 | Browser | SignIn/shell/Workbench/table/dialog/form ở 360px và desktop | Text/placeholder/icon/outline đo từ computed paint; có ratio + selector theo fixture |
| CT-T04 | Browser access | Tab keyboard; hover/selected/error/disabled/links; graph/guide overlay | Keyboard visible, control contrast đủ, trạng thái có marker/text; exemption explicit |
| CT-T05 | Browser | Light+OS dark, Dark+OS light, System+OS light/dark, OS flip + reload | Palette/override/persistence đúng; đọc được focus/labels sau đổi |
| CT-T06 | Gate fixture | Thêm low-contrast CSS override và nền gradient chưa có evidence | Fail trên computed style dù token pass; manual-required không được tính pass |

## RED proof
NotRun cho gate mới. Dùng một fixture 4.499 và một override nền/foreground trùng để buộc assert độc lập fail; không tính lỗi thiếu Playwright như RED.

## GREEN proof
NotRun. Chạy bộ shared-ui, lint, scoped browser matrix và lưu report/screenshots mẫu. Báo Pass/Fail/Manual Required/NotRun theo scene, không gộp thành tuyên bố WCAG.

## Regression and independence
Gate nhẹ cho token mỗi lượt; browser matrix chạy khi CSS/theme/shared changes. So sánh ratio không làm tròn; exception có người duyệt, lý do và không lan sang trạng thái kích hoạt.
