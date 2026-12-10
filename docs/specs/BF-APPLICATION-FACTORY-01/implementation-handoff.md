# Coding Agent Vertical-Slice Task Breakdown & Handoff Prompts

Historical handoff for the previous master-spec revision. Use the [current dependency plan](implementation-plan.md) and [task registry](../../../tasks/tasks.json) for new claims and verification. Preserve these prompts as design history.

Each task below is a self-contained vertical slice following `bf-pipeline.sh` (Gate 1 → Approval → Gate 2).

## Slice Matrix

| Task ID | Objective | Dependencies | Allowed Files (Primary) | Verify Command |
|---|---|---|---|---|
| `FAC-T01` | Onboarding Wizard UI (`Quick Start` + `Advanced`) | None | `Studio/src/features/onboarding/*`, `app/shell/WorkspaceDashboard.tsx` | `studio-tests.sh` |
| `FAC-T02` | Visual Feature & Query/Command Editor | `FAC-T01` | `Studio/src/features/business-definition/*` | `studio-tests.sh workbench` |
| `FAC-T03` | Flow Expression Typed Evaluator & Loop Guard | None | `ModelGen/Execution/*`, `Engine.Tests/*` | `dotnet test tests/BusinessForge.Engine.Tests` |
| `FAC-T04` | Flow Parallel Join Runtime & Simulation Trace | `FAC-T03` | `Engine/Generation/ExecutionGraph.cs`, `ModelGen/Execution/*` | `dotnet test tests/BusinessForge.Engine.Tests` |
| `FAC-T05` | Wire `BE-08` Validators into Live Generator | None | `Engine/Generation/ApplicationGenerator.cs`, `Emitters/ValidatorEmitter.cs` | `dotnet test tests/BusinessForge.Engine.Tests` |
| `FAC-T06` | Enforce `AR-04` Architecture Gate in Worker Packaging | `FAC-T05` | `ControlApi/Workers/ApplicationStarterGenerationExecutor.cs` | `dotnet test tests/BusinessForge.ControlApi.Tests` |
| `FAC-T07` | Database-Only Discovery & Pinned Retry | `FAC-T06` | `Infrastructure/Persistence/Projects/ProjectRegistry.cs`, `ControlApi/Endpoints/GenerationEndpoints.cs` | `dotnet test tests/BusinessForge.ControlApi.Tests` |
| `FAC-T08` | Generated `FE-04` Capability Nav & Workflow Actions | `FAC-T05` | `ModelGen/templates/frontend/*` | `studio-tests.sh generated-app` |
| `FAC-T09` | Clean-Room ZIP Acceptance Harness (`CRM/HRM/Inventory`) | `FAC-T07`, `FAC-T08` | `tests/E2E/*`, `Engine.Tests/IntegrationAndE2ETests.cs` | `bash scripts/verify.sh` |
| `FAC-T10` | Studio Component Catalog UI & DataTable/Modal Primitives | None | `Studio/src/shared/ui/*`, `features/component-catalog/*` | `studio-tests.sh shared-ui` |

## Ready-to-Copy Implementation Handoff Prompts

### Prompt for `FAC-T05` (`BE-08` Live Validator Wiring)
> Read `docs/specs/BF-FACTORY-PIPELINE-01/README.md`, `AGENTS.md`, and run `bash scripts/bf-pipeline.sh triage`. Initialize task `FAC-T05` (`--kind backend`), inspect `src/BusinessForge.Engine/Generation/ApplicationGenerator.cs` and `src/BusinessForge.ModelGen/Emitters/ValidatorEmitter.cs`, reserve only those paths + `tests/BusinessForge.Engine.Tests/`. Send the approval packet first. After approval, write a RED test in `Engine.Tests` proving generated CRM/HRM/Inventory apps reject invalid rules via FluentValidation, wire `ValidatorEmitter` into `ApplicationGenerator`, run `bf-pipeline.sh run --check backend`, verify deterministic regeneration twice, and run `validate` + `release`.

### Prompt for `FAC-T06` (`AR-04` Architecture Conformance Gate in Worker)
> Read `docs/specs/BF-FACTORY-PIPELINE-01/README.md` and `src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs`. Initialize `FAC-T06` (`--kind backend`), add a RED test in `ControlApi.Tests` asserting an architecture violation blocks ZIP creation, wire `BusinessForge.ArchitectureAnalyzer` into starter verification, run `check backend`, `validate`, and `release`.

### Prompt for `FAC-T09` (`C-06` Clean-Room ZIP Acceptance)
> Read `docs/specs/BF-CLEANROOM-ACCEPTANCE-01/README.md` and `docs/specs/factory-acceptance.md`. Initialize `FAC-T09` (`--kind fullstack`), implement an isolated clean-room runner extracting `generated-source.zip` to a temp dir outside the repo, restoring packages with `--locked-mode` / `--frozen-lockfile`, applying reviewed migrations to disposable PostgreSQL, running generated unit/integration/Playwright tests for CRM, HRM, and Inventory, and emitting per-project acceptance receipts.
