# Backend Technical Specification — BF-API-RESPONSE-01

## 1. Runtime and architecture context
ControlApi ASP.NET Core, routing ở Composition/ControlApiRoutes.cs. Không thay Business IR, DB, thuật toán xác thực hay quyền.

## 2. API contract
| Operation ID | Method and route | Actor | Success (unchanged) | Errors |
|---|---|---|---|---|
| AUTH.LOGIN | POST /api/auth/login | Anonymous | 200 {token,user} | 400 JSON sai cú pháp hoặc cấu trúc; 401 credentials bị từ chối |
| AUTH.ME | GET /api/auth/me | Bearer token hợp lệ | 200 {userId,workspaceId,role} | 401 thiếu/hết hạn; 403 nếu bị policy từ chối |
| Route resolution | /api/* | Theo endpoint | Không trả SPA HTML thay API | 404 nếu không có tuyến; 405 nếu sai method |

Lỗi do API sở hữu dùng application/problem+json. Không bọc thành HTTP 200. Body có type (about:blank cho lỗi chung, định danh ổn định khi có problem type riêng), title an toàn, status khớp HTTP, code máy đọc, traceId khi server có; detail/instance/errors chỉ thêm khi an toàn. Validation errors dùng key theo field, không echo input. Giữ WWW-Authenticate, Allow, Retry-After nếu được tạo bởi boundary hiện có.

| Status | code |
|---|---|
| 400 | VALIDATION_FAILED |
| 401 tại login | INVALID_CREDENTIALS |
| 401 tại me | UNAUTHENTICATED |
| 403 | FORBIDDEN |
| 404 tuyến | ROUTE_NOT_FOUND |
| 404 tài nguyên đã vào đúng tuyến (khi expand) | RESOURCE_NOT_FOUND |
| 405 | METHOD_NOT_ALLOWED |
| 429 nếu bị giới hạn | RATE_LIMITED |
| 500 | INTERNAL_ERROR |
| 502/503/504 do dịch vụ | SERVICE_UNAVAILABLE (fallback ở Studio nếu proxy không theo contract) |

## 3. Typed interfaces and functions
Xem [interface contract](interface-contract.md). Đăng ký/mapping ProblemDetails ở ControlApi; không thêm service vào Domain.

## 4. Actual call graph
MapControlApiRoutes → MapAuthEndpoints → IdentityService.UserStore và PasswordStore → TokenService; MapSessionEndpoints → ClaimsPrincipal. Lỗi rỗng từ auth/middleware được chuẩn hóa tại boundary trước khi body bắt đầu; không ghi đè body đã có.

## 5. Data model and database effects
Không migration, seed, reset hoặc side effect workspace. Auth thất bại không tiết lộ user có tồn tại hay không.

## 6. Validation, authorization and transaction sequence
Validate JSON → xác thực theo logic hiện tại → trả token; me kiểm bearer → đọc claims theo chính sách hiện tại. Không tự retry hoặc đổi chính sách concurrency.

## 7. Test-first specification
[T-01, T-02, T-07, T-08](test-spec.md); lỗi upstream dùng fixture riêng, không đánh đồng với lỗi do API tạo.

## 8. Tool plan
Discovery: Vite proxy, hai route và OpenAPI; compile/test Release với filter của lớp contract mới; architecture-check.sh backend. Không gọi full suite trong lượt hẹp trừ khi gate release yêu cầu.

## 9. Generated/custom ownership
Không thay template hay DTO đã sinh trong lát cắt auth.

## 10. Observability and security
Log method, route template, status, traceId và giai đoạn; không log username/password, token, Authorization, raw body, stack trace trả client hay connection string.

## 11. Non-goals and unresolved questions
Không bật Swagger ở production, không thay origin và không quy định app sinh ra phải áp dụng ngay.

### Dev proxy outage mapping
A refused/unreachable upstream is reported by the gateway as HTTP 503 SERVICE_UNAVAILABLE; a known upstream timeout is HTTP 504 with the same stable code. The gateway does not replace an actual upstream 500 INTERNAL_ERROR or synthesize a server traceId. Keep the single Studio origin and exercise T-09 without touching live dev data.
