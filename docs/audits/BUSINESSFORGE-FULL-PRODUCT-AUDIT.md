# BusinessForge — Full Product Audit (Graphify-Verified)

**Audit Date:** 2026-12-18
**Audited Checkout:** `4562610` (`main`, local unpushed; untouched external file: `tests/E2E/studio-support-projects.cjs`)
**Graphify Index:** Updated locally from `4562610` (`11,667` nodes, `25,900` edges, `732` communities across `1,349` extracted files; prior GitHub snapshot `de5d9b89cfea` had `7,588` nodes / `19,516` edges and was stale by 20 commits).

---

## 1. Executive Summary

BusinessForge has a **working end-to-end Application Factory core** capable of compiling Business IR (`BusinessIrCompiler`), generating standalone .NET 10 / EF Core / PostgreSQL / React + Vite applications (`ApplicationGenerator`), exporting deterministic ZIP artifacts, and passing clean-room isolated PostgreSQL 17 + Chromium E2E acceptance for **CRM (7 tests)**, **HRM (5 tests)**, and **Inventory (5 tests)** (`tests/E2E/multi-profile-acceptance-e2e.cjs`).

However, the product is **not yet 100% production-complete**. Five real engineering gaps and three external blockers remain:
1. **Persistence Split:** Core jobs, revisions, approvals, and agent workbench tables live in PostgreSQL (`MetadataDbContext.cs`), while 7 auth/admin/ops stores (`FileUserStore`, `FileUserPasswordStore`, `FileWorkspaceMembershipStore`, `WorkspaceDirectoryStore`, `ProjectReleaseStore`, `OpsRegistryStore`, `ProjectRepositoryBindingStore`) remain file-backed JSON stores.
2. **Generated App Designer Codegen Gap (`ST-14` / `AP-01..08`):** `AppDesignerHubView.tsx` edits `manifest.uiDesign` in Business IR, but `ModelGen` and `FrontendGeneration.EmitFrontend()` do not consume `uiDesign` yet.
3. **Flow Engine Loop & Resilience Gap (`BF-CAP-09`):** `FlowSimulator.cs` supports `start`, `end`, `if` (boolean), `switch`, and callable fixtures, but returns `ParallelExecutionNotSupported` for `parallel` and lacks `while` / `do-while` / retry / timeout execution.
4. **ControlApi Rate Limiting & Studio URL Routing:** `ToolPermissionPolicy.RateLimitPerMinute` is stored in DB, but ASP.NET Core `AddRateLimiter` / `UseRateLimiter` is not wired in `Program.cs`. Studio uses React state rather than URL routing, and the newer `REM-*` Studio screens lack dedicated Playwright visual/a11y runs in `support-adoption-mapping.md`.
5. **External / Phase-3 Blockers:** `GROQ_API_KEY` (and OpenAI/Anthropic keys) for live multi-model benchmarks (`Gemini` `15/15` is verified), MCP Phase 3 write/Studio bridge (`MCP-01`), and live GitHub App installation/remote `main` push E2E.

---

## 2. Layer-by-Layer Audit

