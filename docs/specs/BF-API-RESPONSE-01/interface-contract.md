# Interface and Function Contract — BF-API-RESPONSE-01

## Boundary declaration
| ID | Interface/type | Owner | Status |
|---|---|---|---|
| IF-01 | LoginRequest / LoginResponse / LoginUserResponse | ControlApi Endpoints/Auth/AuthEndpoints.cs | Existing |
| IF-02 | Session, ApiError | Studio shared/api/session-api.ts | Existing; ApiError được mở rộng |
| IF-03 | Microsoft.AspNetCore.Mvc.ProblemDetails + code/traceId | ControlApi HTTP boundary | Proposed wire contract |
| IF-04 | AuthStage = 'login' \| 'session' | Studio shared/api | Proposed; client-local |

## Method inventory
| ID | Signature | Caller | Behavior |
|---|---|---|---|
| FN-01 | `login(username: string, password: string, signal?: AbortSignal, fetcher?: typeof fetch): Promise<Session>` | SignIn | Gọi login rồi me với cùng signal; chỉ trả Session nếu hợp lệ |
| FN-02 | `request<T>(path: string, options: RequestInit, token: string \| undefined, fetcher: typeof fetch): Promise<T>` | Shared API | Nội bộ; giữ shape success, parse hoặc fallback lỗi |
| FN-03 | `parseApiError(response: Response, stage?: AuthStage): Promise<ApiError>` | FN-02 | Proposed; HTTP status lấy từ response, không tin body; không side effect |
| FN-04 | `MapAuthEndpoints(this IEndpointRouteBuilder routes)` | ControlApiRoutes | Existing; gọi IdentityService/TokenService |
| FN-05 | `MapSessionEndpoints(this WebApplication app)` | ControlApiRoutes | Existing; lấy identity từ principal đã xác thực |

## Function call graph
SignIn → FN-01 → FN-02 → FN-04/FN-05; FN-02 lỗi → FN-03 → SignIn chọn thông báo. AuthStage chỉ dùng client, không yêu cầu server trả về.

## Dependency rules
Không thêm interface DI tự viết để bọc framework. Không import lớp implementation nội bộ từ feature khác.

## Compile and contract checks
C# Release build và Studio typecheck theo scripts/package hiện có; HTTP contract test ở ControlApi; fixture parse lỗi ở Studio auth. Không đăng ký adapter trống.
