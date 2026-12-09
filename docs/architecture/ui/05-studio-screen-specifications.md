# 05. Studio screen specifications

All dimensions below are proposed CSS pixels at 100% zoom, and consume the [token roles](03-design-system.md). Observed source ownership is indexed in [01](01-current-state-audit.md). Contracts describe UI and acceptance, not new HTTP operations. Screens can be parent/region views, not necessarily independent URLs.

For implementation, use the [filled UIX-04 frontend template](../../specs/UIX-04/frontend-spec.md) for the Sign In and Projects pilot. This catalog is an architecture overview, not a substitute for a single-task template.

## Layout presets

| Preset | Concrete desktop layout (1200+) | Tablet and mobile |
| --- | --- | --- |
| L1 Sign In | App strip 64 high; body centered horizontally with 48px top space. Single 440px max surface, 24px padding, 16px row gap. Heading 28/36 semibold; description 14/20; labels 14/20 semibold. Controls full-width and at least 40px tall, with validation immediately below the field and overall status after the submit button. Surface white, 1px border, radius 12, shadow-1. | Under 768: 16px outer gutter, card fills available width, 20px padding; submit full width and 44px tall. |
| L2 Dashboard | 1440px max, 32px gutters. Identity strip 64 high, heading 36/44, controls aligned inline at end when space permits. Project grid 3 columns minmax(0,1fr) with 16px gaps. Card min height 168, 20px padding, neutral border and 12px radius; description wraps; action at bottom after counts. Form and catalog below, max form width 620. | 768–1199: 2 columns and 24px gutters; below 768 1 column and 16px gutters. Form and panels stack after grid; no absolute positioning. |
| L3 Workbench | 1440px max; contents 24px from edges. Breadcrumb + heading row with revision chip to right; minimum 64px. Tabs top of content; panels minmax(0,2fr) / minmax(280px,1fr), gap 16px. Full-width views marked L3-wide. Sticky save bar bottom safe inset; height min 64, padding 12, status left and actions right; z-sticky. Inline diagnostics above active panel, color token and text. | 768–1199 permission/meta rows may wrap; below 768 inspector moves below main in DOM order and save bar is static after content, no fixed overlay. |
| L4 Table / report | 1px border, 12px radius, 16px inset; header/toolbar 48px min height; row 44px minimum. Reports render labels at 14/20 and values at 14/20; code 12/18 mono. Code/JSON min height 320 and max inline height 60vh with internal scroll. | Stack detail/diff views, keep scroll within table or code region, never at page root. Preserve header/caption and full keyboard traversal. |
| L5 Graph | Wide panel with 48px toolbar, 420px minimum canvas viewport and accessible list alternative; inspector 280–360px when room. | 300px minimum canvas at narrow width, list/inspector below controls. No interaction requires drawing or a pointer. |

## Contracted views and actions

