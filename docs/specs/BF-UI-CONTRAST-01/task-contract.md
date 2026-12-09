# Task Contract — BF-UI-CONTRAST-01

## 1. Metadata
Status: DRAFT

- Kind: fullstack; owner chưa phân công. Source hiện hành: Studio shared/design-system/tokens.css tại HEAD ab6115e. Theme runtime hiện hành: App.tsx và shared/ui/theme.ts; [Studio preferences](../BF-STUDIO-PREFS-01/README.md) là tham chiếu behavior, không phải seam code.
- Bảng HEX trong frontend spec chụp lại token hiện tại làm chuẩn đề xuất. CSS token vẫn là nguồn runtime duy nhất. Không sửa code trong lượt viết spec.

## 2. Business outcome
Người dùng đọc được chữ và nhận ra điều khiển/trạng thái ở cả hai palette. Design reviewer xem được bảng HEX theo vai trò; gate phát hiện token sai lẫn lỗi cascade ngoài trình duyệt.

## 3. Actors and permissions
Khách/Viewer/Editor/Admin đều hưởng cùng tiêu chí. Đổi theme không đổi session, workspace hay quyền. Chỉ người bảo trì được phê duyệt thay baseline màu.

## 4. Use cases and business rules
CT-UC01: Light/Dark explicit và System theo OS. CT-UC02: verify màu chữ, điều khiển, focus, error/selected ở các trạng thái. CT-UC03: phát hiện cặp không đạt và chặn release có thay đổi màu.

## 5. Invariants and data effects
Không đổi API/DB, không thêm fallback hex rải trong feature. Không copy một palette khác sang Studio. Generated starter và MCP UI không tự thừa hưởng kết quả đạt.

## 6. Error and edge cases
Màu trong suốt, gradient, hình nền và Tailwind override cần kiểm nền hiệu dụng; unknown phải có review, không silent pass. Disabled/inactive báo riêng và không dùng ngoại lệ để bỏ kiểm error/help vẫn hiển thị.

## 7. Scope and non-goals
Bắt đầu SignIn, app shell, Workbench, dialog, table, trạng thái validation/generation và graph/guide legend; dùng danh sách surface rõ trong test. Không redesign UI, không tuyên bố WCAG đầy đủ, không rollout sang generated apps.

## 8. Independent acceptance criteria
- CT-AC01 → CT-T01/T-02: token HEX và ánh xạ Tailwind/CSS cùng semantics; đúng ngưỡng ở Light/Dark.
- CT-AC02 → CT-T03/T-04: màu thực tại browser và trạng thái focus/error/selected đạt; không truyền thông tin chỉ bằng màu.
- CT-AC03 → CT-T05: System chuyển theo OS; explicit theme không đổi theo OS; reload không làm sai palette.
- CT-AC04 → CT-T06: lỗi có locator, selector, foreground/background, tỷ lệ và ngưỡng; cảnh báo unresolved không giả pass.

## 9. Approved assumptions and open questions
Duyệt bảng snapshot trước khi thay màu. CTA hover/selected phải được đo ngoài trình duyệt ngay cả khi token pair đạt. Không cần framework CSS mới.

## 10. Traceability
CT-UC01..03 → [bảng màu](frontend-spec.md) → [rule/report](interface-contract.md) → [test cases](test-spec.md).
