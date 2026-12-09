# Independent Test Specification — BF-STUDIO-PREFS-01

## Source of expected behavior
Task AC PREF-01..05; test key parity tách riêng với test render.

## Test matrix
| ID | Layer | Scenario | Expected |
|---|---|---|---|
| P-01 | Browser | Toggle VI/EN trước và sau login | html lang và label đổi, input/phiên không mất |
| P-02 | Unit/browser | System OS dark→light, Light/Dark override | Token resolve đúng, không duplicate listener |
| P-03 | Unit/browser | Reload, storage hỏng hoặc bị chặn | Dùng lựa chọn hợp lệ hoặc fallback an toàn |
| P-04 | Unit/browser | 401/503 hoặc lỗi proxy thô | Thông báo theo locale, không hiện raw error |
| P-05 | Browser | 360px/desktop, keyboard, hai palette | Focus rõ, contrast theo spec, không tràn |

## RED proof
NotRun. Test phải fail do thiếu hành vi, không tính lỗi môi trường.

## GREEN proof
NotRun. Chạy lại auth/shared-ui và browser smoke có selector, không đổi assertion để cho qua.

## Regression and independence
`bash scripts/quality/studio-tests.sh auth,shared-ui`, `bash scripts/quality/frontend-lint.sh`, Studio build. Không seeding/migration. Dùng fixture và so network trước/sau toggle.
