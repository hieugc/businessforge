# 11. Implementation handoff and traceability

**PROPOSED · Do not execute before specification review.** Baseline commit and local deltas are recorded in [01](01-current-state-audit.md). These `UIX-*` are proposal IDs for handoff only, not existing task-registry rows. Use the linked FE/ST contracts as business/technical authority. Keep `tasks/tasks.json` unchanged in the spec phase.

~~~mermaid
flowchart LR
    A[UIX-01 Review contracts and ADR] --> T[UIX-02 Tokens and themes]
    T --> P[UIX-03 Shared primitives]
    P --> S[UIX-04 Sign In and Projects]
    S --> W[UIX-05 Workbench and authoring]
    W --> R[UIX-06 Evidence and catalogs]
    T --> G[UIX-07 Generated UI]
    A --> M[UIX-08 MCP transport and host UI]
    R --> Q[UIX-09 Accessibility and release evidence]
    G --> Q
    M --> Q
~~~

| Task / dependency | Owned source paths and interface boundary | Requirement → screen/component/test/gate → acceptance |
| --- | --- | --- |
| UIX-01 / none | [ADR 0004](../../../architecture/adr/0004-ui-design-system-boundaries.md), these specs, [accepted ADR 0003](../../../architecture/adr/0003-studio-feature-boundaries.md) | Review business meanings, stable feature IDs, role boundaries and transport evidence. Approve defaults and no new routes before any code. Evidence: approval referencing exact spec revision. |
| UIX-02 / 01 | Proposed `business/presentation/tokens-v1.json`, implemented Studio runtime `src/BusinessForge.Studio/src/shared/design-system/tokens.css`, and proposed `src/BusinessForge.ModelGen/templates/frontend/tokens.css`. Input `ThemeIdentity` and versioned token map, output independent CSS snapshots. | DS-01 → all surfaces → A-01/RC-01. Exact palette values and no cross-runtime import; two builds equal for same input. Return approved token digest and AA pair checks. |
| UIX-03 / 02 | Proposed `src/BusinessForge.Studio/src/shared/ui/{Button,FormField,Panel,Tabs}.tsx` and existing `StatusMessage.tsx`. Inputs typed in [08](08-component-contracts.md); no API. | DS-02–07 → RC-02/A-02/A-03. Reuse one tested primitive per role; no feature imports. Evidence component fixtures covering default/busy/disabled/error/focus. |
| UIX-04 / 03 | `src/BusinessForge.Studio/src/app/{App,WorkspaceDashboard}.tsx` and `src/BusinessForge.Studio/src/features/auth/SignIn.tsx`. `SignIn.submit → login` and `createProject → reload` retain typed sessions/projects; `GET/POST /api/projects` unchanged. | FE-01 + ST-UI-001/002 → DS-02/04/05/07 → S-01/S-02/RC-03/05. Role/409/empty and responsive snapshots; no credential persistence. |
| UIX-05 / 04 | `src/BusinessForge.Studio/src/features/business-definition/ProjectWorkbench.tsx` and `src/BusinessForge.Studio/src/features/business-definition/useProjectDraft.ts`, `features/entity-designer/`, `features/graph/`, `features/testing/`, `features/review/`. Preserve `ProjectRevisionGateway` and `ApiValidationDesigner`. | ST-01/03/04/05/06 + ST-UI-003–017 → DS-04/06/08 → S-03–S-10b/RC-03/04. Real scoped revision, no write on stale/hash/validation failure; keyboard alternative to graph. |
| UIX-06 / 05 | `src/BusinessForge.Studio/src/features/generation/`, `template-catalog/TemplateCatalogPanel.tsx`, `factory-views/FactoryViewsInventory.tsx`; consume typed job/artifact/capability. | ST-UI-018–020 → DS-05/07/08 → S-11–13/RC-03. Distinguish absent service, missing verification and successful empty; verify artifact fencing. Do not merge concurrent Guide (S-14) without review. |
| UIX-07 / 02 | `src/BusinessForge.ModelGen/templates/frontend/{QueryShell,CreateForm,EditForm}.tsx` and `src/BusinessForge.Engine/Generation/Emitters/FrontendGeneration.cs`. Typed IR → allowed client routes and independent theme; no DTO/API edits by design. | FE-01..05 + GEN-UI-01..07 → G-01..03/RC-01/02/06. Clean-room ZIP, preserved extension bytes, exact inventory and valid capability-backed journey. |
| UIX-08 / 01 | `tools/BusinessForge.Mcp/app/FactoryApp.tsx` only after `tools/BusinessForge.Mcp/FactoryTools.cs` and Engine adapter contract reviewed. Scope, typed descriptor/receipt and host capabilities are prerequisites. | MCP-UI-01 → M-01/RC-07. Reject unknown structured results and respect host styles. Existing stdio placeholder never counts as tool success. |
| UIX-09 / 06+07+08 | Existing `src/BusinessForge.Studio/tests/` and `tests/E2E/`; approved fixture and screenshots per [10](10-ui-quality-gates.md). | RC-01..07 → A-01..05 and release evidence. Separate Studio, generated and MCP outcomes; no blanket pass for unavailable integrations. |

**Draft available for review:** [UIX-04](../../specs/UIX-04/README.md). It is a versioned spec bundle, not a runnable/approved backlog task.

**Parallel ownership after approval:** token/ADR done first. Studio owner gets `app/` and `shared/ui/`; generated owner gets templates and relevant Engine emission; MCP owner gets its app and typed adapter boundaries. During joint integration no two owners edit the same shared token source or contract without explicit coordination. Reviewer signs off on interface and test fixtures before implementers touch shared files.

**Open review decisions:** approve the canonical token source for generated starter outputs and locale policy, whether the initial Studio label pass is Vietnamese-only or keeps existing technical English, which host actually serves the MCP resource, whether a future theme profile warrants a new contract, and which generated business scenario is mandatory at release. The Studio sidebar and local light/dark/system selector are now implemented without adding a router; workspace settings, global job listing, GitHub button and unsupported workflow editor remain out of scope.
