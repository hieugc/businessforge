# Reuse Decision — BF-WORKSPACE-ADMIN-01

Decision: EXTEND

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
|---|---|---|---|---|
| Existing implementation | `git grep -n` | `api/users` | `src/BusinessForge.ControlApi/Endpoints/UserEndpoints.cs:32-162` | Verified in source |
| Existing implementation | `git grep -n` | `repository-binding` | `src/BusinessForge.ControlApi/Generated/GitHub/GitControlContracts.g.cs:11-15`, `src/BusinessForge.Studio/src/features/projects/project-catalog.ts:44-85` | Verified in source |
| Interfaces/call sites | `git grep -n` | `IRepositoryBindingPort` | `src/BusinessForge.Application/Abstractions/Git/RepositoryPublicationPorts.cs:39-43`, `src/BusinessForge.ControlApi/GitHub/RepositoryBindingService.cs:20` | Verified in source |
| NuGet/npm packages | Existing lockfiles | `src/BusinessForge.Studio/package.json` | `@xyflow/react`, `shared/ui/*` (`DataTable`, `FormField`, `Modal`, `Badge`, `Button`) | Verified in repo |
| Generator/template | Existing contracts | `GitControlContracts.g.cs` | `RepositoryBindingHttpResponse` | `src/BusinessForge.ControlApi/Generated/GitHub/GitControlContracts.g.cs:15` |

## Decision rationale
- Chosen capability: Tái dùng `UserEndpoints.cs`, `WorkspaceAccessor`, `WorkspaceMembershipService`, `IRepositoryBindingPort`, `RepositoryBindingHttpResponse`, và `project-catalog.ts` (`loadRepositoryBinding` / `saveRepositoryBinding`), cùng các shared UI primitives (`DataTable`, `FormField`, `Modal`, `Badge`, `Button`).
- Why it satisfies contract: Toàn bộ luồng Users CRUD và DTO `RepositoryBinding` đã tồn tại một phần; mở rộng bằng persistence PostgreSQL và endpoint HTTP giúp không tạo hệ thống auth hoặc Git client thứ hai.
- Rejected alternatives: Tự viết auth store mới cho Studio hoặc lưu repository binding chỉ trong `localStorage` / `ConcurrentDictionary` in-memory (vi phạm rule không giả lập và mất dữ liệu khi restart).
- License and maintenance: Dùng 100% stack hiện có (.NET 10, EF Core/Npgsql, React 18, shared UI). Không thêm package mới.
- Version/pinning: Theo `global.json` (`.NET 10.0.404`) và `src/BusinessForge.Studio/pnpm-lock.yaml`.

## If creating a reusable tool/template
- Stable ID and version: Không tạo template/generator mới trong bundle này (chỉ mở rộng ControlApi + Studio features).
- Typed input schema: `CreateUserRequest`, `RoleRequest` (`src/BusinessForge.ControlApi/Auth/Models/Requests.cs:4-9`), `RepositoryBindingRequest` (`RepositoryPublicationPorts.cs:35`).
- Output manifest and ownership: Output runtime thuộc `BusinessForge.ControlApi`, `BusinessForge.Infrastructure`, `BusinessForge.Studio`.
- Extension points: `IRepositoryBindingPort` giữ nguyên signature Application layer.
- Supported profiles: ControlApi + Studio standard profile.
- Fixtures and deterministic test: Seeded workspace Admin/Editor/Viewer + PostgreSQL container.
- Existing consumers and migration plan: `WorkspaceDashboard.tsx:55` đang truyền `null` vào `describeRepositoryBinding`; khi unit A3 chạy sẽ nối `loadRepositoryBinding` thật.
