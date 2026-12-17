# Reuse Decision — BF-GENERATED-APP-DESIGNER-01

Decision: EXTEND

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
|---|---|---|---|---|
| Existing implementation | `git grep -n` | `generated-app-designer` | `src/BusinessForge.Studio/src/features/generation/generated-app-designer.ts:36`, `tests/generated-app/generated-app-designer.test.mjs:3` | Verified in source |
| Existing templates | `git grep -n` | `ResourceScreens\|PermissionActions` | `src/BusinessForge.ModelGen/templates/frontend/ResourceScreens.tsx:20`, `PermissionActions.tsx:3,14`, `permission-actions-model.ts:29` | Verified in source |
| Support prototype | `git grep -n` | `ApplicationDesignerHubScreen\|PageNavigationBuilderScreen` | `references/support_businessforge/src/features/architecture/ArchitectureAndCatalogScreens.tsx:244`, `AppDesignerBatchA.tsx:33,373,543,757`, `AppDesignerBatchB.tsx:35,165,301,424` | Verified in Support `@aa317213` |

## Decision rationale
- Chosen capability: Mở rộng `planGeneratedAppScreens` (`generated-app-designer.ts`), `ModelGen/templates/frontend/*`, và canonical Business IR validator/compiler hiện có.
- Why it satisfies contract: Đảm bảo 100% tính nhất quán giữa Business Definition, OpenAPI, và mã React sinh ra; tái dùng `extensionRegistry.ts` để giữ custom slots.
- Rejected alternatives: Xây dựng UI builder độc lập lưu JSON riêng và sinh mã bằng một generator thứ hai (vi phạm trực tiếp rule "không tạo compiler hay schema thứ hai" trong `AGENTS.md`).
- License and maintenance: Stack .NET 10 + ModelGen + React hiện có.
- Version/pinning: `.NET 10.0.404`, `src/BusinessForge.Studio/pnpm-lock.yaml`.

## If creating a reusable tool/template
- Stable ID and version: Mở rộng các template đã có trong `src/BusinessForge.ModelGen/templates/frontend/`.
- Typed input schema: Business IR `BusinessDefinition` + `uiDesign` (`PROPOSED`).
- Output manifest and ownership: ModelGen-owned files giữ nguyên header generated; custom slots trong `extensionRegistry.ts` do user sở hữu.
- Extension points: `extensionRegistry.ts` (`crm.leads.summary`, ...).
- Supported profiles: `modular-monolith-clean-ddd-vslice` (`1.0.0`).
- Fixtures and deterministic test: `crm.json`, `hrm.json` + `fe02-05-contracts.test.mjs` + `generated-app-designer.test.mjs`.
- Existing consumers and migration plan: Các manifest cũ không có `uiDesign` giữ nguyên hành vi mặc định hiện tại (backward compatible).
