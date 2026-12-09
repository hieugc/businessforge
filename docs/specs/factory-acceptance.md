# Factory acceptance: Studio → ZIP → standalone runtime

**Draft.** The factory takes a versioned Business Definition and produces a standalone starter for a supported architecture profile. [CRM](BF-FACTORY-CRM/README.md), [HRM](BF-FACTORY-HRM/README.md) and [Inventory](BF-FACTORY-INVENTORY/README.md) are independent examples of this contract.

## Manifest-driven acceptance

For the Studio → ZIP path, the workspace database is the sole source for the project catalog, Business Definition revisions and any sample records selected for packaging. Studio lists the authorized workspace's projects through the Control API. Enqueue pins the selected database revision and seed snapshot (or an empty set) to the job. A retry consumes the same snapshots even if the database head has advanced. Engine may serialize them to temporary JSON for ModelGen and include them in the export. The compiler binds the definition into Business IR and compiles the GenerationPlan.

The generated application reads its operational records (for example Leads, Employees or StockItems) from its own database. Any packaged seed is optional initialization data. Repository JSON is available for explicit test setup or CLI diagnostics only. Evaluate the extracted application against independent, predeclared expectations.

A business operation requires a declaration and a supported adapter enabled by the selected options. Access also requires the appropriate grant and workspace scope. Entities alone supply model metadata. The existing Lead CRUD and AssignLead bindings contain CRM-specific checks. Treat these as adapter limits when assessing another input. [Lead CRUD binding](../../src/BusinessForge.Engine/Generation/Emitters/CrmLeadCrudBinding.cs) · [HTTP action binding](../../src/BusinessForge.Engine/Generation/Emitters/ActionHttpBindings.cs)

| Acceptance case | Expected result |
| --- | --- |
| Database-only discovery | With the same checkout, an empty workspace database yields an empty catalog. Insert a project and revision only in workspace A. Studio lists it for A, never B. With repository sample files absent or containing conflicting values, generation uses the database revision and selected seed records. A missing revision or database outage prevents enqueue and produces no new artifact. |
| Pinned retry | Enqueue revision A, then save revision B and change the sample rows before the worker runs. Both the original attempt and its retry must use the revision and seed digests pinned at enqueue. |
| New project ID | Store a fourth valid manifest in the workspace database, for example `library_demo` with `Book.Title`, through the same entry point and profile without changing engine code. Its IR, C# and TypeScript contain `Book.Title`. With no declared operation the UI exposes no callable Book action. Record model generation, ZIP export and standalone execution separately. |
| Changed revision | Add an optional `ShelfCode` field to Book in a second test revision. Its canonical digest changes and its generated model contains the field. The first revision's verified artifacts retain their original hashes. |
| Changed seed | Keep the revision, profile and options fixed and change only one synthetic row. On a fresh isolated database the expected row changes. Model, routes and grants remain identical. |
| Packaging | Apply R0–R5 below to each candidate. Model preview alone leaves ZIP and runtime checks pending. Record a blocked export when the worker lacks passing test evidence. |

## Authority and confirmed gaps

