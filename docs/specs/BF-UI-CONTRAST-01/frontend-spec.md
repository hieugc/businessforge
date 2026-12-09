# Frontend Technical Specification — BF-UI-CONTRAST-01

## 1. Screen and route
Studio SignIn, top bar, Workspace Catalog, Workbench, modal/popup, forms, error notice, artifacts/status and graph/guide legend. Baseline HEAD ab6115e; published UI kit not implied.

## 2. Component tree
App preferences → semantic tokens/CSS aliases → page surface → text, controls, badges, icons, focus and feedback. No feature-local palette.

## 3. State ownership
Light/Dark explicit and System resolving OS. Browser matches computed palette and `color-scheme`; System+OS light = Light, System+OS dark = Dark. Explicit modes prevail over OS, including after reload or OS flip.

## 4. User actions and function call graph
Select theme → configure effective palette → keyboard and pointer state; change System OS → recompute → compare to explicit palette. No API call on theme switch.

## 5. API contract
None. Contract for visual tokens is the following table. Runtime authority: `src/BusinessForge.Studio/src/shared/design-system/tokens.css`. Values are proposal baseline, not new code changes; table and source updated together for approved token change.

### Bảng HEX chuẩn Studio (prefix `--bf-color-`)
| Token | Sáng | Tối | Dùng với |
|---|---|---|---|
| bg | #F5F7FB | #0C1422 | Nền app; text/text-muted cần đo trực tiếp trên nền này nếu dùng |
| surface | #FFFFFF | #152238 | Panel/card/modal, với text/text-muted |
| text | #162239 | #EDF3FC | Chữ chính trên bg/surface/selected |
| text-muted | #56657B | #A6B6CD | Chữ phụ/placeholder hữu ích trên bg/surface; không được mờ quá ngưỡng |
| border | #DFE5EE | #2A3B55 | Phân cách trang trí; không làm dấu hiệu duy nhất xác định control |
| control-border | #6B7C94 | #7186A5 | Viền cần thiết của input/select/control; đo với màu liền kề |
| primary | #3157A7 | #83ADFF | CTA fill với on-primary; dùng làm link phải đo trên nền link |
| primary-hover | #244B9A | #A6C4FF | CTA hover với on-primary |
| on-primary | #FFFFFF | #10213D | Chữ/icon trên primary hoặc primary-hover |
| selected | #EAF1FF | #1E355A | Nền chọn/active; text + dấu hiệu bổ sung, không chỉ đổi màu |
| error | #B42318 | #FF9C96 | Chữ/icon lỗi trên nền hiện hành; có nhãn hoặc icon |
| success | #067647 | #70D4AA | Chữ/icon thành công trên nền hiện hành; có nhãn |
| warning | #8F4B00 | #F4C477 | Chữ/icon cảnh báo trên nền hiện hành; có nhãn |
| focus | #3157A7 | #9FC0FF | Vòng focus đo với các nền liền kề thực tế; không bị overlay che |
| disabled-text | #56657B | #9AA9BF | Chữ control inactive thật trên disabled-bg; test nhận biết, không áp ngoại lệ cho help |
| disabled-bg | #EEF2F7 | #24334A | Nền control inactive thật; không dùng để ngụ ý quyền thay trạng thái semantically |

## 6. Permission matrix
Theme chung mọi role; role/permission không chỉ được phân biệt bằng màu.

## 7. Required UI states
Default, hover, active/selected, checked, keyboard focus, error/invalid, success, warning, loading, disabled true. Luôn quét chữ placeholder/action phụ, icon-only buttons, graph edge/selection, pill, tooltip, card overlay. Overlay alpha/gradient đo trên nền hiệu dụng hoặc xem worst-case bằng fixture và đánh dấu manual-required.

## 8. Accessibility and interaction
[WCAG 2.2 1.4.3](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html): text thường 4.5:1, chữ lớn ≥24 CSS px thường hoặc ≥18.67 CSS px đậm 3:1. [1.4.11](https://www.w3.org/WAI/WCAG22/Understanding/non-text-contrast.html): phần đồ hoạ/control cần nhận biết 3:1 với màu liền kề. [1.4.1](https://www.w3.org/WAI/WCAG22/Understanding/use-of-color.html): không chỉ dùng màu với lỗi, trạng thái chọn, vai trò hay đồ thị. Focus keyboard phải nhìn thấy, không bị che; dự án chọn thêm 3:1 trên nền liên quan, không tự tuyên bố AAA. Logo và control inactive thật có ngoại lệ; helper/error text không được miễn nếu còn dùng.

## 9. Browser acceptance
Cặp trạng thái then chốt phải đo bằng computed render ở desktop và viewport hẹp, không chỉ token. Screenshot fixture kèm selector, effective colors và ratio. Thêm thử forced-colors nếu runtime hỗ trợ, báo Supported/NotRun riêng; không thay palette test.

## 10. Reuse and ownership
Giữ Tailwind/CSS chung design token. Khi theme đổi token, cặp màu trong bảng và CI fixture cập nhật cùng lượt. App xuất ra chỉ có palette nếu emitter đóng gói thực sự, không cộng vào kết quả Studio.

## 11. Non-goals and unresolved questions
Không thay brand palette, ảnh minh hoạ hoặc layout chung. Component có nền động phải có fallback đọc được, hoặc review thủ công bắt buộc.
