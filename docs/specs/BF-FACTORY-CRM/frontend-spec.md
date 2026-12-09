# Frontend Technical Specification — BF-FACTORY-CRM

## 1. Screen and route

Studio Workbench of CRM → Generate → existing Generation Explorer. Then an independently hosted extracted starter frontend. Use 1440×900 and 390×844 for the focused documented screens; do not introduce new routes or UI themes.

## 2. Component tree

Studio App → Projects → Workbench → GenerationExplorer → artifact row. Extracted React shell → verified capability-aware navigation → declared read UI or honest unavailable state. Use screen contract in [UI blueprint](../../../docs/architecture/ui/05-studio-screen-specifications.md).

## 3. State ownership

Studio owns in-memory platform session and pinned draft; explorer owns selected job/attempt/artifact. Standalone app uses its own approved credential and capability state. On identity change do not preserve stale resource list or artifact URL.

## 4. User actions and function call graph

Select a project returned by the workspace catalog API → save → Generate once → follow job → download original ZIP → inspect clean-room result. In standalone: A same-workspace authorized fixture opens the eligible Lead list in the extracted app. The expected rows come from pinned seed data and the declared grants, not from whichever rows the app happened to return. Reuse existing loading and errors; don't replace browser behavior with a raw API-only pass.

## 5. API contract

Use [backend spec](backend-spec.md) and actual package OpenAPI/capability response. The manifest declares `CRM.LEADS.LIST` (`GET /api/leads`, operation `crm_leads_list`). `CRM.LEADS.ASSIGN` (`POST /api/leads/{leadId}/assign`) is a separately selected custom action, not baseline worker support. A metadata-only resource is not clickable proof of a read or write operation.

## 6. Permission matrix

Studio Viewer can view same-workspace job/artifact, cannot enqueue a new job; Editor can act within its authorized workspace. Generated permissions are verified separately. List is granted to Viewer in its own workspace in the manifest; no Editor/Admin entitlement is inferred from the group name.

## 7. Required UI states

Distinguish loading, terminal failure, unavailable capability, empty successful list, expired token, out-of-workspace 404, verified and downloadable artifact. Raw HTTP success or Completed alone does not mean business acceptance.

## 8. Accessibility and interaction

Keyboard access to project, Generate and download; visible focus, named states and small viewport. Do not rely on color or only on a screenshot. Skip unsupported generated capability with a reason, not as successful action.

## 9. Browser acceptance

| Test | Expected |
| --- | --- |
| BF-FACTORY-CRM-A02 | Real Studio+Control API produces the pinned ZIP; no mock artifact |
| BF-FACTORY-CRM-A03 | Separate app opened, actual browser/API/DB evidence for declared CRM behavior |
| BF-FACTORY-CRM-A04 | Viewer/failure/out-of-scope states reflect trusted capabilities; UI never supplies authorization |

## 10. Reuse and ownership

Reuse ProjectWorkbench, GenerationExplorer and existing ZIP browser fixtures, with approved per-project settings. Reuse existing Studio auth; never pass platform credentials into an unconfigured generated app.

## 11. Non-goals and unresolved questions

No UI implementation in this spec. If Assign is commissioned separately, qualify `--http-action CRM.LEADS.ASSIGN`, reviewed bindings and live membership eligibility before accepting it. The worker's pinned options do not select custom actions. Qualify/Convert URLs, notifications, and full CRUD are not promised. Do not use historical CRUD-specific fixtures to redefine this baseline.
