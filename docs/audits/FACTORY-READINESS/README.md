# BusinessForge — Factory Readiness & Reconciliation Report

**Repository**: `https://github.com/hieugc/businessforge.git`
**Branch**: `main`
**Starting Remote Baseline**: `99236a82b6a8a211f612b5181da6176ca1ad4cb4` (CI: [48606307247](https://github.com/hieugc/businessforge/actions/runs/48606307247))
**Cleanup Commit**: `23a83d4` (`chore(git): ignore debug screenshots and untrack temporary impl captures`)
**Overall Status**: `READY_WITH_LIMITATIONS` (P0 Customer Management standalone vertical slice `VERIFIED`; live multi-model LLM benchmarks `BLOCKED` pending API keys; OpenPencil frame comparison `BLOCKED` pending an open/exported document).

---

## 1. Baseline & Git Cleanup (`VERIFIED`)
- Debug cleanup committed at `23a83d4`: `.gitignore` ignores `artifacts/debug/`, `tests/output/debug/`, `playwright-report/`, and the 3 temporary captures (`impl-empty-1440-light.png`, `impl-detail-1440-light.png`, `impl-detail-390-dark.png`) which were removed from Git index while preserved locally on disk.
- Production assets remain tracked (`git ls-files src/BusinessForge.Studio/public/assets/`): `empty-no-task.png`, `empty-no-evidence.png`, `state-task-blocked.png`, `icons.svg`.
- Pre-existing user OpenPencil skill/doc edits (`.agents/skills/businessforge-{build,pipeline,spec}/SKILL.md`, `config/agent-pipeline/templates/frontend-spec.md`, `docs/guides/agent-pipeline.md`, `.agents/mcp_config.json.backup-pencil-*`) preserved untouched.

## 2. Task Registry & Capability Reconciliation (`VERIFIED`)
- `bash scripts/operations/task-status.sh summary`: `Total: 103 | TODO: 0 | IN_PROGRESS: 0 | BLOCKED: 0 | DONE: 103`.
- Reconciled [feature-inventory.md](../../specs/BF-APPLICATION-FACTORY-01/feature-inventory.md) (34 `BF-CAP-01..34` groups) and [studio-information-architecture.md](../../specs/BF-APPLICATION-FACTORY-01/studio-information-architecture.md):
  - **VERIFIED**: `BF-CAP-22` (MCP Phase 2 read-only), `BF-CAP-23` (Specification Factory), `BF-CAP-24` (Implementation Factory), `BF-CAP-25` (Agent Orchestration), `BF-CAP-28` (Checkpoints & Resume), `BF-CAP-30` (Security & RBAC), `BF-CAP-34` (P0 Customer Management Clean-Room E2E).
  - **IMPLEMENTED**: `BF-CAP-32` (Observability & Health), `BF-CAP-33` (CLI & Automation).
  - **PARTIAL**: `BF-CAP-01..21`, `BF-CAP-26..27`, `BF-CAP-29` (live LLM runs blocked pending API keys), `BF-CAP-31` (cloud deploy/restore rehearsal).
  - **PROTOTYPE**: `BF-CAP-14` (Generated App Designer visual editor).
- **UI Screen Inventory**:
  - **Implemented in `AppShell.tsx` / `WorkspaceDashboard.tsx`**: `overview`, `projects`, `workbench`, `entities`, `graph` (`FlowCanvas` / ERD), `generation`, `templates` (`TemplateCatalogPanel` / `ComponentCatalogPanel`), `factory`, `agent-workbench` (`SpecificationFactoryPanel` 11 views, `ImplementationFactoryPanel` 11 views, `AgentManagementPanel`), `agent-evaluation` (`AgentEvaluationPanel`), `operations` (`OperationsPanel`), `guide`.
  - **Proposed / Target-only**: dedicated `Workspaces` switcher (`ST-03`), `Users` admin UI (`ST-04`), `Repository Connections` (`ST-05`), `Generated App Designer` visual editor (`ST-14`).

## 3. Real Onboarding-to-Standalone Vertical Slice (`VERIFIED`)
- Fixed MSBuild stdout warning leakage in [cleanroom-accept.sh](../../../scripts/quality/cleanroom-accept.sh) (`-v:q` + JSON line filter) so `archive-verification.json` is valid JSON.
- Executed `node tests/E2E/p0-customer-management-e2e.cjs` on live disposable `postgres:17-alpine` + `ControlApi.dll` + Studio Vite + Chromium (`P0 END-TO-END ACCEPTANCE PASS!`):
  - **Project ID**: `customermgmt`
  - **Revision ID**: `612888bc-1773-4b06-b287-a3f86dd76a8e`
  - **Content SHA-256**: `99284203543d92d0c9794699407320d1d4f55cd01d4a77fda716d75254a3a7f7`
  - **Generation Job ID**: `92383663-0681-422e-9420-b7311d0e5d07`
  - **Worker Execution ID**: `e7157063-5656-43e3-9cba-c18367a4b774`
  - **Artifact ID**: `b8089ad7-1eb2-48b4-a2ee-13238d1273d2`
  - **ZIP SHA-256**: `9e91e4262cb4a77a4ce466e13f19b644237f3c92ed40d8405a6f4efdcb06c37e`
  - **Clean-room Run ID**: `p0-e2e-1796925163962` (`fileCount: 51`, `expandedBytes: 209601`)
  - **Database Instance**: `bf-p0-pg-1796925163962:bf_customer_app`
  - **Created Record ID**: `8c845480-02e4-45a7-907b-4c580401a06b` (`standaloneVerifiedWithoutStudio: true`)
  - **Receipt**: [acceptance-receipt.json](../../specs/BF-APPLICATION-FACTORY-01/evidence/p0-end-to-end/acceptance-receipt.json)

## 4. Build, Test, Security & MCP Results
- `bash scripts/quality/frontend-lint.sh`: **PASS**.
- `bash scripts/verify.sh`: **PASS** (`Source size check`: `566` files; `BusinessForge.Engine.Tests`: **81/81 PASS**; `BusinessForge.ControlApi.Tests`: **265/265 PASS**; `Studio tests`: **101/101 PASS**; Guide check: PASS).
- **Security**: `ProductionReadinessTests` (workspace isolation, Viewer/Editor/Admin RBAC, self-approval `409`), `LlmProviderClientTests` (fail-closed `MissingCredentials`), `CleanRoomArchive` (SHA-256, size, path traversal, ZIP bomb checks).
- **MCP Phase 2**: Antigravity host in current session did not expose `businessforge` in `<mcp_servers>`, so verified `dotnet src/BusinessForge.Engine/bin/Release/net10.0/BusinessForge.Engine.dll mcp` stdio fallback was invoked for all 8 tools on `projectId = "crm"` (`describe_project`, `list_project_tasks`, `get_spec`, `get_contract`, `get_artifact`, `get_project_status` returned real data; `get_task("BF-ONBOARDING-01")` and `get_dependencies("BF-ONBOARDING-01")` returned `TaskNotFound`/`DependencyNotFound` as expected since registry IDs use `F-01..` / `BF-FACTORY-*`).

## 5. Skills, Tools & Remaining Work
- **Skills Loaded**: `businessforge-pipeline`, `businessforge-build`, `businessforge-spec`.
- **Tools Invoked**: Terminal/Shell, Git, `gh` CLI, BusinessForge MCP v2.0.0 stdio fallback, Playwright Chromium, Docker `postgres:17-alpine`, `dotnet` Release build/test, `pnpm` / Vite.
- **Blocked / Missing Credentials**:
  1. Groq live multi-model LLM benchmark (`GROQ_API_KEY` absent; Gemini `gemini-3.5-flash-lite` 15/15 live benchmark **PASS** at [LIVE-LLM-BENCHMARK](../LIVE-LLM-BENCHMARK/README.md)).
  2. OpenPencil visual frame comparison (`open-pencil-desktop` has no open document / no reviewed export in repo).
- **Next Remaining Work Items** (beyond `tasks.json` `open: 0`):
  1. Export `GROQ_API_KEY` and execute the 5-scenario live Groq + Skill effectiveness comparison against Gemini.
  2. Create & export reviewed OpenPencil `1440×900` / `390×844` frames for `Implementation Factory → Task Detail` and complete Viewer UI E2E case in `impl-task-detail-e2e.cjs`.

## 6. Multi-Profile Factory Acceptance — CRM, HRM, Inventory (`VERIFIED` with noted headless OIDC limitation)
- **Reusable Structural Verification**: Added `StructuralTestEmitter` (`emit-structural` in `tools/BusinessForge.TestGen`), wired into `ScaffoldSupport.RunGeneratedDomainTests` (`verify == true`) and `ApplicationStarterGenerationExecutor` (`skipped == 0` fail-closed guard). `StructuralTestGenTests` (`crm`, `hrm`, `inventory`): **3/3 PASS**.
- **Full Verification**: `bash scripts/quality/frontend-lint.sh` **PASS**; `bash scripts/verify.sh` **PASS** (`569` source files; `BusinessForge.Engine.Tests`: **84/84 PASS**; `Studio tests`: **101/101 PASS**; Guide check: PASS).
- **Multi-Profile Clean-Room E2E** (`node tests/E2E/multi-profile-acceptance-e2e.cjs`, `candidateSha`: `e9e630feebba8493abced96e8baffc672a86a4f9`, summary at [summary.json](../../specs/BF-APPLICATION-FACTORY-01/evidence/multi-profile/summary.json)):
  - **CRM** (`crm`): `revisionId`: `cbe6f465-f423-492d-9798-332ad95ddf33`, `zipSha256`: `3429c740ca122513d08e490bfe18e2bc361113d17bec2090bc82a53a4137004b`, `structuralTestsPassed`: **7**, PostgreSQL 17 `Contact.LeadId` `setNull` verified, `LEAD_AMOUNT_MIN` (`-1` rejected, `0` accepted) verified in `DomainTests`, `GET /api/leads` unauthenticated `401` verified, standalone UI rendered without Studio (**Limitation**: live OIDC JWT `GET /api/leads` `200`/`403` blocked in headless macOS session by Keychain GUI prompt on `dotnet dev-certs https --export-path`).
  - **HRM** (`hrm`): `revisionId`: `c3fa76e0-e39d-48ba-8f39-99fcf20567c3`, `zipSha256`: `626ac3f06aadad0c76c6c4be801d51df2d2e080ea94f85adfe0468dda81474ae`, `structuralTestsPassed`: **5**, PostgreSQL 17 `LeaveRequest.EmployeeId` FK + `ON DELETE RESTRICT` verified, standalone UI rendered without Studio.
  - **Inventory** (`inventory`): `revisionId`: `ba4ebd62-b0ea-473a-9777-28af116e41cb`, `zipSha256`: `14cb8565f608397df0b70f7ee7773fc2bf3112267e49d34a2482197a12ef66a4`, `structuralTestsPassed`: **5**, PostgreSQL 17 `Product.Sku` unique index + `StockItem.ProductId` FK + `ON DELETE RESTRICT` + `Price` `decimal(18,2)` (`12.34`) verified, standalone UI rendered without Studio.
