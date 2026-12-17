# BusinessForge — Gap Analysis (Source-Verified)

**Checkout:** `4562610` (`main`)

## P0 Gaps (Required for Production Application Factory)

1. **`REM-DB-01` — File-Backed Auth & Admin Stores Not in PostgreSQL**
   - **Source:** `src/BusinessForge.ControlApi/Auth/Services/{FileUserStore,FileUserPasswordStore,FileWorkspaceMembershipStore}.cs` and `src/BusinessForge.Infrastructure/Persistence/Projects/{WorkspaceDirectory,ProjectRelease,OpsRegistry,ProjectRepositoryBinding}Store.cs`.
   - **Gap:** While core factory tables live in `MetadataDbContext.cs:8-21`, these 7 stores read/write local JSON files under `workspaceRoot`. Multi-instance scaling, transactional integrity, and unified DB backup/restore require migrating them to PostgreSQL via EF Core.
2. **`REM-SEC-01` — ControlApi Rate Limiting Middleware Not Wired**
   - **Source:** `src/BusinessForge.ControlApi/Persistence/Models/OperationsModels.cs:39` defines `ToolPermissionPolicy.RateLimitPerMinute`, but `git grep -n "AddRateLimiter\|UseRateLimiter" src/BusinessForge.ControlApi/` returns 0 matches.
   - **Gap:** Production API endpoints lack ASP.NET Core rate-limiting enforcement.

## P1 Gaps (Complete Product, Flow, & Studio Workflows)

3. **`REM-GD-01` (Reopened) — `uiDesign` Metadata Ignored by `ModelGen` & `FrontendGeneration`**
   - **Source:** `src/BusinessForge.Studio/src/features/generation/AppDesignerHubView.tsx` writes `manifest.uiDesign`, but `git grep -n "uiDesign\|UiDesign" src/BusinessForge.ModelGen/ src/BusinessForge.Engine/` returns 0 matches.
   - **Gap:** `FrontendGeneration.EmitFrontend()` (`src/BusinessForge.Engine/Generation/Emitters/FrontendGeneration.cs`) does not consume `uiDesign` pages, layouts, form fields, table columns, dashboard widgets, or theme tokens.
4. **`REM-FLOW-01` — Flow Engine Missing Loops, Parallel Execution, & Retry/Timeout**
   - **Source:** `src/BusinessForge.ModelGen/Execution/FlowSimulation/FlowSimulator.cs:38-89`.
   - **Gap:** Only `start`, `end`, `if` (boolean), `switch`, and callable fixtures execute; `parallel` explicitly returns `ParallelExecutionNotSupported`, and `while`/`do-while`/retry/timeout operators are unimplemented.
5. **`REM-UI-01` — Studio URL Routing & Dedicated Playwright/a11y for `REM-*` Views**
   - **Source:** `src/BusinessForge.Studio/src/app/shell/WorkspaceDashboard.tsx:47` & `docs/specs/BF-STUDIO-UI-01/support-adoption-mapping.md`.
   - **Gap:** Studio navigation uses React state (no URL deep-linking); `ST-03`, `ST-04`, `ST-05`, `ST-11`, `ST-13`, `ST-14`/`AP-01..08`, `ST-21`, `ST-24`, `AW-06..08` are implemented and unit-tested, but still lack 1440×900 & 390×844 Playwright + a11y captures and mapping table updates.
6. **`REM-EVAL-02` (`BLOCKED`) — Live Multi-Model LLM Benchmark & Cross-Model Resume**
   - **Source:** `src/BusinessForge.ControlApi/Services/LlmProviderClient.cs`, `docs/audits/LIVE-LLM-BENCHMARK/`.
   - **Gap:** Gemini (`15/15`) is verified; `GROQ_API_KEY`, `OPENAI_API_KEY`, and `ANTHROPIC_API_KEY` are absent in the local environment.

## P2 Gaps (Ecosystem & External Integrations)

7. **`REM-MCP-01` — MCP Phase 3 Write Tools & Studio Host Bridge (`MCP-01`)**
   - **Source:** `src/BusinessForge.Engine/Mcp/FactoryMcpServer.cs:79-123`.
   - **Gap:** Read-only stdio tools are verified, but Phase 3 write/approval MCP tools and Studio's authenticated HTTP-to-MCP bridge (`MCP-01`) are not implemented.
8. **`REM-GH-01` (`BLOCKED`) — Live GitHub App Installation & Protected `main` Publication E2E**
   - **Source:** `src/BusinessForge.ControlApi/GitHub/InstallationConnectionService.cs`.
   - **Gap:** Requires live GitHub App credentials and branch-protected remote repository for end-to-end verification.
