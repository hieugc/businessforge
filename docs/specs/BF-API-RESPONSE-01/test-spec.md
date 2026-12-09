# Independent Test Specification — BF-API-RESPONSE-01

## Source of expected behavior
[Task contract](task-contract.md) UC-AUTH-01/02; [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457.html); không suy ra expected từ exception hiện tại.

## Test matrix
| ID | Layer | Scenario | Given / When | Expected | Persisted state |
|---|---|---|---|---|---|
| T-01 | Browser + API | Happy path | Qua Studio cùng origin với fixture admin | POST 200, GET 200, đúng workspace/role | Chỉ lưu phiên hoàn chỉnh |
| T-02 | Contract + UI | Credentials denied | Sai pass, user không tồn tại hoặc inactive | Cùng 401 INVALID_CREDENTIALS, copy giống nhau; không gọi me | Không phiên, không đổi account |
| T-03 | Proxy + UI | Sai tuyến login | 404 rỗng hoặc HTML | Báo dịch vụ, stage login, không gọi me | Không phiên |
| T-04 | Proxy + UI | Sai tuyến me | Login 200, me 404; biến thể me 401 | Báo lỗi theo giai đoạn, không nêu sai mật khẩu | Không giữ token tạm |
| T-05 | Unit | Forbidden/rate limit/5xx | 403/429/500/502 hoặc fetch reject | Đúng thông báo; không auto retry | Không phiên |
| T-06 | Unit + UI | Cancel | AbortSignal huỷ | Không hiện lỗi; reset pending nếu còn mounted | Không phiên |
| T-07 | Contract | ProblemDetails | 400/401/404/405 ở tuyến auth | Status HTTP đúng, media type, code, traceId; header chuẩn được giữ | Không mutate |
| T-08 | Unit | Wire mismatch | HTML 200, JSON thiếu claims, legacy, status body sai, exception có secret giả | Ưu tiên HTTP status; không lộ dữ liệu hay lưu phiên | Không phiên |

## RED proof
NotRun. Thêm test vào Studio tests/auth/session-api.test.mjs hoặc file cùng nhóm và một lớp dự kiến AuthResponseContractTests ở tests/BusinessForge.ControlApi.Tests/Authentication. RED phải fail assertion hành vi (ví dụ 404 đang render HTTP thô), không tính lỗi setup.

## GREEN proof
NotRun. Chạy lại cùng test: `bash scripts/quality/studio-tests.sh auth`; `dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --filter FullyQualifiedName~AuthResponseContractTests` sau khi có class. Browser smoke mới phải gọi origin Studio, không bypass proxy.

## Regression and independence
Giữ success payload và test auth hiện có; không chạy DB migration hoặc dùng user thật để tạo fixture. Nếu nghi runtime sai, kiểm POST login và GET me riêng, so proxy với API, không ghi token/password vào log. Lượt spec chỉ kiểm cấu trúc/links.

### Regression from an observed outage
T-09 (NotRun as a new contract test): start Studio with its API upstream unavailable. Current observed Vite log: connection refused, browser receives generic HTTP 500. Expected after implementation: gateway reports 503 SERVICE_UNAVAILABLE (504 for known timeout); a generic legacy 500 with no trusted code gets a safe generic service message, never a claim that the server exception cause is known. A real ControlApi 500 stays 500 INTERNAL_ERROR with an optional safe reference. Map both codes to [Studio locale keys](../BF-STUDIO-PREFS-01/frontend-spec.md), preserving visible copy for VI/EN and keeping the two codes distinct in diagnostics.
