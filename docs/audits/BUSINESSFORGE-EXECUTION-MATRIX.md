# BusinessForge — Master Execution Matrix (`HEAD` candidate)

**Base Commit:** `4bd05001b591fe3809bcdc786d35ea7c477462ef` (+ local Phase 01–09 completion changes)

## Phase-by-Phase Completion Summary

| Phase | Scope | Status | Verification Evidence |
|---|---|---|---|
| **Phase 00** | Registry, 5 DRAFT specs, Matrix & Triage | **VERIFIED** | `bf-pipeline.sh triage` (`123` tasks: `121 DONE`, `2 BLOCKED`); 5 spec bundles (`checkedFiles: 7, errors: []`) |
| **Phase 01** | Workspace membership filtering, Postgres Auth/Ops/RepoBinding, scoped `ToolPermissionPolicy` rate-limit | **VERIFIED** | `ControlApiAdminPostgresStore.ListAuthorizedWorkspacesAsync`, `ControlApiOpsAndRepoPostgresStore`, `20261218120000_AddOpsToolsAndMemoryTables.cs`, `SecurityHardeningExtensions` scoped rate limit |
| **Phase 02** | Shared pinned MCP/Generation (`profile` + `options` + `revision`), all 8 MCP read tools + write tools + Studio `MCP-01` UI | **VERIFIED** | `McpHostEndpoints.cs`, `McpHostView.tsx` (`projectId`, `taskId`, `specId`, role gating), `McpHostEndpointsTests` PASS |
| **Phase 03** | Flow loops (`while`/`doWhile` 0/1/multi-iter), `parallel`/`join`, `retry`/`timeout`/`cancellation` parity | **VERIFIED** | `FlowSimulator.cs`, `AsyncFlowMapper.cs`, `AsyncPipelineExecutor.cs`, `FlowLoopAndParallelTests` 2/2 PASS |
| **Phase 04** | App Designer (`AP-01..08`) -> Generated React (`layouts`, `pages`, `dashboardWidgets`, `tableColumns`, `uiTheme.css`) | **VERIFIED** | `FrontendGeneration.cs`, `FrontendUiDesignEmissionTests` + `P2ExpansionTests` 11/11 PASS |
| **Phase 05** | Studio 43 IDs / 48 surfaces, URL deep-linking (`useDashboardHashSync.ts`), 1440/390 Playwright | **VERIFIED** | `studio-tests.sh` 107/107 PASS, `studio-rem-screens-browser.cjs` PASS (1440/390), `verify.sh` 24/24 reflow PASS |
| **Phase 06** | 6 Reference Domains (`crm`, `hrm`, `inventory`, `erp`, `ecommerce`, `cad`) | **VERIFIED** | `P2ExpansionTests` (6 domains + 14 factory views), `multi-profile-acceptance-e2e.cjs` (CRM/HRM/Inventory isolated PG17 + Chromium) |
| **Phase 07** | 2 Architecture Profiles, Plugin ABI, 14 self-hosted internal factory views | **VERIFIED** | `P2ExpansionTests` (`Internal_14_Factory_Views_Compile_And_Generate_Standalone_Application`, `Two_Architecture_Profiles_And_External_Plugin_Abi_Generate_Distinct_Outputs`) |
| **Phase 08** | Spec/Impl Factory, Skills/Tools/Memory, `REM-EVAL-02` & `REM-GH-01` | **PARTIAL / BLOCKED** | Gemini `15/15` verified; `hieugc/businessforge-target-test` verified (`cb99543fe1a7f435eee90ac02ec8ea177976b86c`). `GROQ_API_KEY` & GitHub App PEM/AppId remain `UNSET` (`BLOCKED`) |
| **Phase 09** | Full `verify.sh`, clean-room acceptance, commit & remote CI | **IN_PROGRESS** | Running `verify.sh` + clean-room + commit/push/CI |

## External Blockers (Unmocked)
1. **`REM-EVAL-02` (`BLOCKED`)**: `GROQ_API_KEY` (and `OPENAI_API_KEY` / `ANTHROPIC_API_KEY`) `UNSET` in shell environment. Gemini `15/15` verified.
2. **`REM-GH-01` (`BLOCKED` on GitHub App PEM)**: Target repo `hieugc/businessforge-target-test` created & verified; `GITHUB_APP_ID`, `GITHUB_APP_PRIVATE_KEY`, `GITHUB_INSTALLATION_ID` `UNSET`.

## 2026-12-19 Audit Reconciliation (`4ab3716` + Local Checkout)

- **Registry Reconciliation (`tasks/tasks.json`)**: `121` historical `DONE` preserved, `2` external `BLOCKED` (`REM-EVAL-02`, `REM-GH-01`), and `12` verified follow-up `TODO` tasks tracked (`REM-DB-02`, `REM-RL-02`, `REM-ONB-01`, `REM-GD-02`, `REM-FLOW-02`, `REM-AW-01`, `REM-MCP-02`, `REM-UI-02`, `REM-UI-03`, `REM-STAGE-01`, `REM-EVAL-03`, `REM-P2-01`).
- **Local Checkout Note**: `BusinessIrCompiler.cs` already includes `UiDesign` locally; `EntityDesigner`, `LifecycleDesignerView`, `AppDesignerHubView`, and `FlowEditorDialog` now include full-screen workspace parity locally, while the remaining P0/P1/P2 gaps above remain open in `tasks/tasks.json`.
- **5 DRAFT Specs**: `BF-DESIGN-TOOLS-01`, `BF-GENERATED-APP-DESIGNER-01`, `BF-OPS-AGENT-REGISTRY-01`, `BF-RELEASE-01`, `BF-WORKSPACE-ADMIN-01`.
- **11 Historical `entryInSnapshot=false` Entries**: Preserved in `tasks/tasks.json` (`D-02`, `BE-03`, `BE-06`, `AR-01`, `AR-02`, `FE-01`, `ST-01`, `ST-03`, `ST-04`, `ST-06`, `T-05`) with current code located under `BusinessForge.ModelGen`, `BusinessForge.Studio/src/features/*`, and `tests/`.
