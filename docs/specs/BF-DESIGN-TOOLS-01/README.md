# BF-DESIGN-TOOLS-01 · Lifecycle, Execution Flow Entry & Architecture Profiles (`ST-11`, `ST-12`, `ST-13`)

**DRAFT.** Mở rộng ba công cụ thiết kế trong Studio dựa trên Business IR và `ArchitectureProfileCatalog` hiện có, giữ tách biệt **Entity Lifecycle Workflow**, **Execution Flow**, và **GenerationPlan**.

- [Task contract](task-contract.md)
- [Reuse decision](reuse-decision.md)
- [Architecture and ownership](architecture-spec.md)
- [Interfaces and call graph](interface-contract.md)
- [Backend and API matrix](backend-spec.md)
- [Frontend and UX states](frontend-spec.md)
- [Tests and acceptance](test-spec.md)

## Phân chia unit kiểm chứng
- **Unit B1 (`ST-11` Entity Lifecycle Designer)**: Mount tab/màn Lifecycle đọc-ghi `workflows` trong canonical Business IR qua `POST /api/projects/{projectId}/revisions/validate` và `POST /api/projects/{projectId}/revisions` (không tạo compiler thứ hai).
- **Unit B2 (`ST-12` Dedicated Execution Flow Entry)**: Bổ sung điểm vào riêng cho Execution Flow trong navigation (`WorkspaceDashboard` / `ProjectWorkbench`), nối trực tiếp `FlowEditorDialog` / `FlowCanvas` + `POST /api/projects/{projectId}/flows/{validate,simulate}` và lưu `businessFlows` qua revision API.
- **Unit B3 (`ST-13` Architecture Profiles)**: Bổ sung `GET /api/architecture-profiles` đọc từ `ArchitectureProfileCatalog` đang có (`Program.cs:163`), gắn UI `ArchitectureProfilesView` nối `GET/PUT /api/projects/{projectId}/settings` (`ProjectEndpoints.cs:359-378`).