### A. Backend (`BusinessForge.ControlApi`, `Engine`, `ModelGen`, `Application`, `Domain`, `Infrastructure`)
| Area | Graphify & Source Anchors | Status | Findings |
|---|---|---|---|
| API Composition & Auth | `src/BusinessForge.ControlApi/Composition/ControlApiRoutes.cs:10-28`, `Auth/Endpoints/AuthEndpoints.cs:7` | **VERIFIED** | 13 route groups wired (`System`, `Generation`, `Session`, `Project`, `RepositoryBinding`, `Release`, `OpsRegistry`, `AcceptanceCase`, `AgentWorkbench`, `AgentEvaluation`, `OperationsEcosystem`, `User`, `Workspace`, `TemplateCatalog`). |
| Business IR & Generation | `src/BusinessForge.ModelGen/IR/GenerationPlanCompiler.cs:26-247`, `src/BusinessForge.Engine/Generation/ApplicationGenerator.cs:20-363` | **VERIFIED** | Deterministic `GenerationPlan`, `EfModelEmitter`, `ValidatorEmitter`, `StatelessWorkflowEmitter`, `FrontendGeneration`, `CleanRoomArchive`. |
| Flow Engine | `src/BusinessForge.ModelGen/IR/Flows/FlowContracts.cs:3-17`, `src/BusinessForge.ModelGen/Execution/FlowSimulation/FlowSimulator.cs:8-90` | **PARTIAL** | Supports `start`, `end`, `if`, `switch`, callables; `parallel` returns `ParallelExecutionNotSupported`; no `while` / `do-while` / retry / timeout. |
| Agent Workbench & Eval | `src/BusinessForge.ControlApi/Endpoints/AgentWorkbenchEndpoints.cs:19`, `AgentEvaluationEndpoints.cs:38`, `Services/LlmProviderClient.cs:8-51` | **PARTIAL** | Spec/Impl/Agent/Eval CRUD + transitions verified (`277/277` `ControlApi.Tests`); Gemini live benchmark `15/15` PASS; Groq/OpenAI/Anthropic `BLOCKED` (missing keys). |
| Observability & Security | `src/BusinessForge.ControlApi/Program.cs:170`, `Persistence/Models/OperationsModels.cs:39` | **PARTIAL** | OpenTelemetry `1.15.3` wired in `Program.cs:170`; `AddRateLimiter`/`UseRateLimiter` absent in `ControlApi`. |
| MCP Server | `src/BusinessForge.Engine/Mcp/FactoryMcpServer.cs:79-123` | **PARTIAL** | Phase 2 read-only stdio (`describe_project`, `list_project_tasks`, `get_task`, `get_spec`, `get_dependencies`, `get_contract`, `get_artifact`, `get_project_status`) + `run_generation`; Phase 3 write tools & Studio HTTP bridge absent. |

### B. Database & Persistence
| Store / Context | Source Anchor | Backing Store | Status |
|---|---|---|---|
| `MetadataDbContext` | `src/BusinessForge.ControlApi/Persistence/MetadataDbContext.cs:6-23` | PostgreSQL 17 (EF Core) | **VERIFIED** (`14` DbSets: jobs, executions, artifacts, revisions, approvals, spec/impl tasks, agents, evals, events, checkpoints, tool policies). |
| Auth & Membership | `src/BusinessForge.ControlApi/Auth/Services/FileUserStore.cs`, `FileUserPasswordStore.cs`, `FileWorkspaceMembershipStore.cs` | Local JSON files | **PARTIAL** (needs PostgreSQL migration for multi-instance production). |
| Workspace / Release / Ops / Repo | `src/BusinessForge.Infrastructure/Persistence/Projects/{WorkspaceDirectory,ProjectRelease,OpsRegistry,ProjectRepositoryBinding}Store.cs` | Local JSON files (`workspaceRoot`) | **PARTIAL** (functional for single-host local Studio, needs PostgreSQL migration). |
| Generated App DB | `ApplicationGenerator.cs` + `multi-profile-acceptance-e2e.cjs` | Independent PostgreSQL 17 per generated app | **VERIFIED** (CRM, HRM, Inventory schemas/FKs/unique constraints migrated and tested independently). |

