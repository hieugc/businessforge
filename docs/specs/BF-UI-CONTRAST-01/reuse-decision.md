# Reuse Decision — BF-UI-CONTRAST-01

Decision: EXTEND

## Search evidence
Studio tokens.css có light base, dark explicit và system media override. App dùng shared/ui/theme.ts đặt data-theme; CSS media query xử lý System theo OS. tailwind.css dùng Tailwind; smoke `tests/E2E/studio-preferences-browser-smoke.cjs` đã kiểm đổi theme/persistence, không phải coverage tương phản toàn giao diện.

## Decision rationale
Tái dùng palette, semantic tokens, Playwright và script quality của repo. Thêm test số học sRGB và test computed styles, không ước lượng nhìn ảnh. Công cụ accessibility tự động (nếu được duyệt) chỉ bổ trợ, không thay kiểm keyboard/state/SVG/gradient.

## If creating a reusable tool/template
Đề xuất runner nhỏ chỉ đọc token/cặp và fixtures, xuất report JSON. Không thêm dependency nếu tooling hiện có đủ.
