# BF-GENERATED-APP-DESIGNER-01 · Generated Application UI Designer (`ST-14`, `AP-01`–`AP-08`)

**DRAFT.** Mở rộng đặc tả thiết kế ứng dụng sinh ra cho BusinessForge Studio (`ST-14` App Designer Hub và `AP-01`–`AP-08`), bám chặt trên **Business IR** và **ModelGen templates** hiện có (`ResourceScreens.tsx`, `QueryShell.tsx`, `CreateForm.tsx`, `EditForm.tsx`, `PermissionActions.tsx`, `extensionRegistry.ts`, `tokens.css`), **không tạo compiler hay schema thứ hai**.

- [Task contract](task-contract.md)
- [Reuse decision](reuse-decision.md)
- [Architecture and ownership](architecture-spec.md)
- [Interfaces and call graph](interface-contract.md)
- [Backend and API matrix](backend-spec.md)
- [Frontend and UX states](frontend-spec.md)
- [Tests and acceptance](test-spec.md)
- [OpenPencil integration spike](openpencil-integration-spike.md)

## Phân chia unit kiểm chứng
- **Unit C1 (`ST-14` Hub & `AP-01`/`AP-02` Page/Layout)**: Mở rộng Business IR (`uiPresentation` metadata gắn vào `BusinessDefinition` hiện có, lưu qua `POST /api/projects/{projectId}/revisions`) cho cấu hình Page/Nav/Layout; Studio `AppDesignerHub` + `PageBuilder` + `LayoutPreview` đọc từ `planGeneratedAppScreens` (`generated-app-designer.ts`).
- **Unit C2 (`AP-03`/`AP-04`/`AP-05` Form, Table & Dashboard)**: Cho phép chỉnh thứ tự field form, cột/filter bảng (`resource-screen-model.ts`), và widget/report KPI gắn với declared query operations trong Business IR; ModelGen emitter đọc trực tiếp từ IR.
- **Unit C3 (`AP-06`/`AP-07`/`AP-08` Theme, API Binding & Permission Slots)**: Cho phép chỉnh token theme cho generated app (`ModelGen/templates/frontend/tokens.css` — tách biệt với Studio theme), kiểm soát binding operation (`ApiValidationDesigner`), và khai báo custom extension slots (`extensionRegistry.ts`) bảo toàn qua regeneration.
