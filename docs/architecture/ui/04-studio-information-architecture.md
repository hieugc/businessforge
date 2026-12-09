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
| ST-UI-021 Guide | Local concurrent Projects changes only | Not accepted on pinned delivery; display conditional and separate |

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
