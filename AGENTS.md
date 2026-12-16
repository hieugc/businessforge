# BusinessForge coding rules — dependency-first

These rules govern any code change in this repository, whether implemented by a human or a coding agent.

## Start a new session

Read the [shared agent context](docs/guides/agent-context.md) for the product baseline, canonical inputs, approved references, task handoff and current checks. Do not substitute a chat summary for the versioned business manifest or contract.

Use the [engineering skill router](docs/engineering-guidelines/README.md) to load only the relevant project skills and versioned guidelines. Skills supplement the task pipeline; they do not alter its approval, ownership or Release gates.

## Task entry and empty-backlog rule

For an explicit SPEC or BUILD request, use the [dedicated workspace modes](docs/guides/agent-workflow-modes.md). SPEC does not invoke the bare automatic implementation route. BUILD consumes the selected specification and stops on a material contract mismatch.

If the user names a task, spec, or feature, start there; do not replace
their explicit scope with a registry summary. For a generic “work on tasks”
request, use the [task routing and stop rules](docs/guides/agent-pipeline.md#choose-the-next-task).
For an implementation scan, use [standing local execution](docs/guides/agent-pipeline.md#standing-local-execution). Scan both the open queue and unfinished versioned specs; never reopen DONE or invent backlog work. Ordinary in-scope local work needs no additional owner approval under that policy.
Before editing production source, require a concrete spec reviewed against source, meaningful acceptance cases, ownership/reserved paths, and a passing `ready` result. Keep independent review where required and distinguish it from owner confirmation. Status-only and spec-only stay read-only or documentation-only as requested.

## Bounded execution (all implementation agents)

Use the [autonomous playbook](.agents/skills/businessforge-pipeline/playbooks/autonomous-run.md) for every implementation unit and the [bug-fix playbook](.agents/skills/businessforge-pipeline/playbooks/bug-fix.md) for reported defects. Define observable exit predicates and exact checks before source edits; pin scope and spec. Every iteration must record evidence, hypothesis, smallest owned change, original verification and next action. Stop the unit when predicates pass or a genuine blocker remains. Two identical failures without new evidence stop that approach; the existing three-attempt ceiling remains. Do not weaken tests or expand scope. Independent review follows the [review playbook](.agents/skills/businessforge-pipeline/playbooks/independent-review.md).

## Prefer tools; limit what you load

Use [tool-first routing](docs/guides/agent-pipeline.md#tool-first-bounded-context).
For an unnamed implementation request use `bash scripts/bf-pipeline.sh triage --mode auto`; for a generic status or task count run `bash scripts/bf-pipeline.sh triage`;
report `queue`, `specReviews`, and `git` separately. Never use a registry-only
count to claim that the project is finished or all work is pushed.
For a named task/spec, use the corresponding narrow command. Only then read
the needed source range or spec section. Use the generator and focused checks
instead of hand-writing generated output or dumping whole feature trees.
Do not ask permission again for read-only pipeline inspection, and never
invent tool results or bypass implementation/release approval.

## Dependency and template selection

Use the [shared agent pipeline](docs/guides/agent-pipeline.md) for coordinated implementation: initialize the task, claim its scope, record reuse and run the named checks. Keep business acceptance independent of local receipts.

1. **Use a maintained, compatible, permissively licensed NuGet/npm package or official framework feature** when it already solves the problem.
2. **Use an official code generator/scaffolder** when it can create the target from a versioned schema/model.
3. **Use an existing approved, versioned, deterministic template** compatible with the project's architecture profile and input contract.
4. **Add a reusable template** when multiple features need the same stable input and output contract and the preceding options do not cover it. Use a pinned engine such as Scriban, a Roslyn generator, or a supported framework template.
5. **Write custom implementation only for BusinessForge-specific semantics** or when a reviewed alternative is unsuitable. Record the reason, trade-offs, and rejected options.

Do not create custom validators, DTO mappers, CRUD infrastructure, API clients, state-machine engines, scheduling engines, or data-access frameworks when approved packages already cover them.

Before writing feature code, search the repository for existing implementations, approved packages, generator entry points and templates. Look for the same generation contract across features. Record the task ID, reuse decision, canonical inputs, generated artifacts and ownership, remaining custom logic, dependencies, and tests. See [the decision record](docs/architecture/generation/dependency-and-generation-policy.md#principle).

For a reusable template, specify its stable ID and version, pinned engine and dependencies, typed input contract, output manifest, ownership and extension points, supported profiles, and test fixtures. Verify deterministic output, builds, preservation of custom files, and independent business acceptance with representative inputs. Propose changes to shared templates for review, test existing consumers, and register the verified version with evidence. See [the template protocol](docs/architecture/generation/dependency-and-generation-policy.md#template-protocol).

## Canonical contract and generation order

- Keep execution Flow, entity lifecycle Workflow and build-time GenerationPlan distinct. Add execution Flow to the existing typed IR, not a second compiler or UI-only schema. See [the versioned contract](docs/architecture/platform/v2-flow-upgrade.md#flow-10-current-runnable-slice).

- Treat versioned Business Definition / Business IR as the canonical specification for generated features, rules, stable IDs, and acceptance scenarios.
- Generate from validated, typed Business IR or a contract derived from it. Translate requirements into the versioned definition before using them as generation input.
- Convert IR to the required target contracts (JSON Schema, EF Core metadata, OpenAPI, Refine resources).
- Generate C#/TypeScript models (NJsonSchema); application scaffolding (ASP.NET Core and vetted templates); DB migrations (EF Core); typed clients (NSwag); CRUD screens (Refine); validators (FluentValidation templates); state-machine adapters (Stateless); tests (NUnit/xUnit/Testcontainers/Playwright).
- Use existing framework functionality directly when no generated code is needed.
- No duplicate hand-maintained C# DTO, TypeScript DTO, HTTP client or database schema when it can derive from a canonical contract.
- MSBuild *orchestrates* generation/build/test. It is not a business compiler. Existing implemented targets are `ValidateBusiness`, `GenerateModels`, `BuildBackend`, `BuildFrontend`, and `FullBuild`. Other targets described in docs are proposed until added, tested and verified.

## Architecture and source size

Follow the same [code style and architecture checks](docs/guides/code-style.md) in every agent. Record the owning folder, edge direction and check that proves the boundary in the task spec.

Prefer five runtime layers for the platform and generated apps. Put UI in Studio/frontend, HTTP and composition in the API, use cases and ports in Application, business invariants in Domain, and external adapters in Infrastructure. Organize each layer by implemented feature. ModelGen is the compiler and GeneratedModels is compiler-owned output. [Five-layer source blueprint](docs/architecture/engine-blueprint.md#five-runtime-layers)

- Before coding, review the relevant architecture boundary, dependency direction and existing interface. Record the affected source/adapter and contract, then run the architecture gate after changes.
- When Hiếu asks for an “interface”, create or update the actual typed declaration in the owning source module (C# interface, TypeScript interface/type as appropriate), reuse existing types, and verify it with the relevant compiler or type checks. Documentation alone is only sufficient when explicitly requested. Keep implementations and runtime wiring out unless separately requested.
- For a new cross-layer boundary, define the interface, expected outcomes, dependency direction and call sites before writing the implementation. For a backlog task, start from the [interface and contract index](docs/contracts/README.md). Do not register placeholder adapters or switch a live call site until its implementation and tests exist. See [the Catalog port example](docs/contracts/catalog-interfaces.md).
- Keep handwritten source to 400 physical code lines (blank lines and comments excluded), or a reviewed 401–420 exception. Split existing frozen files when touching them. Explain non-obvious decisions and constraints in comments; do not restate obvious code.
- Put reusable fixed emitter text in constants or templates, and keep only dynamic substitutions in emitter logic. Manage referenced DLLs from the pinned SDK and explicit package references/lockfiles. Do not add copied binary dependencies.

## Changes to generated output

- Never manually edit files marked generated or overwrite custom-owned source.
- Generated outputs must be reproducible, incremental, deterministic and isolated by project.
- Preserve custom extension points and stable business-feature IDs.
- Keep schema/contract changes and generated code synchronized in one change; fail CI if regenerated output differs unexpectedly.
- Business tests must derive from business rules and acceptance examples, **not solely from generated implementation**.
- A migration is generated and reviewed separately. Never automatically apply destructive migrations in build, test, or publish.

## Dependency and release discipline

- Use the pinned pnpm version and checked-in pnpm locks for Studio, quality tools and generated apps. Install with the frozen lockfile and keep lifecycle scripts disabled; use the shared pnpm store. .NET uses its own NuGet cache.
- Follow `docs/architecture/generation/oss-first-adr.md` for permitted licenses and template-license exceptions. Audit transitive dependencies and record pinned versions.
- Prefer exact package versions and lockfiles; add dependencies only to projects that use them. Do not copy or compile sources in `.references/` into BusinessForge as dependencies; that directory is for reference clones only.
- Separate build-time tools from runtime dependencies; deploy published Release artifacts rather than repository clones or build caches.
- Run focused tests (unit/integration/E2E as appropriate) and `bash scripts/verify.sh` before committing. Review the staged changes and include the task ID in the commit. Verify the revision intended for publication, obtain maintainer review, and use a fast-forward update to `main`.
- Use the staged and outgoing-commit checks described in the [quality gate guide](docs/operations/quality-gates.md). Record the verified revision, commands, results, and any skipped checks.
- Handle variants cleanly without hiding missing state behind silent defaults or mock fallbacks.
- **No silent fallback rule**: Fail fast with explicit diagnostics (`RevisionRequired`, `Blocked`, HTTP `4xx`/`5xx`) when database revisions, pinned inputs, capabilities, or external checks are missing; never silently fall back to sample manifests, loose files, or permissive defaults that mask the root cause.
- Confirm generator and quality-check capabilities against the repository before relying on or reporting them.

## Process and toolchain discipline

- Use .NET for repository tooling logic and Bash (or the existing PowerShell adapter) for orchestration. Do not add Python source to the repository or rely on a Python interpreter in tests, hooks, or CI.

- Use the [canonical script map](scripts/README.md): one Bash implementation per operation. Update callers to the canonical path instead of adding a forwarding wrapper. Keep the PowerShell MSBuild adapter separate.
- Agents may run **only** explicit, bounded commands required for the verified task scope (for example: `dotnet restore --locked-mode`, `dotnet build`, `dotnet test --configuration Release --no-restore`, `dotnet run -- --verify`, Studio `pnpm run build` / Node 22 tests, `bash scripts/quality/architecture-check.sh all`, `bash scripts/quality/frontend-lint.sh`, and `bash scripts/verify.sh`).
- Do **not** spawn new long-lived background servers, second `ControlApi` / `AppHost` / `vite` / MCP daemons, extra watchers, or new host services/plugins unless explicitly requested by Hiếu. Reuse existing repository scripts instead of launching ad-hoc parallel processes.
- Prefer `-nodeReuse:false` (or run `dotnet build-server shutdown` after finishing heavy .NET build/test batches when no CI job is active) so idle `MSBuild.dll` / `VBCSCompiler` workers do not accumulate in RAM. Never kill active CI runners (`actions-runner`) or active editor language servers (`Microsoft.CodeAnalysis.LanguageServer`, `CSDevKit`).

## Reference

For BF-STUDIO-UI-01 Support adoption, run `bash scripts/bootstrap/clone-references.sh --support-studio` before inspecting or porting the reference. Use `references/support_businessforge/src/` for React source, `docs/frontend/` inside that clone for the frontend and backend handoffs, `references/stitch/` for original designs, and `docs/frontend/acceptance/` for screenshots and prototype evidence. Read the checkout locally, adapt selected source into the canonical Studio implementation, and keep the clone out of Git and production builds. The owner-approved pinned source and screenshots fulfill the visual handoff for mapped surfaces. [Adoption contract](docs/specs/BF-STUDIO-UI-01/support-adoption.md)

Studio UI: check the Component Catalog and reuse components from `src/BusinessForge.Studio/src/shared/ui/` before building. Do not recreate Button, supported text FormField, DataTable or Modal in feature code; styling the native tag with shared classes is not reuse. The existing frontend lint/CI blocks new duplicates; its legacy baseline is migration debt and cannot grow. Follow the component path and prop migration in the lint error, not the allowance file. If a shared primitive cannot support a required interaction, record the gap and extend the primitive or document an independently reviewed exception. Keep generated app UI on its own template boundary. See [Studio UI reuse](docs/specs/BF-COMPONENT-CATALOG-01/ui-component-reuse.md).

Use the shared BusinessForge worktree for project documentation. Start from the [documentation index](docs/README.md) and link to the same guides from agent-specific notes. When agents share the checkout, coordinate edits to the same file and stage only the changes for your task.

See the [dependency-first generation guide](docs/architecture/generation/dependency-and-generation-policy.md) for the capability matrix, implementation priorities, and acceptance gates.
