# Frontend Technical Specification — BF-STUDIO-PREFS-01

## 1. Screen and route
Cùng một trang Studio. SignIn đặt cụm VI/EN + theme ở trên bên phải màn hình; app shell đặt cùng control trong thanh trên, cạnh menu phiên. Mobile: xuống dòng, không ép vào form.

## 2. Component tree
App → PreferencesProvider → SignIn / WorkspaceDashboard → chung PreferencesControls; giữ FormField và StatusMessage. Theme styles: một light baseline và một dark semantic palette, không hard-code màu trong feature.

## 3. State ownership
Một provider lưu localStorage key `businessforge.studio.preferences.v1`. Default vi/System. System resolve bằng prefers-color-scheme, đăng ký và hủy listener. Đọc sync trước render đầu để tránh lóe theme.

## 4. User actions and function call graph
Chọn ngôn ngữ → cập nhật catalog + document lang. Chọn Sáng/Tối/Hệ thống → resolve → document data-theme và color-scheme. Không remount form khi đổi.

## 5. API contract
Không thay API. Thông báo lỗi dùng key dịch theo code; proxy HTML/rỗng hoặc lỗi lạ hiển thị thông báo chung.

## 6. Permission matrix
Control nhìn thấy trước và sau login, không cấp quyền nghiệp vụ.

## 7. Required UI states
Label: Tiếng Việt / English; Sáng / Tối / Theo hệ thống (Light / Dark / System). Giao diện hiện đại vừa đủ: nền trung tính, card rõ lớp, border và focus rõ, một màu nhấn; dùng tokens cho lỗi/disabled. Không đổi bố cục workflow.

## 8. Accessibility and interaction
Accessible name cho hai selector; chọn được bằng keyboard, focus không mất sau toggle. Kiểm text thường 4.5:1, biên/focus cần thiết 3:1, viewport 360px; không tuyên bố WCAG toàn bộ app.

## 9. Browser acceptance
P-01..05. Chụp đăng nhập ở 360px và desktop, VI/Light và EN/Dark. Kiểm chuyển OS bằng emulation và reload.

## 10. Reuse and ownership
Dùng shared UI và token hiện tại; nội dung theo feature dịch theo đợt sau, không trộn strings feature vào Shell.

## 11. Non-goals and unresolved questions
Không theme per-workspace, font CDN, settings API hoặc dịch tự động project.
