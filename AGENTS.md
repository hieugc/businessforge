# BusinessForge coding rules — dependency-first

These rules govern any code change in this repository, whether implemented by a human or a coding agent.

## Dependency and template selection

1. **Use a maintained, compatible, permissively licensed NuGet/npm package or official framework feature** when it already solves the problem.
2. **Use an official code generator/scaffolder** when it can create the target from a versioned schema/model.
3. **Use an existing approved, versioned, deterministic template** compatible with the project's architecture profile and input contract.
4. **Add a reusable template** when multiple features need the same stable input and output contract and the preceding options do not cover it. Use a pinned engine such as Scriban, a Roslyn generator, or a supported framework template.
5. **Write custom implementation only for BusinessForge-specific semantics** or when a reviewed alternative is unsuitable. Record the reason, trade-offs, and rejected options.

Do not create custom validators, DTO mappers, CRUD infrastructure, API clients, state-machine engines, scheduling engines, or data-access frameworks when approved packages already cover them.

Before writing feature code, search the repository for existing implementations, approved packages, generator entry points and templates. Look for the same generation contract across features. Record the task ID, reuse decision, canonical inputs, generated artifacts and ownership, remaining custom logic, dependencies, and tests. See [the decision record](docs/13-dependency-first-code-generation.md#principle).

For a reusable template, specify its stable ID and version, pinned engine and dependencies, typed input contract, output manifest, ownership and extension points, supported profiles, and test fixtures. Verify deterministic output, builds, preservation of custom files, and independent business acceptance with representative inputs. Propose changes to shared templates for review, test existing consumers, and register the verified version with evidence. See [the template protocol](docs/13-dependency-first-code-generation.md#template-protocol).

## Canonical contract and generation order

- Keep execution Flow, entity lifecycle Workflow and build-time GenerationPlan distinct. Add execution Flow to the existing typed IR, not a second compiler or UI-only schema. See [the versioned contract](docs/17-businessfore-v2-upgrade.md#flow-10-current-runnable-slice).

- Treat versioned Business Definition / Business IR as the canonical specification for generated features, rules, stable IDs, and acceptance scenarios.
- Generate from validated, typed Business IR or a contract derived from it. Translate requirements into the versioned definition before using them as generation input.
- Convert IR to the required target contracts (JSON Schema, EF Core metadata, OpenAPI, Refine resources).
- Generate C#/TypeScript models (NJsonSchema); application scaffolding (ASP.NET Core and vetted templates); DB migrations (EF Core); typed clients (NSwag); CRUD screens (Refine); validators (FluentValidation templates); state-machine adapters (Stateless); tests (NUnit/xUnit/Testcontainers/Playwright).
- Use existing framework functionality directly when no generated code is needed.
- No duplicate hand-maintained C# DTO, TypeScript DTO, HTTP client or database schema when it can derive from a canonical contract.
- MSBuild *orchestrates* generation/build/test. It is not a business compiler. Existing implemented targets are `ValidateBusiness`, `GenerateModels`, `BuildBackend`, `BuildFrontend`, and `FullBuild`. Other targets described in docs are proposed until added, tested and verified.

## Architecture and source size

Prefer five runtime layers for the platform and generated apps. Put UI in Studio/frontend, HTTP and composition in the API, use cases and ports in Application, business invariants in Domain, and external adapters in Infrastructure. Organize each layer by implemented feature. ModelGen is the compiler and GeneratedModels is compiler-owned output. [Five-layer source blueprint](docs/14-architecture-engine-blueprint.md#five-runtime-layers)

- Before coding, review the relevant architecture boundary, dependency direction and existing interface. Record the affected source/adapter and contract, then run the architecture gate after changes.
- When Hiếu asks for an “interface”, create or update the actual typed declaration in the owning source module (C# interface, TypeScript interface/type, or Python Protocol as appropriate), reuse existing types, and verify it with the relevant compiler or type checks. Documentation alone is only sufficient when explicitly requested. Keep implementations and runtime wiring out unless separately requested.
- For a new cross-layer boundary, define the interface, expected outcomes, dependency direction and call sites before writing the implementation. For a backlog task, start from the [interface and contract index](docs/contracts/README.md). Do not register placeholder adapters or switch a live call site until its implementation and tests exist. See [the Catalog port example](docs/catalog-interfaces.md).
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

- Keep Studio and frontend quality tooling on `npm ci` and their checked-in `package-lock.json` until an explicit pnpm migration is approved. Use pnpm’s shared local package store if migrating; pin pnpm, import and review lockfile resolutions, and update bootstrap, hooks, and CI together. Verify a clean install, lint, build, and tests before switching. Keep generated applications on npm unless their generator and standalone checks are migrated separately. Use NuGet’s shared global package cache for .NET, not pnpm.
- Follow `docs/12-oss-first-architecture.md` for permitted licenses and template-license exceptions. Audit transitive dependencies and record pinned versions.
- Prefer exact package versions and lockfiles; add dependencies only to projects that use them. Do not copy or compile sources in `.references/` into BusinessForge as dependencies; that directory is for reference clones only.
- Separate build-time tools from runtime dependencies; deploy published Release artifacts rather than repository clones or build caches.
- Run focused tests (unit/integration/E2E as appropriate) and `bash scripts/verify.sh` before committing. Review the staged changes and include the task ID in the commit. Verify the revision intended for publication, obtain maintainer review, and use a fast-forward update to `main`.
- Use the staged and outgoing-commit checks described in the [quality gate guide](docs/15-quality-gates.md). Record the verified revision, commands, results, and any skipped checks.
- Confirm generator and quality-check capabilities against the repository before relying on or reporting them.

## Process and toolchain discipline

- Agents may run **only** explicit, bounded commands required for the verified task scope (for example: `dotnet restore --locked-mode`, `dotnet build`, `dotnet test --configuration Release --no-restore`, `dotnet run -- --verify`, Studio `npm run build` / Node 22 tests, `python3 -m unittest`, `bash scripts/quality/frontend-lint.sh`, and `bash scripts/verify.sh`).
- Do **not** spawn new long-lived background servers, second `ControlApi` / `AppHost` / `vite` / MCP daemons, extra watchers, or new host services/plugins unless explicitly requested by Hiếu. Reuse existing repository scripts instead of launching ad-hoc parallel processes.
- Prefer `-nodeReuse:false` (or run `dotnet build-server shutdown` after finishing heavy .NET build/test batches when no CI job is active) so idle `MSBuild.dll` / `VBCSCompiler` workers do not accumulate in RAM. Never kill active CI runners (`actions-runner`) or active editor language servers (`Microsoft.CodeAnalysis.LanguageServer`, `CSDevKit`).

## Reference

Use the shared BusinessForge worktree for project documentation. Start from the [documentation index](docs/README.md) and link to the same guides from agent-specific notes. When agents share the checkout, coordinate edits to the same file and stage only the changes for your task.

See the [dependency-first generation guide](docs/13-dependency-first-code-generation.md) for the capability matrix, implementation priorities, and acceptance gates.
