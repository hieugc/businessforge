# Reuse Decision — BF-DESIGN-TOOLS-01

Decision: EXTEND

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
|---|---|---|---|---|
| Existing implementation | `git grep -n` | `FlowEndpoints` | `src/BusinessForge.ControlApi/Endpoints/FlowEndpoints.cs:11-98` | Verified in source |
| Existing implementation | `git grep -n` | `ArchitectureProfileCatalog` | `src/BusinessForge.ControlApi/Program.cs:163`, `src/BusinessForge.ControlApi/Endpoints/GenerationEndpoints.cs:37,50` | Verified in source |
| Existing implementation | `git grep -n` | `/settings` | `src/BusinessForge.ControlApi/Endpoints/ProjectEndpoints.cs:359,378` | Verified in source |
| Support prototype | `git grep -n` | `LifecycleDesignerScreen\|ExecutionFlowScreen\|ArchitectureProfilesScreen` | `references/support_businessforge/src/features/business-designer/LifecycleDesignerScreen.tsx:13`, `ExecutionFlowScreen.tsx:78`, `ArchitectureAndCatalogScreens.tsx:62` | Verified in Support `@aa317213` |

## Decision rationale
- Chosen capability: Tái dùng `FlowEndpoints`, `FlowEditorDialog`, `ProjectWorkbench` revision gateway, `ArchitectureProfileCatalog`, và `GET/PUT /api/projects/{projectId}/settings`.
- Why it satisfies contract: Mọi khái niệm IR (`workflows`, `businessFlows`) và `ArchitectureProfile` đã có sẵn trong Domain/ControlApi; không cần tạo compiler hay schema thứ hai.
- Rejected alternatives: Tạo bảng riêng cho lifecycle hoặc flow ngoài `ProjectRevision` (phá vỡ tính bất biến của Business Definition snapshot) hoặc cho phép sửa `ArchitectureProfileCatalog` trực tiếp trên UI.
- License and maintenance: Dùng 100% stack hiện có (`@xyflow/react`, `.NET 10`).
- Version/pinning: `.NET 10.0.404`, `src/BusinessForge.Studio/pnpm-lock.yaml`.

## If creating a reusable tool/template
- Stable ID and version: Không tạo template mới.
- Typed input schema: `FlowDraftRequest` (`FlowEndpoints.cs:15`), `ProjectSettings` (`ProjectContracts.cs:9-10`).
- Output manifest and ownership: `BusinessForge.ControlApi` + `BusinessForge.Studio`.
- Extension points: `ArchitectureProfileCatalog` read-only API.
- Supported profiles: `modular-monolith-clean-ddd-vslice` (`1.0.0`) và các profile đăng ký trong catalog.
- Fixtures and deterministic test: CRM/HRM manifest + PostgreSQL container.
- Existing consumers and migration plan: `FlowEditorDialog` và `OnboardingWizard` tiếp tục dùng chung luồng.
