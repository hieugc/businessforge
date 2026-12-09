# Reuse Decision — BF-STUDIO-PREFS-01

Decision: EXTEND

## Search evidence
- src/BusinessForge.Studio/index.html mặc định vi. Studio không có i18next, react-intl, locale provider hoặc selector.
- src/BusinessForge.Studio/src/shared/design-system/tokens.css có bộ token sẵn để mở rộng. SignIn và app shell đã tách.

## Decision rationale
Dùng React Context, CSS custom properties, matchMedia và localStorage cho hai locale và theme modes; không thêm dependency vào lát cắt này. Dùng chung StatusMessage, Button và FormField khi phù hợp. Chỉ cân nhắc thư viện i18n khi cần ICU/pluralization nhiều ngôn ngữ; không tự tạo framework dịch.

## If creating a reusable tool/template
Không tạo tool hoặc template. Từ điển của Studio không export vào ModelGen.