| ID / surface (layout) | Data owner and existing call chain | Key behavior / acceptance |
| --- | --- | --- |
| ST-UI-001 Sign In (L1) | `SignIn.submit(FormEvent) → login(username,password,signal) → POST /api/auth/login → GET /api/auth/me → App.setSession(Session)` | S-01: on `401` visible generic error, password cleared, user focus retained; also cancel stale request on unmount. No token in URL or local storage. |
| ST-UI-002 Projects (L2) | `WorkspaceDashboard → useProjectCatalog → listProjects → GET /api/projects`. Create `submit → createProject(token, ProjectDraft, signal) → POST /api/projects → reload`. Open sets `selectedProject` locally. | S-02: loading, empty, retry and permission states; slug validation follows API, duplicate `409` retains form values, Viewer cannot create. No repository URL rendered without actual binding. |
| ST-UI-003 Workbench (L3) | `ProjectWorkbench → useProjectDraft → ProjectRevisionGateway.load/commit/enqueue`. Commit sends base revision ID, canonical snapshot and digest; generation sends digest/version and idempotency key. | S-03: Undo/Redo only mutate draft; dirty or invalid state blocks Generate; save success updates metadata; `409` preserves unsaved draft and compares pinned remote. |
| ST-UI-004 Data Model (L3) | `EntityDesigner(model,canEdit,onEdit)` reads parsed draft and delegates to `useProjectDraft.editModel(command)`. | S-04: malformed manifest shows explain/recover action and hides mutating editors until parsed. |
| ST-UI-005 Entities/fields (L3 main) | `applyModelEdit(ManifestDraft, ModelEdit, newId)` returns draft edit result; Save uses S-03. | S-04a: valid rename updates references with stable ID; a rejected edit changes neither draft history nor save status. |
| ST-UI-006 Relationships (L3 inspector) | `RelationshipGraph({entities,relationships,onConnect})` and relationship forms delegate to draft operations. | S-04b: equivalent keyboard form for connect; invalid required + nullable action gives a field error instead of leaving an edge. |
| ST-UI-007 Features & rules (L3) | Parsed manifest + `FeatureRuleEditor`; feature/rule changes route through draft contract; summary counts are derived, not server metrics. | S-05a: empty rules offers supported editor or JSON; no implied designer for unsupported action/rule types. |
| ST-UI-008 API Validation (L3 wide) | `ApiValidationDesigner → buildOperationPreview / validateSamplePayload → validateRevisionDraft → POST /api/projects/{projectId}/revisions/validate`; separate explicit commit. | S-05b: locate validation diagnostics by path; service unavailable is Not Verified, never accepted. Preview POST performs no write. |
| ST-UI-009 Graph & impact (L5) | `projectManifestToGraph(parsed,revisionRef) → GraphViews → projections`. | S-06: mark local graph as draft unless backed by pinned evidence; preserve chosen view within same revision. |
| ST-UI-010 Business graph (L5) | Graph nodes/edges by stable identity, topology/projections in `graph-views.ts`. | S-06a: selectable node list mirrors canvas inspection, selected node announced without relying on color. |
| ST-UI-011 ERD (L5) | Relationship/entity projection of same manifest IDs; not an independently editable persistence model. | S-06b: distinguish missing reference and no relationships; consent to neither automatic repair nor DB migration. |
| ST-UI-012 Sequence (L5) | `renderSequence(featureId, BusinessGraph): SequenceProjection` renders supported projected feature. | S-06c: unbound feature displays unavailable, not empty successful execution. Show sequence as ordered text too. |
| ST-UI-013 Rule tests (L3 wide) | `ScenarioDesigner → loadCase/saveCase/runCase` under pinned project/revision path. Request binds revision/hash, fixtures do not define authorization. | S-07: dirty/no revision displays prerequisite; validation coordinates ID/field; failures are detailed; runtime dispatch coverage shown as executed vs unavailable. |
| ST-UI-014 JSON Source (L4) | JSON textarea `recordDraft(next)` → local parse, later S-03 commit. | S-08: Viewer readonly, invalid JSON retains text, label/diagnostic announced; no silent formatter that rewrites IDs or fields. |
| ST-UI-015 Revision comparison (L4) | `RevisionComparison({draft,loading,remote})` renders conflict data from existing draft workflow. | S-09: keep both revisions visible and keyboard-reachable; explicit reload/discard, never auto-merge. |
| ST-UI-016 Declared permission diff (L4) | `PermissionDiff → compareDeclaredPermissions(before,after)` uses two draft snapshots. | S-10a: label declared changes local and distinguish additions/removals even without color. |
| ST-UI-017 Stored revision review (L4) | `StoredRevisionReview → loadStoredPermissionReview / approveProjectRevision` under exact saved digest. | S-10b: policy denial/changed revision cannot show approved; display receipt after API only. Separate review from publishing. |
| ST-UI-018 Generation Explorer (L4) | `GenerationExplorer → createGenerationExplorerGateway → getGenerationJob/getArtifactJson/artifactDownload`. `GenerationJob` has pinned fields and `ArtifactRef` has digest/size. | S-11: terminal states stop polling; artifact selection invalidates on attempt/revision change, limits inline text, no raw PATH rendering. Distinguish Succeeded, StarterVerified and product acceptance. |
| ST-UI-019 Template Catalog (L2/L4) | Generated catalog query/create for `/api/templates`; API enablement tied to workspace. Keep current capability scope, no proposed delete. | S-12: disabled service gets explicit unavailable state; empty is empty only after successful list. Validate form and render 403/409 without displaying existing records cross-workspace. |
| ST-UI-020 Factory Views Inventory (L2) | `FactoryViewsInventory → factory-views.generated.ts`, no HTTP route launcher. | S-13: all 14 descriptors are labeled prototype definitions; no standalone/live claim or writable action. |
| ST-UI-021 Guide (L3) | Concurrent local-only `UserGuideWorkbench` / `GuideEditorPanel` / `GuideScene3D` and `guide-schema.ts`. Not included in baseline publication. | S-14 proposed: plain text instructions work without WebGL, unsupported scene shows fallback, JSON import validates before replacing local state. No tracking until separately confirmed. |

## State matrix applied to every contracted view

| State | Required response |
| --- | --- |
| Initial / loading | Determinate header, preserved screen region, live status and busy affordance, no double submit. Local-only regions use parsing/preparation instead of pretending to fetch. |
| Empty/success | Empty section explains next allowed action; success flushes only the successful operation's transient state. Do not clear other draft data. |
| Invalid/forbidden/not found | Field-specific messages; no mutation. Viewer gets read-only UI where safe. `403` stays authenticated; `404` is not automatic navigation to another workspace. |
| Conflict/stale | Preserve local edits and pinned IDs; show compare/reload. Local-only views do not synthesize a server conflict; use stale local revision notice if applicable. |
| Network/server/cancel/retry | Keep last trustworthy content only within same scope, offer retry, ignore abort errors from stale requests, do not automatically repeat mutations. |
| Session ended | Invalidate scoped reads and tokens, return to Sign In. No session transition for prototype display or local parse errors. |

Component and keyboard details: [08](08-component-contracts.md) and [09](09-accessibility-responsive.md). Contract checks are mapped in [10](10-ui-quality-gates.md).
