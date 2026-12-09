# Reuse Decision — BF-API-RESPONSE-01

Decision: EXTEND

## Search evidence

- ControlApi: AuthEndpoints.cs, SessionEndpoints.cs và ControlApiRoutes.cs.
- Studio: shared/api/session-api.ts và features/auth/SignIn.tsx.

## Decision rationale

- Backend: dùng cơ chế ProblemDetails của ASP.NET Core đã có trong framework; không thêm package hay envelope tự chế.
- Frontend: mở rộng request/ApiError hiện nằm ở session-api.ts và feedback của SignIn; không thêm HTTP client, toast framework hay global store.
- Dùng HTTP media type và trường chuẩn theo [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457.html); code và traceId là extension của BusinessForge.
- ControlApi OpenAPI là nguồn chuẩn cho wire shape khi triển khai; kiểu TypeScript dẫn xuất bằng tool đã được repo duyệt nếu có pipeline tương thích. Không tạo hai schema chuẩn độc lập.

## If creating a reusable tool/template
Không tạo tool hay template mới trong phạm vi này.
