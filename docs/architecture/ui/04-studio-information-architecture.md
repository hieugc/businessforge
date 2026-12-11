# 04. Studio information architecture

Use the [screen contracts](05-studio-screen-specifications.md), not menu labels, as implementation inputs.

## Navigation and identity

**Observed:** App uses a single React mount, an in-memory session, dashboard `selectedProject/showGuide` and workbench local tabs; no evidence that changing these tabs creates browser history or a deep link. `showGuide` is visible in a concurrent local branch of work, not part of the pnpm delivery. **Proposed v1:** preserve this behavior and expose explicit Back to Projects, enabled tabs and a visible breadcrumb. No router, URL schema, global state store, new settings navigation or silent page redirects. Browser Back/Forward retains browser behavior; do not imply it traverses in-page tabs. Mark deep-link work as future and define a separate ADR before introducing History API/Router.

A Workbench session is scoped by workspace + actor + project. Reset project selection and cancel pending work on identity change; keep local filters within the feature, not global. Use stable project/revision and feature IDs, not display labels. Update the visible revision/digest on successful commit only. A tab is not a new server record. Show a dirty-state prompt when leaving with unsaved changes (proposed); no automatic merge or save. On `401` clear the session and scoped fetches; `403` is not sign-out.

| Destination / ID | Parent and entry | Visibility or prerequisite |
| --- | --- | --- |
| ST-UI-001 Sign In | App when session absent | Login; no workspace secrets persisted |
| ST-UI-002 Projects and create | App after sign-in | List per workspace; create editor/admin subject to API |
| ST-UI-003 Workbench | Projects → Open Studio | View scoped by API; mutations only eligible editors/admin |
| ST-UI-004–006 Data model / entities / relationships | Workbench → Data model | Read if permitted; edits draft-only before Save |
| ST-UI-007–008 Features & rules / API validation | Workbench → Features & rules | Summary read; typed edits currently cover only supported contracts |
| ST-UI-009–012 Graph & impact / Business graph / ERD / Sequence | Workbench → Graph & impact | Read-only graph derived from local/pinned manifest; source preview conditional |
| ST-UI-013 Rule tests | Workbench → Rule tests | Editor/admin; saved, clean revision and configured acceptance endpoint |
| ST-UI-014 JSON | Workbench → JSON source | Viewer read-only, editor/admin can edit draft |
| ST-UI-015–017 Compare / declared diff / stored review | Workbench conflict or Features & rules | Declared diff not approval; stored review API and exact revision/digest |
| ST-UI-018 Generation Explorer | Projects and confirmed job in Workbench | Scoped job by ID; no claim of global job listing |
| ST-UI-019 Template Catalog | Projects panel | Configured workspace; no UI authorization inference from panel visibility |
| ST-UI-020 Factory Views Inventory | Projects collapsible inventory | Prototype descriptor metadata, never a live route launcher |
| ST-UI-021 Guide | AppShell `guide` + GuideModal `<dialog>` | Interactive 3D/doc guide; Escape closes and returns focus |

## Reconciled Target Surface Matrix (`ST-01..ST-25` and `AW-01..AW-10`)

