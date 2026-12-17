# BF-WORKSPACE-ADMIN-01 · Workspace, Users & Repository Administration

**DRAFT.** Mở rộng phần quản trị workspace, thành viên và kết nối kho mã trong BusinessForge Studio (`ST-03`, `ST-04`, `ST-05` của `BF-STUDIO-UI-01`).

- [Task contract](task-contract.md)
- [Reuse decision](reuse-decision.md)
- [Architecture and ownership](architecture-spec.md)
- [Interfaces and call graph](interface-contract.md)
- [Backend and API matrix](backend-spec.md)
- [Frontend and UX states](frontend-spec.md)
- [Tests and acceptance](test-spec.md)

## Phân chia unit kiểm chứng
- **Unit A1 (`ST-04` Users & Roles UI)**: Gắn Studio UI vào `GET/POST /api/users`, `PUT /api/users/{userId}/role`, `DELETE /api/users/{userId}` đang có (quyền Admin), kèm hardening kiểm workspace trước khi xóa.
- **Unit A2 (`ST-03` Workspaces)**: Bổ sung `GET /api/workspaces`, `POST /api/workspaces` (Admin) và `POST /api/workspaces/{workspaceId}/switch` + Studio workspace directory/selector.
- **Unit A3 (`ST-05` Repositories)**: Gắn HTTP endpoints `GET/PUT/DELETE /api/projects/{projectId}/repository-binding` lên `IRepositoryBindingPort` / `GitControlContracts.g.cs` đang có, chuyển persistence từ in-memory sang PostgreSQL và gắn Studio `RepositoryConnectionsView`.
