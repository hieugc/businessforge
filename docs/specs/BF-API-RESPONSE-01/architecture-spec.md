# Architecture and Ownership Specification — BF-API-RESPONSE-01

## Placement and verification
Studio features/auth sở hữu trình bày; shared/api sở hữu parsing và HTTP; Vite proxy chỉ chuyển tiếp. ControlApi sở hữu HTTP mapping, OpenAPI và lỗi giao thức. Không đưa HTTP status vào Application/Domain. Không đổi project references.

## Actual project graph
```mermaid
flowchart LR
  A["Studio: SignIn"] --> B["Studio: shared/api login"]
  B --> C["Cùng origin: /api/auth/login và /api/auth/me"]
  C --> D["ControlApi endpoint composition"]
  D --> E["IdentityService / TokenService / ClaimsPrincipal"]
```

## Dependency matrix
| Source | Target | Allowed | Evidence |
|---|---|---|---|
| Studio auth | Studio shared/api | Yes | frontend-lint.sh |
| Studio | ControlApi HTTP contract | Yes | T-01/T-03/T-04 |
| ControlApi | Domain HTTP types | No | architecture-check.sh backend |

## Ownership
| Path | Ownership | Change |
|---|---|---|
| src/BusinessForge.ControlApi/Program.cs; Composition/; Endpoints/Auth/; Endpoints/SessionEndpoints.cs | Handwritten API | ProblemDetails wiring và surface auth |
| src/BusinessForge.Studio/src/shared/api/; src/features/auth/ trong Studio | Handwritten frontend | Typed parsing và thông báo |
| src/BusinessForge.Studio/vite.config.ts | Handwritten dev wiring | Chỉ sửa nếu tái hiện proxy sai |
| Studio tests/auth; tests/BusinessForge.ControlApi.Tests; tests/E2E | Handwritten tests | Regression có phạm vi |
| ModelGen/generated outputs | Không sở hữu | Không sửa |

## Impact graph
SignIn → login → request → auth routes → existing identity/token dependencies. Existing callers giữ nguyên success contract; nếu chia file shared/api, giữ public imports hoặc sửa call-site trong phạm vi kiểm thử.

## Required checks
Verify cấu hình cùng origin, lint Studio/backend, no new reference, no generated file delta, targeted RED/GREEN.
