# 06. Standalone generated application UI

## Verified source boundaries

Flow: Business Definition → typed Business IR → plan frontend step → [FrontendGeneration.EmitFrontend](../../../src/BusinessForge.Engine/Generation/Emitters/FrontendGeneration.cs) → versioned [QueryShell](../../../src/BusinessForge.ModelGen/templates/frontend/QueryShell.tsx), [CreateForm](../../../src/BusinessForge.ModelGen/templates/frontend/CreateForm.tsx), [EditForm](../../../src/BusinessForge.ModelGen/templates/frontend/EditForm.tsx), extension contracts and generated client. [ResourceScreens](../../../src/BusinessForge.ModelGen/templates/frontend/ResourceScreens.tsx), [PermissionActions](../../../src/BusinessForge.ModelGen/templates/frontend/PermissionActions.tsx) and [resource-routing](../../../src/BusinessForge.ModelGen/templates/frontend/resource-routing.ts) are template candidates; inspect what the actual adapter emits before claiming runtime use.

The current adapter emits resources and typed queries/details from approved IR, OpenAPI from the same routes, then inventory with file hashes. App metadata and frontend `pnpm-lock.yaml` are self-contained. No imports from `BusinessForge.Studio` at runtime. Runtime users are not Studio authors; projected resource routes and capabilities, not Studio workspace roles, govern visible operations.

| ID | Screen/operation and canonical source | Target behavior / status |
| --- | --- | --- |
| GEN-UI-01 | Shell and resource navigation from generated query projections / stable feature IDs | Standalone shell, desktop resource list + content; at <768 menu dialog with focus return. If no resources, show disclosed empty state. Preserve safe return route, no token in URL. Existing shell foundation. |
| GEN-UI-02 | List from generated typed client and approved route, table fields from projected DTOs | Use status/table/pagination components. Keep paging and sorting only where generated contract defines order and pagination. Search/filter not inferred from fields; require supported query API (proposed separately). Loading/error/empty states distinct. |
| GEN-UI-03 | Detail from approved detail projection, ID and typed API path | List link only when supported; preserve list position when returning where possible. Missing record gets 404 view, no implicit create fallback. |
| GEN-UI-04 | Create from emitted create route, metadata/rules, and server capability | Required/enum errors shown beside fields; server validation authoritative and success only after persisted response. Unsupported or denied create absent/disabled with explanation; forged request rejected independently. |
| GEN-UI-05 | Edit from emitted update route and server-provided ETag/capability | Preserve input on conflict; fetch fresh detail on explicit request, no silent merge. No edit without explicit contract and capability. Delete not added by this spec. |
| GEN-UI-06 | Optional resource-level dashboard / reports / workflows | No generic fully functioning dashboard/workflow screens in v1. Generate only when typed declarations, handlers and receipt evidence exist; do not invent field meaning or metrics. |
| GEN-UI-07 | Theme, reusable states and custom extension slots | Emit standalone default tokens and allow extension files only under the existing custom ownership fence. No custom code executed to compute token output. |

## Ownership and upgrade

- `frontend/src/generated/*`, generated client and templates are generator-owned. Changes flow through ModelGen/Engine/typed inputs. User code lives in documented `frontend/src/Custom/` and approved extension contracts only. No runtime Studio theme link or duplicate DTO.
- Keep stable slot keys `<featureId>.list`/`<featureId>.detail` and existing host interface types. Reject unsupported custom extensions before publishing. Regeneration must retain custom bytes, rebuild generated files deterministically and report inventory diffs.
- Version token snapshot and generated contract. When defaults change, older exported apps remain untouched. Require explicit regeneration with reviewed previous source and preserved ownership. `StarterVerified` is not a clean-room release result.
- Chrome/Playwright test evidence must open actual generated app against isolated API/DB, including server permission denial, valid write, invalid write, record conflict and asset build. Reference smoke suites in [10](10-ui-quality-gates.md), not an assertion that all domains expose each capability.
