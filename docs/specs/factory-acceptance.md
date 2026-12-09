# Factory acceptance: Studio → ZIP → standalone runtime

**Draft.** Applies to [CRM](BF-FACTORY-CRM/README.md), [HRM](BF-FACTORY-HRM/README.md), and [Inventory](BF-FACTORY-INVENTORY/README.md). The goal is a reproducible first factory profile, not three fully featured products. This document is not authorization to execute migrations, publish, or change the task registry.

## Authority and confirmed gaps

1. Product requirements: [original design §12](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/superpowers/specs/2026-11-21-businessforge-application-factory-design.md#12-definition-of-done-for-the-first-factory-slice), [business baseline](../architecture/business-baseline.md) and the exact versioned manifest. The manifests define only the behavior they declare.
2. Current implementation reviewed at `e3472238b411a993dc3f47c7dfef407c3a98e094`: [Control API composition](../../src/BusinessForge.ControlApi/Program.cs) uses the manifest-only worker unless the trusted starter executor is enabled, with metadata persistence configured. [Pinned generation options](../../src/BusinessForge.ControlApi/Persistence/PinnedGenerationOptions.cs) record effective Release settings, not custom HTTP-action selections.
3. [Starter worker](../../src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs) refuses inconsistent receipts and requires an executed passing suite with positive test count before it packages `generated-source.zip`. [Existing Engine tests](../../tests/BusinessForge.Engine.Tests/IntegrationAndE2ETests.cs) build and require `StarterVerified` for CRM; HRM/Inventory only prove narrower scaffold/inventory facts there. Those two manifests supply no rule examples. Until an appropriate generated verification path executes independently specified structural tests, record the Studio ZIP gate **Blocked**, not passed or skipped silently.
4. [Original business completion](../operations/acceptance.md) requires more than worker/build receipts. Studio mock coverage, an older passing CI and 84 registry DONE labels are not clean-room acceptance. CleanArchitecture and NSwag are references, not proof of using or supporting their entire feature sets.

## Tools and acceptance order

Run focused tests per failure while implementing; run the same reviewed clean-room path per project before declaring it accepted. No command here was executed as part of writing the specs.

| Phase | Obtain | What must be true |
| --- | --- | --- |
| R0 · Prepare | Lock commit and raw manifest hashes, record canonical digest for exact revision, pin profile/toolchain/options; provision disposable PostgreSQL and two isolated workspace fixtures | No connection to existing user/prod data; note whether template/schema verification can execute. The raw manifest file SHA is not automatically the revised canonical digest. |
| R1 · Studio/worker | Existing Sign In → project → Save revision → Generate; reuse and qualify [CRM worker smoke](../../tests/E2E/starter-worker-browser-smoke.cjs) for project IDs and revision input | Run against disposable loopback Control API with starter executor and exact trusted source; actual job request is pinned, idempotent, and respects actor/workspace. The current smoke is CRM-specific and does not prove the full save→run path; adapting it is proposed. |
| R2 · Artifact | Job/attempt, content SHA/size, `manifest.json`, `architecture-profile.json`, `toolchain.lock`, `generation-plan.json`, `release-build.json`, `architecture-report.json`, `source-inventory.json`, `runtime-capabilities.json`, `business-inspection.json`, `test-report.json`, `generation-result.json` and `generated-source.zip` | Exact job/active attempt; build/architecture pass and tests genuinely executed; no password/env/source cache in package. Reject missing/changed file or unauthorized artifact instead of returning bytes. |
| R3 · Clean room | Extract to a fresh directory outside the repo; preflight entry paths and inventory; build and run the emitted backend/frontend with isolated DB and reviewed fixture identity | No import of Studio, original checkout, linked node_modules or private artifacts. Resolve build/test projects and endpoints from output, not from guessed names. Use pinned pnpm, checked-in standalone lock, frozen install with scripts disabled per project policy; do not reuse a mismatched Studio lock as a workaround. Record build, test, launch, browser/API/DB results separately. |
| R4 · Negative | Another-workspace Viewer, unauthenticated request, wrong scope, same key/different input, stale revision, and tampered artifact in a disposable fixture | Expected HTTP outcomes and unchanged data; same-workspace links not leaked to other roles/workspaces. Before separate app authorization tests verify generated capability and fixture trust configuration, rather than forwarding Studio tokens blindly. |
| R5 · Reproduce | Two fresh runs of the same pinned inputs, normalized source inventory and plan comparisons, a sanctioned Custom canary | No unreviewed differences. Preserve exact Custom bytes; compare source hashes/modes, not ZIP timestamps, attempt IDs or volatile report times. Compare each downloaded ZIP to its own recorded SHA. |

Diagnostic local path, not an acceptance shortcut: use `bash scripts/run-feature.sh business/projects/<project>.json --output <new-dir>` from the trusted checkout. It uses `--verify`. Use the actual emitted solution and frontend package for clean build/tests; a diagnostic CLI directory does not prove Studio artifact authorization. For the CRM premise, use the documented List grant first; opt-in actions are separate reviewed claims.

## Results and failure policy

Use one row per case with: `spec ID, AC ID, commit, manifest/raw+canonical digests, profile/toolchain/options digests, workspace role (anonymized), job and attempt, artifact SHA/bytes, evidence kind, command, exit code, passed/failed/skipped counts, result, reason, evidence references`. Evidence kinds: unit/contract, mock-browser, real-ControlApi-browser, real-isolated-PostgreSQL, clean-room runtime, or reproducibility. Record NotRun and Blocked explicitly; reuse historical evidence only as baseline.

No implicit GitHub publication, production migration, user-data seed or destructive cleanup. Keep connection strings and credentials outside receipts. Validate artifacts separately from user-case completion. Do not remove expected checks so an export qualifies.

## Reference documents and how they inform this contract

- [EF Core testing strategies](https://learn.microsoft.com/en-us/ef/core/testing/choosing-a-testing-strategy) and [PostgreSQL Testcontainers](https://dotnet.testcontainers.org/modules/postgres/): configure the same real provider in isolation for FK/unique and transactional cases; mocks cannot prove these constraints.
- [EF Core migration application](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying): generated migration SQL needs independent review; production execution is out of scope.
- [ASP.NET Core integration testing](https://learn.microsoft.com/en-us/aspnet/core/testing/integration-testing): use the existing host/HTTP contract tests early, then verify the real separate app as its own stage.
- [Playwright network boundaries](https://playwright.dev/docs/network): distinguish intercepted/mocked requests from real browser→API behavior.
- [pnpm frozen installs](https://pnpm.io/cli/install#--frozen-lockfile): an out-of-sync standalone lockfile should fail, not self-repair at acceptance.
- [CleanArchitecture reference](https://github.com/jasontaylordev/CleanArchitecture) and [NSwag](https://github.com/RicoSuter/NSwag): design/tooling references; approve actual project/runtime choices through the repository policy and conformance tests.
