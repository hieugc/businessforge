# 01. Current-state audit

Baseline: commit `9eb1393` (pnpm and optional performance), compared with `4fcecf6` referenced by the supplied prompt. The Guide files observed separately are unstaged concurrent work, not present in either commit. This was a source/test inventory, not a runtime acceptance run.

Local layout follow-up (base `e347223`, uncommitted): Sign In moved under `features/auth`, shared HTTP under `shared/api`, and tokens under `shared/styles`. Projects catalog rendering is a feature presenter, and Workbench protects Back/Reload for dirty drafts and has keyboard-focused tab/panel wiring. This does not imply all target layouts, asset policies or browser/assistive-tool acceptance are complete.

**Wired** means an entry point calls an implementation. **Partial** means some required behavior is not wired or its runtime evidence is missing. **Prototype** means a fixture/host sketch, not a live capability. **Proposed** means no owner with a runnable public surface yet.

| Surface | Observed source and evidence | Classification |
| --- | --- | --- |
| Sign In / Projects | [App](../../../src/BusinessForge.Studio/src/app/App.tsx), [SignIn](../../../src/BusinessForge.Studio/src/features/auth/SignIn.tsx), [WorkspaceDashboard](../../../src/BusinessForge.Studio/src/app/shell/WorkspaceDashboard.tsx), [session API tests](../../../src/BusinessForge.Studio/tests/auth/session-api.test.mjs). In-memory session, catalog, create and Workbench entry. Repository binding card currently passes `null` to its description function; it is not a live settings screen. | Wired; binding display is partial |
| Workbench | [ProjectWorkbench](../../../src/BusinessForge.Studio/src/features/business-definition/ProjectWorkbench.tsx), [useProjectDraft](../../../src/BusinessForge.Studio/src/features/business-definition/useProjectDraft.ts), [model browser smoke](../../../tests/E2E/studio-model-draft-browser-smoke.cjs). Tabs own draft, JSON, rules, graph and tests; immutable revision save/compare and generate gates exist. | Wired/partial by tab |
| Layout and reusable UI | [Studio CSS](../../../src/BusinessForge.Studio/src/app/shell/style.css) repeats hex values, font sizes, padding and global selectors. [StatusMessage](../../../src/BusinessForge.Studio/src/shared/ui/StatusMessage.tsx) exists. Inter is named with system fallback; a bundled font and dark mode are not evidenced. | Styling is wired, token pipeline proposed |
| Graph and source | [GraphViews](../../../src/BusinessForge.Studio/src/features/graph/GraphViews.tsx) accepts revision-pinned source locations/reader; current Workbench passes only its derived graph. Reverse impact and graph projections are testable independently. | Graph wired; revision-backed source browsing partial |
| Review and rule tests | [Stored review](../../../src/BusinessForge.Studio/src/features/review/StoredRevisionReview.tsx) and [Scenario Designer](../../../src/BusinessForge.Studio/src/features/testing/ScenarioDesigner.tsx) require saved, clean revision in Workbench. A local approximation of declarations is distinct from effective server review. | Wired when backing services are configured |
| Generation and artifacts | [Explorer](../../../src/BusinessForge.Studio/src/features/generation/GenerationExplorer.tsx) and [gateway](../../../src/BusinessForge.Studio/src/features/generation/generation-explorer.ts) query by job ID and can inspect or download through verified authenticated paths. Job success is not real product readiness. | Wired/partial by artifact type |
| Catalogs and guide | [Template Catalog](../../../src/BusinessForge.Studio/src/features/template-catalog/TemplateCatalogPanel.tsx) uses generated client and an opt-in workspace-bound Control API module. [Factory Views](../../../src/BusinessForge.Studio/src/features/factory-views/FactoryViewsInventory.tsx) is a 14-item inventory, not 14 live routes. [Guide](../../../src/BusinessForge.Studio/src/features/guide/UserGuideWorkbench.tsx) is a separate 3D/local-document surface. | Catalog conditional; inventory prototype; guide observed in unstaged work |
| Generated application | [FrontendGeneration](../../../src/BusinessForge.Engine/Generation/Emitters/FrontendGeneration.cs) renders [QueryShell](../../../src/BusinessForge.ModelGen/templates/frontend/QueryShell.tsx), approved projections, typed API client and explicit extension slots. Resource/list/detail contracts differ across manifests; create/edit depend on emitted routes and capability checks. Inline theme literals still exist. | Starter wired; broad admin dashboard/report/search/workflow runtime not demonstrated |
| MCP | [Engine stdio](../../../src/BusinessForge.Engine/Mcp/FactoryMcpServer.cs) lists four declared names but `tools/call` currently returns a registration-style placeholder for allowlisted names. Class methods and [typed adapter](../../../tools/BusinessForge.Mcp/FactoryTools.cs) are not proof of end-to-end host wiring. [FactoryApp](../../../tools/BusinessForge.Mcp/app/FactoryApp.tsx) has a host-style React sketch; [factory.html](../../../tools/BusinessForge.Mcp/app/factory.html) is not evidence of a served UI resource. | Partial transport / prototype app |

[Architecture scaffold rules](../../../architecture/rules/scaffold.json) verify directories, not execution; `.gitkeep` under workflow or code explorer is not a screen. [Task registry](../../../tasks/tasks.json) is a historical status record, not release evidence. The exact proposed/available navigation map is in [04](04-studio-information-architecture.md).


## Implementation follow-up — BusinessForge Studio visual system

The Studio presentation increment is now committed on main after the audit baseline:

- Added original SVG brand mark, wordmark, app icon/favicon, a typed SVG icon sprite and three empty-state illustrations.
- Added shared BrandLogo, Icon, Button, Badge, EmptyState, PageHeader, AppShell and ThemePicker presentation components. Existing Panel, StatusMessage and Tabs remain in use.
- Reworked Sign In, Overview, Projects and navigation composition. Existing Workbench, Entity Designer, Graph/ERD, Generation Explorer, Template Catalog and Factory Inventory remain feature-owned.
- Added light/dark/system theme tokens and local theme preference. No session or credential data is persisted.
- Existing typed API clients, auth/session lifetime, workspace scoping, project create flow, revision/generation gateways and role checks remain the business/API owners.

The shell and shared components use semantic tokens. Some legacy feature CSS still contains direct values and requires a separate token migration. The generated Template Catalog file remains generator-owned and was not retained as a hand-edited source.
