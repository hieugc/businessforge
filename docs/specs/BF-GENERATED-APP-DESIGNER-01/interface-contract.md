# Interface and Function Contract — BF-GENERATED-APP-DESIGNER-01

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
|---|---|---|---|---|---|
| IF-01 | `planGeneratedAppScreens` | `studio/features/generation/generated-app-designer` | Studio Feature | `src/BusinessForge.Studio/src/features/generation/generated-app-designer.ts` | EXISTING (mở rộng) |
| IF-02 | `PermissionActions` | `studio/shared/contracts/generated-frontend` | Studio Contracts | `src/BusinessForge.Studio/src/shared/contracts/generated-frontend.ts:134` | EXISTING |
| IF-03 | `createPermissionActions` | `ModelGen/templates/frontend/permission-actions-model` | ModelGen Template | `src/BusinessForge.ModelGen/templates/frontend/permission-actions-model.ts:29` | EXISTING |
| IF-04 | `UiDesignMetadata` (`PROPOSED`) | `BusinessForge.Domain` | Domain IR | `src/BusinessForge.Domain/BusinessDefinition/` | PROPOSED |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
|---|---|---|---|---|---|---|
| FN-01 | `generated-app-designer` | `planGeneratedAppScreens(definition: BusinessDefinition): GeneratedAppPlan` | `AppDesignerHubView` (`PROPOSED`), `generated-app-designer.test.mjs` | `generated-app-designer.ts` | Pure function | N/A |
| FN-02 | `permission-actions-model` | `createPermissionActions(config: PermissionActionsConfig): PermissionActions` | Generated React `PermissionActions.tsx` | `permission-actions-model.ts:29` | HTTP API calls | `AbortSignal` |

## Function call graph
```mermaid
flowchart TD
    HUB["AppDesignerHub & AP-01..08"] --> PLAN["planGeneratedAppScreens (pure)"]
    HUB --> VAL["POST /api/projects/{id}/revisions/validate"]
    HUB --> REV["POST /api/projects/{id}/revisions"]
    REV --> GEN["POST /api/projects/{id}/generation-jobs"]
    GEN --> TPL["ModelGen/templates/frontend/*"]
```

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
|---|---|---:|---|
| `AppDesignerHub` (`Studio`) | `ModelGen` templates | NO (runtime) | Studio chỉ đọc/ghi Business IR, không import trực tiếp runtime template |
| `ModelGen` | `Business IR` | YES | Compiler đọc canonical IR để emit |

## Compile and contract checks
- Compile command: `dotnet build BusinessForge.slnx --configuration Release --no-restore -nodeReuse:false`
- Contract test project: `tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj` + `bash scripts/quality/studio-tests.sh generated-app`
- DI registration: Dùng `ProjectEndpoints` (`/revisions`, `/revisions/validate`) và `GenerationEndpoints` hiện có.
- Runtime wiring entry point: `ControlApiRoutes.MapControlApiRoutes`
- Negative test proving invalid behavior is rejected: Cấu hình `AP-03`/`AP-04` trỏ field lạ bị `/revisions/validate` từ chối `422`.