* **Workspace (`ST-01..ST-06`)**: `ST-01 Overview` (`IMPLEMENTED` in `AppShell`/`WorkspaceDashboard`), `ST-02 Projects` (`IMPLEMENTED` in `WorkspaceDashboard`/`ProjectCatalogPanel`), `ST-03 Workspaces` (`PROPOSED` — single-workspace session switcher missing), `ST-04 Users & Permissions` (`PROPOSED` — backend `/api/users` exists, Studio UI missing), `ST-05 Repository Connections` (`PARTIAL` — read-only display in `WorkspaceDashboard`), `ST-06 Settings` (`PARTIAL` — `ThemePicker` + locale in `PreferencesControls`, no server settings).
* **Business Design (`ST-07..ST-13`)**: `ST-07 Business Definition` (`IMPLEMENTED` in `ProjectWorkbench` JSON/draft tabs), `ST-08 Entities & Relationships` (`IMPLEMENTED` in `EntityDesigner`), `ST-09 Features & Rules` (`IMPLEMENTED` in `BusinessDesignerForms`/`ApiValidationDesigner`), `ST-10 Permissions` (`IMPLEMENTED` in `PermissionDiff`), `ST-11 Workflow Designer` (`PARTIAL` in `FlowCanvas`/`FlowEditorDialog`), `ST-12 Execution Flow` (`PARTIAL` in `GraphViews`/`FlowCanvas`), `ST-13 Architecture Profiles` (`PARTIAL` — profile selection in `OnboardingWizard`/manifest, no standalone designer).
* **Application Factory (`ST-14..ST-21`)**: `ST-14 Application Designer` (`PROTOTYPE` — `FactoryViewsInventory`), `ST-15 Component Catalog` (`IMPLEMENTED` in `ComponentCatalogPanel`/`TemplateCatalogPanel`), `ST-16 Design System` (`PARTIAL` — `tokens.css` + `STUDIO_COMPONENT_CATALOG`, no dedicated Studio browser), `ST-17 Generation Pipeline` (`PARTIAL` — `GenerationExplorer` enqueue), `ST-18 Generation Jobs` (`IMPLEMENTED` in `GenerationExplorer`), `ST-19 Build & Test Results` (`IMPLEMENTED` via `GenerationExplorer` test-report artifact + `ScenarioDesigner`), `ST-20 Artifacts` (`IMPLEMENTED` via `GenerationExplorer` ZIP/artifact download), `ST-21 Release & Acceptance` (`PARTIAL` — `StoredRevisionReview` + clean-room CLI).
* **System Operations (`ST-22..ST-25`)**: `ST-22 Logs` (`IMPLEMENTED` in `OperationsPanel`), `ST-23 Observability` (`IMPLEMENTED` in `OperationsPanel`), `ST-24 Security Audit` (`IMPLEMENTED` in `OperationsPanel`), `ST-25 System Health` (`IMPLEMENTED` in `OperationsPanel`).
* **Agent Platform (`AW-01..AW-10`)**: `AW-01 Specification Factory` (`IMPLEMENTED` in `SpecificationFactoryPanel`), `AW-02 Implementation Factory` (`IMPLEMENTED` in `ImplementationFactoryPanel`), `AW-03 Agent Dashboard` (`IMPLEMENTED` in `AgentWorkbench`/`AgentManagementPanel`), `AW-04 Task Board` (`IMPLEMENTED` in `ImplementationFactoryPanel`), `AW-05 Agent Runs` (`IMPLEMENTED` in `AgentManagementPanel`/`OperationsPanel`), `AW-06 Skills Registry` (`PARTIAL` — loaded skills view in `AgentManagementPanel`, no standalone registry editor), `AW-07 Tool Registry` (`PARTIAL` — tool list in `AgentManagementPanel`), `AW-08 Memory & Context` (`PARTIAL` — checkpoint/context view in `OperationsPanel`/`AgentManagementPanel`), `AW-09 Review & Approval` (`IMPLEMENTED` in `SpecificationFactoryPanel`/`ImplementationFactoryPanel`), `AW-10 Evaluation Results` (`IMPLEMENTED` in `AgentEvaluationPanel`).

## Proposed, not added to v1 menu

| Candidate | Evidence and entry criterion |
| --- | --- |
| Architecture Profile Designer | Profile compiler/settings do not prove a designer; approve editable fields and allowed versions before exposing. |
| Generation Plan / Execution Plan explorers | Artifact evidence can be added through ST-UI-018 after receipt schema is confirmed. Build-time DAG, runtime Flow and entity lifecycle remain distinct. |
| Workflow / Execution Graph authoring | Bind/export only the documented Flow slice; no editor or runtime claim based on placeholders. Requires workflow schema/binder/runtime acceptance. |
| Code Explorer / Source Mapping | Use the existing revision-pinned graph interfaces after the actual Workbench wires a trusted source provider. No filesystem Browser input or arbitrary path open. |
| Build/Test Dashboard / Quality Gate Dashboard / Artifact Explorer | Artifact evidence is per attempt; a report item in ST-UI-018 is not a system dashboard. Add menus only when cross-job readiness APIs and evidence policy exist. |
| GitHub Publication | CLI/review pipeline exists independently; no in-app Publish or write authorization in this release. |
| Workspace / Repository Settings | Do not expose placeholder repository binding as connected. Require validated API, actor visibility, versioning and reviewed settings contracts. |

Keyboard follows [09](09-accessibility-responsive.md): local tabs use one Tab stop plus arrow keys and preserve selection, with an obvious visible selected state. Smaller viewports present a scrollable tab strip without relabeling actions or losing status.
