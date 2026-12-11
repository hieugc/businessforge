# BusinessForge Studio component reuse

Baseline: Studio at 98c0b60; no new business rules or API changes. Direct BUILD: reuse existing composition; no new visual concept or OpenPencil frame. Unit of change is Studio, not generated product templates.

## Design and ownership
Use shared components rather than copying CSS classes or introducing another library. Entity Designer composes Button and FormField while retaining its own edit state, select and checkbox controls. FormField accepts optional placeholder and inputRef; Button accepts optional ariaLabel. Review and Evaluation compose DataTable, which owns caption, empty status and mobile horizontal overflow; screen code owns row data, roles and actions. Change only reserved paths. Leave Flow fullscreen/discard behavior and standalone frontend untouched.

## Acceptance
- UI-01: Entity addition, rename/delete and relationship editing keep the same labels, native required validation, form submission and graph prefill focus. Viewer has no mutation controls. Test: studio-model-draft-browser-smoke (local fixture).
- UI-02: both permission grids retain role/feature/action and before/after values; Evaluation retains metrics and empty copy. Table names and headers remain accessible. Stored approval predicate is unchanged.
- UI-03: frontend lint errors on new native button/table/dialog and supported text controls throughout handwritten Studio, including shared layouts. Exact primitive implementations own their native elements. Verified Template Catalog outputs keep their existing treatment, including the generated panel's cap. Unit negative probes cover new and repeated primitives; positive probes cover composition and named select/checkbox controls. CI uses the existing frontend lint entry point.

Run frontend lint, Studio TypeScript build, scoped Studio tests and browser smoke. Browser fixtures are not production DB evidence.

The policy counts direct JSX tags per file. It does not detect semantically equivalent custom widgets, and legacy caps only detect increases, not replacement within existing debt. The exception for generator-owned CreateForm is exact; other new feature files start with no allowance. Specialized native select/checkbox/file controls are not replacements for the current text FormField.

## Cách sửa khi lint báo lỗi
`quality/frontend/studio-ui-reuse-policy.mjs` là nguồn hướng dẫn duy nhất cho lint: đường dẫn component, prop cần giữ và lệnh kiểm lại. `studio-ui-reuse-baseline.json` chỉ đếm chỗ cũ theo file/tag. Không tăng số, chép ngoại lệ sang file khác, hay chuyển sang CSS class để né lint.

| Vi phạm | Cách sửa |
|---|---|
| native button | `Button`: children → label, onClick → onActivate, giữ disabled/busy/ariaLabel. Nút nộp form phải có type="submit". |
| native text input | `FormField`: label/id, value/onValueChange, required, hint/error và inputRef nếu vốn cần focus. |
| native table | `DataTable`: columns/rows/rowKey/caption, giữ empty state; loading/error ở screen. |
| native dialog | `Modal`: open/title/onClose/children; kiểm Escape, bỏ nháp và focus return. Nếu modal chung thiếu behavior, đề xuất mở rộng có review, không nới baseline. |

Các component khác được định nghĩa theo tình huống trong `manualReuse` (Tabs, Panel, Badge, v.v.). Không có selector tự động đáng tin cậy cho mọi cấu trúc tương đương; reviewer/spec áp dụng các mục này. Select, textarea, checkbox và các native type chưa có component thay thế không bị ép thành FormField. Không auto-fix vì có thể vô tình đổi submit, focus hoặc trạng thái lỗi.

Chạy `bash scripts/quality/frontend-lint.sh`. Local đối chiếu với HEAD, push main đối chiếu với remote trước push và PR đối chiếu với base của PR. Khi push `work/**`, hook và CI đối chiếu commit outgoing với cả merge-base của `origin/main` và SHA remote trước push, nếu có. Thêm, chuyển hoặc tăng allowance theo file/tag đều bị chặn. Có thể giảm hoặc xóa allowance đã migrate.

### Ví dụ lỗi và cách làm

- `BFUI001`: sửa theo import tương đối trong lỗi. Đối với form đã có `onSubmit`, dùng `<Button label="Save" type="submit" />` và giữ `onSubmit` ở form, không gắn lại cùng handler vào `onActivate`. Với nút không submit, dùng `<Button label="Save" onActivate={handleSave} />`. Props thật nằm trong TypeScript component.
- `BFUI002`: khi một file còn một native button thay vì hai, sửa baseline từ 2 xuống 1. Nếu file đã migrate hết hoặc đã xóa, xóa key tương ứng. Không được chuyển ngoại lệ sang file mới.
- Với thay đổi UI thật, review thêm: tên và label bằng bàn phím/screen reader, focus/reduced motion, trạng thái không chỉ dựa vào màu, light/dark/system tokens, 1440/390/320 và zoom. Dùng token hiện có và test accessibility/contrast của Studio. Lint reuse không tự chứng minh a11y, responsive, UX hay chất lượng business; không áp ký luật Studio vào app standalone khi chưa có component tương ứng. Chạy build và test UI đúng phạm vi trước handoff.

## Accessibility và màu giao diện

- `jsx-a11y/alt-text` kiểm alt của ảnh. Dùng `alt=""` cho ảnh trang trí.
- `BFUI102` kiểm tên cho input/select/textarea trong cùng cây JSX của component. Dùng nhãn bọc, cặp htmlFor/id tĩnh hoặc dùng chung biến (ví dụ `useId()`), `aria-label`, hoặc `aria-labelledby` trỏ tới nội dung có tên. Giữ tên mặc định của submit/reset và tên từ value của input button. Với input image, ưu tiên alt có nội dung. Các biểu thức động vẫn cần kiểm bằng trình duyệt và screen reader.
- `BFUI201/202` kiểm token chưa khai báo và màu viết trực tiếp trong paint tĩnh của JSX/SVG, kể cả nhánh ternary, logical và inline object spread. Fallback dưới token đã đăng ký và SVG URL fragment vẫn dùng được. Phạm vi kiểm tĩnh dừng ở JSX Studio, ngoài CSS, spread động và dữ liệu màu của scene.
- `bash scripts/quality/verify-studio-browser.sh` chạy hai smoke bằng fixture cục bộ khi diff chạm CSS, theme, shared UI hoặc các màn được kiểm. Script kiểm reflow Dashboard, Guide mở bằng Enter, đóng bằng Escape hoặc `open=false` rồi trả focus, locale và tương phản SignIn ở Light, Dark và System. Dùng Playwright/Chromium đã có trên Mac. Có thể cấu hình đường dẫn module bằng `BF_SMOKE_PLAYWRIGHT_MODULE`. Thiếu runner hoặc Chromium trả `BLOCKED` và mã thoát 2.
