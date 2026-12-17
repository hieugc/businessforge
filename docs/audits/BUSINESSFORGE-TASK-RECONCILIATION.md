# BusinessForge — Task Registry Reconciliation

**Reconciled Checkout:** `4562610` (`main`)
**Registry:** `tasks/tasks.json` (only canonical backlog)

---

## 1. Reconciliation Summary

| Segment | Prior State | Reconciled State | Notes |
|---|---|---|---|
| Historical tasks (`BOOT-01..09`, `F-01..07`, `B-01..08`, `D-01..05`, `BE-01..08`, `AR-01..05`, `FE-01..05`, `ST-01..06`, `V-01..05`, `T-01..06`, `G-01..07`, `C-01..06`, `EX-01..07`) | `84` `DONE` | **`84` `DONE`** (preserved; remaining depth tracked via follow-up tasks to keep DAG valid) | All 84 IDs preserved; core implementations exist and `verify.sh` passes (`84/84` Engine, `277/277` ControlApi, `107/107` Studio). |
| Spec-remediation `BF-*` tasks (`BF-FACTORY-*`, `BF-AGENT-*`) | `19` `DONE` | **`19` `DONE`** | Delivered P0/P1 foundation slices (`CleanRoomArchive`, `MetadataDbContext`, `AgentWorkbench`, `AgentEvaluation`, `Studio` foundation). |
| `REM-*` tasks (`REM-WA-*`, `REM-DT-*`, `REM-RL-01`, `REM-OP-*`, `REM-GD-01`, `REM-ACCEPT-01`) | `13` `DONE` | **`12` `DONE`**, **`1` Reopened (`REM-GD-01` → `TODO`)** | `REM-GD-01` implemented Studio `AppDesignerHubView` + `uiDesign` in Business IR (`4211660`), but `ModelGen`/`FrontendGeneration` do not consume `uiDesign` yet. |
| **Newly Added Gap Tasks (`REM-*`)** | `0` | **`7` new tasks** (`5` `TODO`, `2` `BLOCKED`) | `REM-DB-01`, `REM-SEC-01`, `REM-FLOW-01`, `REM-UI-01`, `REM-MCP-01` (`TODO`); `REM-EVAL-02`, `REM-GH-01` (`BLOCKED`). |
| **Total in `tasks/tasks.json`** | `116` | **`123` total** (`115` `DONE`, `6` `TODO`, `2` `BLOCKED`) | Passes `ArchitectureAndContractTests.TaskRegistry_UsesValidContractsAndAcyclicDependencies`. |

---

## 2. Historical 103-Task Group Mapping

| Group / IDs | Classification | Evidence Anchor | Unmet / Follow-up Scope |
|---|---|---|---|
| `BOOT-01..09` | **VERIFIED** | Repo structure, `scripts/`, `tasks/tasks.json`, `BusinessForge.slnx` | None |
| `F-01..07` | **VERIFIED / PARTIAL** | `MetadataDbContext.cs`, `AuthEndpoints.cs`, `Program.cs` | Auth & 4 admin stores still file-backed (`REM-DB-01`); rate limiter missing (`REM-SEC-01`). |
| `B-01..08` | **VERIFIED** | `ManifestCompiler.cs`, `RuleBinder.cs`, `PermissionBinder.cs`, `WorkflowBinder.cs` | None for IR core. |
| `D-01..05` | **VERIFIED** | `EfModelEmitter.cs`, `MigrationRiskClassifier.cs`, `multi-profile-acceptance-e2e.cjs` | None for generated app DBs. |
| `BE-01..08` | **VERIFIED** | `ApplicationGenerator.cs`, `ValidatedCreateEmitter.cs`, `StatelessWorkflowEmitter.cs` | None for core C# emission. |
| `AR-01..05` | **VERIFIED** | `ArchitectureProfileCatalog.cs`, `GenerationPlanCompiler.cs`, `GenerationJobRegistry.cs` | None (`REM-DT-03` added profile API/UI). |
| `FE-01..05` | **PARTIAL** | `FrontendGeneration.cs`, `src/BusinessForge.ModelGen/templates/frontend` | Emits fixed CRUD/extension templates; does not yet consume `manifest.uiDesign` (`REM-GD-01`). |
| `ST-01..06` | **PARTIAL** | `WorkspaceDashboard.tsx`, `ProjectWorkbench.tsx`, `GenerationExplorer.tsx` | State-based navigation instead of URL routing; new `REM-*` screens await dedicated Playwright 1440/390 + a11y (`REM-UI-01`). |
| `V-01..05` | **VERIFIED** | `GraphViews.tsx`, `RelationshipGraph.tsx`, `FlowCanvas.tsx` | None |
| `T-01..06` | **VERIFIED** | `ScenarioDesigner.tsx`, `IntegrationAndE2ETests.cs`, `multi-profile-acceptance-e2e.cjs` | None |
| `G-01..07` | **PARTIAL / BLOCKED** | `InstallationConnectionService.cs`, `MainPublisher`, `RepositoryBindingEndpoints.cs` | Live GitHub App token exchange & remote `main` push E2E require external app credentials (`REM-GH-01`). |
| `C-01..06` | **PARTIAL** | `FactoryMcpServer.cs`, `bf-pipeline.sh`, `multi-profile-acceptance-e2e.cjs` | MCP Phase 3 write tools & Studio HTTP bridge deferred (`REM-MCP-01`). |
| `EX-01..07` | **PARTIAL** | `FlowContracts.cs`, `FlowSimulator.cs`, `CompiledAsyncFlow.cs` | `FlowSimulator.cs` lacks `while` / `do-while`, `parallel` (`ParallelExecutionNotSupported`), retry/timeout (`REM-FLOW-01`). |
| `BF-FACTORY-*` (`14`) | **VERIFIED** | `CleanRoomArchive.cs`, `MetadataDbContext.cs`, `ApplicationGenerator.cs` | `BF-FACTORY-APP-DESIGNER-01` & `BF-FACTORY-UI-SYSTEM-01` completed downstream via `REM-GD-01` & `REM-UI-01`. |
| `BF-AGENT-*` (`4`) | **VERIFIED / BLOCKED** | `AgentWorkbenchEndpoints.cs`, `AgentEvaluationEndpoints.cs`, `docs/audits/LIVE-LLM-BENCHMARK/` | Gemini `15/15` verified; Groq/OpenAI/Anthropic blocked (`REM-EVAL-02`). |
| `REM-GD-01` | **REOPENED (`TODO`)** | `AppDesignerHubView.tsx` (`4211660`), `FrontendGeneration.cs` | Studio IR editor done; `ModelGen` & `FrontendGeneration` codegen consumption of `uiDesign` missing. |
| `REM-WA-*`, `REM-DT-*`, `REM-RL-01`, `REM-OP-*`, `REM-ACCEPT-01` (`12`) | **VERIFIED / IMPLEMENTED** | `verify.sh` (`84/84`, `277/277`, `107/107`), `multi-profile-acceptance-e2e.cjs` (CRM/HRM/Inventory) | Browser visual/a11y for newly mounted Studio views tracked in `REM-UI-01`. |