1. Product requirements: [original design §12](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/superpowers/specs/2026-11-21-businessforge-application-factory-design.md#12-definition-of-done-for-the-first-factory-slice), [business baseline](../architecture/business-baseline.md) and the exact versioned manifest. The manifests define only the behavior they declare.
2. Current implementation reviewed at `e3472238b411a993dc3f47c7dfef407c3a98e094`: [Control API composition](../../src/BusinessForge.ControlApi/Program.cs) uses the manifest-only worker unless the trusted starter executor is enabled, with metadata persistence configured. [Pinned generation options](../../src/BusinessForge.ControlApi/Persistence/PinnedGenerationOptions.cs) record effective Release settings, not custom HTTP-action selections.
3. [Starter worker](../../src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs) refuses inconsistent receipts and requires an executed passing suite with positive test count before it packages `generated-source.zip`. [Existing Engine tests](../../tests/BusinessForge.Engine.Tests/IntegrationAndE2ETests.cs) build and require `StarterVerified` for CRM; HRM/Inventory only prove narrower scaffold/inventory facts there. Those two manifests supply no rule examples. Until an appropriate generated verification path executes independently specified structural tests, record the Studio ZIP gate **Blocked**, not passed or skipped silently.
4. [Original business completion](../operations/acceptance.md) requires more than worker/build receipts. Studio mock coverage, an older passing CI and 84 registry DONE labels are not clean-room acceptance. CleanArchitecture and NSwag are references, not proof of using or supporting their entire feature sets.

**Database-only acceptance is pending.** The current registry can discover projects from manifest files. When there is no stored head, enqueue can load the registry manifest. Engine can also load a bundled fixture by filename. Passing through those fallbacks does not satisfy the database-only cases above. [Project discovery](../../src/BusinessForge.Infrastructure/Persistence/Projects/ProjectRegistry.cs) · [Enqueue](../../src/BusinessForge.ControlApi/Endpoints/GenerationEndpoints.cs) · [Seed selection](../../src/BusinessForge.Engine/Generation/ApplicationGenerator.cs)

## Tools and acceptance order

Run focused tests per failure while implementing; run the same reviewed clean-room path per project before declaring it accepted. No command here was executed as part of writing the specs.

| Phase | Obtain | What must be true |
| --- | --- | --- |
| R0 · Prepare | Record the commit, workspace, database project/revision IDs, canonical revision digest and selected seed snapshot digest, pin profile/toolchain/options; provision disposable PostgreSQL and two isolated workspace fixtures | No connection to existing user/prod data; note whether template/schema verification can execute. Capture the stored input identity before generation. |
| R1 · Studio/worker | Existing Sign In → project → Save revision → Generate; reuse and qualify [CRM worker smoke](../../tests/E2E/starter-worker-browser-smoke.cjs) for project IDs and revision input | Run against disposable loopback Control API with starter executor and exact trusted source; actual job request is pinned, idempotent, and respects actor/workspace. The current smoke is CRM-specific and does not prove the full save→run path; adapting it is proposed. |
| R2 · Artifact | Job/attempt, content SHA/size, `manifest.json`, `architecture-profile.json`, `toolchain.lock`, `generation-plan.json`, `release-build.json`, `architecture-report.json`, `source-inventory.json`, `runtime-capabilities.json`, `business-inspection.json`, `test-report.json`, `generation-result.json` and `generated-source.zip` | Exact job/active attempt; build/architecture pass and tests genuinely executed; no password/env/source cache in package. Reject missing/changed file or unauthorized artifact instead of returning bytes. |
| R3 · Clean room | Extract to a fresh directory outside the repo; preflight entry paths and inventory; build and run the emitted backend/frontend with isolated DB and reviewed fixture identity | No import of Studio, original checkout, linked node_modules or private artifacts. Resolve build/test projects and endpoints from output, not from guessed names. Use pinned pnpm, checked-in standalone lock, frozen install with scripts disabled per project policy; do not reuse a mismatched Studio lock as a workaround. Record build, test, launch, browser/API/DB results separately. |
| R4 · Negative | Another-workspace Viewer, unauthenticated request, wrong scope, same key/different input, stale revision, and tampered artifact in a disposable fixture | Expected HTTP outcomes and unchanged data; same-workspace links not leaked to other roles/workspaces. Before separate app authorization tests verify generated capability and fixture trust configuration, rather than forwarding Studio tokens blindly. |
| R5 · Reproduce | Two fresh runs of the same pinned inputs, normalized source inventory and plan comparisons, a sanctioned Custom canary | No unreviewed differences. Preserve exact Custom bytes; compare source hashes/modes, not ZIP timestamps, attempt IDs or volatile report times. Compare each downloaded ZIP to its own recorded SHA. |

Diagnostic local path, not an acceptance shortcut: use `bash scripts/run-feature.sh business/projects/<project>.json --output <new-dir>` from the trusted checkout. It uses `--verify`. Use the actual emitted solution and frontend package for clean build/tests; a diagnostic CLI directory does not prove Studio artifact authorization. For the CRM premise, use the documented List grant first; opt-in actions are separate reviewed claims.

## Results and failure policy

Use one row per case with: `project ID, revision ID, spec ID, AC ID, commit, canonical database revision digest, seed fixture digest or empty, profile/toolchain/options digests, workspace role (anonymized), job and attempt, artifact SHA/bytes, evidence kind, command, exit code, passed/failed/skipped counts, result, reason, evidence references`. Evidence kinds: unit/contract, mock-browser, real-ControlApi-browser, real-isolated-PostgreSQL, clean-room runtime, or reproducibility. Record NotRun and Blocked explicitly; reuse historical evidence only as baseline.

No implicit GitHub publication, production migration, user-data seed or destructive cleanup. Keep connection strings and credentials outside receipts. Validate artifacts separately from user-case completion. Do not remove expected checks so an export qualifies.

## Reference documents and how they inform this contract

- [EF Core testing strategies](https://learn.microsoft.com/en-us/ef/core/testing/choosing-a-testing-strategy) and [PostgreSQL Testcontainers](https://dotnet.testcontainers.org/modules/postgres/): configure the same real provider in isolation for FK/unique and transactional cases; mocks cannot prove these constraints.
- [EF Core migration application](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying): generated migration SQL needs independent review; production execution is out of scope.
- [ASP.NET Core integration testing](https://learn.microsoft.com/en-us/aspnet/core/testing/integration-testing): use the existing host/HTTP contract tests early, then verify the real separate app as its own stage.
- [Playwright network boundaries](https://playwright.dev/docs/network): distinguish intercepted/mocked requests from real browser→API behavior.
- [pnpm frozen installs](https://pnpm.io/cli/install#--frozen-lockfile): an out-of-sync standalone lockfile should fail, not self-repair at acceptance.
- [CleanArchitecture reference](https://github.com/jasontaylordev/CleanArchitecture) and [NSwag](https://github.com/RicoSuter/NSwag): design/tooling references; approve actual project/runtime choices through the repository policy and conformance tests.