### C. Frontend Studio (`src/BusinessForge.Studio`) & 48 Support Surfaces
- **Build & Unit Tests:** `tsc --noEmit && vite build` PASS; `studio-tests.sh` **107/107 PASS** + **1/1 PASS**; `frontend-lint.sh` PASS (no `shared/ui` duplication growth, `studio-boundaries` clean).
- **Mounted & Verified Surfaces (`26/48` prior + `12` newly mounted via `REM-*`):**
  - Core `ST-01`, `ST-02`, `ST-06..10`, `ST-12` (partial operators), `ST-15..20`, `ST-22..25`, `AW-01..05`, `AW-09..10`, `AUTH-01`, `DLG-01`, `COMP-LIB`: **VERIFIED / PARTIAL**.
  - Newly mounted in `REM-*` (`ST-03` `WorkspacesView`, `ST-04` `UsersAdminView`, `ST-05` `RepositoryConnectionsView`, `ST-11` `LifecycleDesignerView`, `ST-12` nav entry, `ST-13` `ArchitectureProfilesView`, `ST-14`/`AP-01..08` `AppDesignerHubView`, `ST-21` `ReleasesView`, `ST-24`/`AW-06..08` `OpsRegistryView`): **IMPLEMENTED** (build + unit tests pass; dedicated Playwright 1440/390 + a11y + `support-adoption-mapping.md` reconciliation still `NOTRUN`).
  - `MCP-01` & `APP-01` visual: **BLOCKED / NOTRUN** (`APP-01` runtime clean-room **PASS**).
  - **Routing Gap:** `WorkspaceDashboard.tsx` / `App.tsx` use state-based navigation rather than URL deep-linking routes.

### D. Generated Frontend & Full-Stack Clean-Room Integration
- **Clean-room E2E (`tests/E2E/multi-profile-acceptance-e2e.cjs`):** Executed on `4562610` against isolated PostgreSQL 17 containers and headless Chromium:
  - **CRM:** PASS (`7` tests, ZIP `3236f5e37861`)
  - **HRM:** PASS (`5` tests, ZIP `e3225ca12dcd`)
  - **Inventory:** PASS (`5` tests, ZIP `01841bf9b8b1`)
- **Remaining Codegen Gap:** `FrontendGeneration.EmitFrontend()` (`src/BusinessForge.Engine/Generation/Emitters/FrontendGeneration.cs:31-167`) generates fixed resource/CRUD/extension templates and does not yet consume `manifest.uiDesign` (`AP-01..08`).

---

## 3. Capability Group Classification Summary (34 Groups)

- **VERIFIED (8):** `BF-CAP-12` (Backend Generator core), `BF-CAP-13` (Frontend Generator core), `BF-CAP-22` (MCP Phase 2 read-only), `BF-CAP-23` (Spec Factory), `BF-CAP-24` (Impl Factory), `BF-CAP-25` (Agent Orchestration), `BF-CAP-28` (Checkpoints/Context), `BF-CAP-30` (Security & Audit baseline), `BF-CAP-34` (Clean-room CRM/HRM/Inventory) — *(9 groups including `BF-CAP-34`, or 8 without counting `BF-CAP-30` partial rate-limit; conservatively **8 VERIFIED**, **23 PARTIAL**, **1 PROTOTYPE** -> wait: `BF-CAP-14` upgraded from PROTOTYPE to **IMPLEMENTED/PARTIAL**, **2 BLOCKED/PARTIAL** external keys/GitHub).*
  - Exact breakdown across all 34 `BF-CAP-01..34`:
    - **VERIFIED:** `8` (`BF-CAP-22` Phase 2, `BF-CAP-23`, `BF-CAP-24`, `BF-CAP-25`, `BF-CAP-28`, `BF-CAP-30` auth/tenant isolation, `BF-CAP-33` CLI/pipeline, `BF-CAP-34` 3-profile clean-room).
    - **IMPLEMENTED (awaiting E2E/visual receipt):** `5` (`BF-CAP-10` profiles, `BF-CAP-26` skills registry, `BF-CAP-27` tools registry, `BF-CAP-31` release console/health, `BF-CAP-32` observability).
    - **PARTIAL:** `19` (`BF-CAP-01..09`, `BF-CAP-11..20`).
    - **BLOCKED (external credentials/app):** `2` (`BF-CAP-21` live GitHub App, `BF-CAP-29` Groq/OpenAI/Anthropic live benchmark; Gemini verified).
    - **PROTOTYPE / DOCUMENTED_ONLY / MISSING:** `0` (all 34 groups now have concrete source implementations).
