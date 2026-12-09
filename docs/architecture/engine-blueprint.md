# BusinessForge Architecture Engine and Compiler Blueprint

> Historical implementation notes below may refer to retired Python tools. Use the current [CLI reference](../guides/cli.md) and check source before running older examples.

This blueprint describes the current application starter pipeline and the
remaining work to release independently buildable and testable applications
from a versioned Business Definition. The original design was reviewed against
`6be7d603b2320122ad583d982b2b117eba317b1d`. Use the task registry for current
status and acceptance receipts. [Current architecture](platform/system-architecture.md#verified-implementation-state) · [Task registry](../../tasks/README.md) · [Implementation contracts](../contracts/README.md)

## 1. Product goal

The factory validates a Business Definition, binds it into canonical typed
Business IR, compiles it against an exact architecture profile and pinned
toolchain, and builds the resulting application in an isolated workspace.
Release requires compiler, architecture and business acceptance evidence.
Verified source and reports are retained as workspace-scoped artifacts.
Publishing a verified revision to GitHub is a separate operation.
[Publication contract](../operations/github-publication.md)

## 2. Verified current state

| Capability | Current behavior | Source and acceptance evidence |
| --- | --- | --- |
| Business IR · B-08 | ModelGen validates the v1 manifest, binds semantic references and emits a canonical typed snapshot. Revision diffs use stable IDs. | [BusinessIrCompiler](../../src/BusinessForge.ModelGen/IR/BusinessIrCompiler.cs) · [RevisionDiffer](../../src/BusinessForge.ModelGen/IR/RevisionDiffer.cs) · IR contract tests |
| Profile and input pinning · AR-01 | Enqueue records the manifest, exact profile, toolchain and generation options with digests. Reusing a workspace idempotency key with different inputs returns a conflict. | [Generation endpoints](../../src/BusinessForge.ControlApi/Endpoints/GenerationEndpoints.cs) · [Job registry](../../src/BusinessForge.ControlApi/Persistence/GenerationJobRegistry.cs) · [HTTP integration tests](../../tests/BusinessForge.ControlApi.Tests/E2E/GenerationJobRoutesIntegrationTests.cs) |
| Plan compiler · AR-02 | ModelGen emits a deterministic plan with project references, typed step inputs, owned outputs, Release targets and diagnostics. Digest fixtures cover CRM, HRM and Inventory. | [GenerationPlanCompiler](../../src/BusinessForge.ModelGen/IR/GenerationPlanCompiler.cs) · Plan contract tests |
| Starter generation · BE-01, AR-03 | The SDK starter runs seven synchronous adapters. The normalized Clean Architecture export is historical; the current wrapper exposes the SDK starter. | [Starter script](../../src/BusinessForge.Engine/Generation/ApplicationGenerator.cs) · [Adapter registry](../../src/BusinessForge.Engine/Generation/StarterAdapterRegistry.cs) · [Normalized scaffold receipt](../contracts/backend-generation.md#opt-in-normalized-clean-architecture-starter) |
| Starter behavior · BE-02–BE-07 | The supported slice emits EF metadata and seed fixtures, scoped list/detail APIs and explicitly enabled writes, selected FluentValidation and Stateless bindings, OpenAPI and a React/Vite frontend. Runtime capability reports show supported operations and gaps. | [Backend contracts](../contracts/backend-generation.md) · Starter smoke · [Frontend generation](../../src/BusinessForge.Engine/Generation/Emitters/FrontendGeneration.cs) |
| Verification and worker · AR-04, AR-05 | The verified starter builds .NET and React in Release and checks layer references and symbols. Generated domain tests run when rule examples are available. The default worker exports the manifest. The opt-in starter executor requires passing test evidence before storing the source artifact. | [Conformance check](../../src/BusinessForge.Engine/Generation/GenerationArtifacts.cs) · [Starter executor](../../src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs) · Worker smoke |

The registry records worker smoke evidence for CRM, HRM and Inventory,
including idempotency, source ZIP hashes, Release builds and architecture
reports. Each generated application's business acceptance must be verified
independently. [AR-05 acceptance](../contracts/backend-generation.md#ar-05) · [Recorded task evidence](../../tasks/tasks.json)

## 3. Architecture vocabulary

| Dimension | Supported starter | Other design choices |
| --- | --- | --- |
| Deployment topology | Modular monolith | Microservices by bounded context and data ownership |
| Application dependency style | Clean Architecture | Hexagonal, Layered |
| Domain modeling | Tactical DDD where invariants or identity warrant it | Transaction Script |
| Code organization | Vertical Slice | Layered |
| API and frontend | ASP.NET Core Minimal API and React SPA | MVC, MVVM |
| Persistence | EF Core and PostgreSQL/Npgsql | Additional providers with profile-specific acceptance |
| Integration | REST | gRPC, messaging |
| Use cases | Typed commands and queries, explicitly declared CRUD | Workflow-driven use cases |

Deployment, dependency direction, domain modeling and presentation are
independent choices. A profile becomes supported when its adapters,
conformance rules and Release acceptance are verified.
[Profile catalog](../../business/architecture/profiles) · [v2 profile decisions](platform/v2-flow-upgrade.md#phase-0-implementation-mapping)

## 4. Architecture boundaries

```mermaid
flowchart TD
    S["Studio · project workbench"] --> A["Control API · validate and enqueue"]
    A --> J[("Workspace job · pinned inputs")]
    J --> W["GenerationWorker · IGenerationExecutor"]
    W -->|"Default"| M["Manifest export"]
    W -->|"Starter opt-in"| G["ModelGen · typed Business IR and GenerationPlan"]
    C["Local CLI · exact manifest and profile"] --> G
    G --> P["Synchronous adapters · staged standalone source"]
    P --> V["Layout checks and optional Release build"]
    V --> R["Starter source and verification reports"]
    M --> E["Workspace-scoped artifacts"]
    R -->|"Worker"| E
    R -->|"Local CLI"| D["Fresh output directory"]
```

- The **control plane** owns authenticated workspace and project metadata, enqueue, job status and artifact access. Studio reuses the shared session client.
- The **generation plane** owns canonical compilation, adapter execution, staging and verification receipts.
- The **generated application** has its own solution, frontend and application database. It builds independently of BusinessForge platform assemblies.
- The **publication plane** verifies an exact candidate revision against configured `main` and permits only a fast-forward update. The local adapter has bare-repository acceptance, and Control API contains services for installation connections, bindings, leases, snapshots, audit and publication. The starter worker stops at workspace artifacts. [GitHub publication](../operations/github-publication.md) · [Control API publisher](../../src/BusinessForge.ControlApi/GitHub/MainPublisher.cs) · Local publication tests

[Source map from Studio to artifacts](../guides/fullstack-workflow.md#local-code-map-generate--job--artifact)

### Five runtime layers

| Layer | BusinessForge platform | Generated application | Owns |
| --- | --- | --- | --- |
| UI | `BusinessForge.Studio` | `frontend/` | Screens, user input and the HTTP client |
| API | `BusinessForge.ControlApi` | `App.Web` | Authentication, endpoint policies, transport and dependency injection |
| Application | `BusinessForge.Application` | `App.Application` | Feature use cases and the interfaces they require |
| Domain | `BusinessForge.Domain` | `App.Domain` | Domain types, invariants and entity lifecycle |
| Infrastructure | `BusinessForge.Infrastructure` | `App.Infrastructure` | Storage and external adapters that implement application interfaces |

Group code within each layer by implemented feature. The UI calls the API over HTTP. Application depends on Domain. Infrastructure implements the ports used by Application. The API composes them through dependency injection. Domain has no dependency on an outer layer. The platform guard records current project references and reviewed integration points. [Reference and Studio import rules](../../architecture/rules/scaffold.json)

The versioned definitions in `business/` feed ModelGen, which binds typed Business IR and compiles a GenerationPlan. GeneratedModels contains compiler-owned output. Feature requirements and acceptance scenarios belong in [contracts](../contracts/README.md), and task status belongs in the [registry](../../tasks/tasks.json).

### Platform source map

The five runtime layers describe the Control API application. Compiler,
generator and generated projections are support projects, not extra layers.

| Project | Folder ownership | Direct references |
| --- | --- | --- |
| `BusinessForge.Domain` | `Projects`, `BusinessDefinitions`, `ArchitectureProfiles`, `GenerationPlans`, `ExecutionGraph`, `Callables`: domain types and invariants; no HTTP, EF or process execution. | None |
| `BusinessForge.Application` | `Features/{Projects,Generation,Execution,Workflows,Catalog}`: use-case contracts; `Abstractions`: shared ports. Put feature-specific contracts next to the feature. | Domain |
| `BusinessForge.Infrastructure` | `Persistence/{Projects,Outbox,Testing}`, `Git`, `Templates`, `ProcessExecution`, `Execution`, `Validation`: adapters, storage and external effects. | Application, ModelGen (compiler adapters and typed external-call contracts) |
| `BusinessForge.ControlApi` | `Endpoints`, `Contracts`, `Composition`: HTTP/wiring; `Auth`: host auth; `Workers`: jobs. `Persistence`, `GitHub`, `Generated` also contain host-coupled implementation. | Domain, Application, Infrastructure, Engine, GeneratedModels |
| `BusinessForge.ModelGen` | `Cli`, `Parsing`, `Validation`, `Binding`, `IR`, `Compilation`: manifest-to-IR/plan; `Emitters`, `Output`: compiler outputs; `Execution`: graph/simulation; `templates`: versioned render inputs (including standalone `frontend/tokens.css`). `Program.cs` is only an entrypoint. | None |
| `BusinessForge.Engine` | `Cli`, `Registry`: local commands; `Generation`: start, stage, emit and verify standalone source; `Quality`: verification scope; `Mcp`: adapter using the same Engine. Do not reimplement schema binding here. | ModelGen |
| `BusinessForge.GeneratedModels` | `Generated`: C#, EF contexts and catalog projections. Edit canonical inputs, not these files by hand. | None |
| `BusinessForge.Studio` | `src/app`: shell, session and workspace composition; `src/features/auth`: Sign In; other `src/features`: feature state and views; `src/shared/styles`: tokens; `src/shared/ui`: reusable components; `src/shared/api`: HTTP client; `src/shared/contracts`: typed boundaries; `src/generated`: compiler-owned output; `tests/<feature>`: Node verification. | HTTP through Control API; no .NET project reference |

Shared application ports belong in Application; business invariants belong in
Domain or the canonical manifest. Prefer existing Infrastructure adapters for
new external I/O. Moving live Control API migrations or job persistence is a
separate change: preserve migration discovery and job state and require a
PostgreSQL/worker regression run. Do not move them just to make the layout
look cleaner or create reverse references into ControlApi or Engine.

The [scaffold policy](../../architecture/rules/scaffold.json) records required
directories, entrypoints and direct edges. The platform test checks
**Release-evaluated MSBuild references**; generated apps have separate layout
and ownership checks in their generation pipeline.

### Configuration ownership

[Repository configuration](../../config/README.md) is separated by consumer:
dependency policy, linked-project registry, and agent pipeline. Business
inputs and architecture profiles stay in `business/`; enforceable
architecture rules stay in `architecture/rules/`. Do not put runtime
credentials or per-run receipts in `config/`.

### Script entrypoints

[Script ownership](../../scripts/README.md) gives each command one Bash
implementation. The root keeps the five common commands; specialized
commands live under bootstrap, generation, quality or operations.
Shared repository resolution lives in `scripts/lib/`. Domain rules
and test selection remain in their .NET owners.

[Studio layout and UI design](ui/README.md) distinguish the current local Studio layout from proposed design-system rollout, generated UI and MCP work. They do not replace the runtime or generator contracts.

## 5. First supported architecture profile



`modular-monolith-clean-ddd-vslice@1.0.0` fixes the architecture dimensions for
the supported starter. The plan groups generated source into this layout.
[Pinned profile](../../business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json)

| Output | Responsibility and dependency direction |
| --- | --- |
| `src/App.Domain/` | Models and domain types. Domain has no project reference to Application, Infrastructure or Web. |
| `src/App.Application/` | Feature contracts and validators. Application references Domain. |
| `src/App.Infrastructure/` | EF Core context, seed fixtures and persistence adapters. Infrastructure references Application and Domain. |
| `src/App.Web/` | Minimal API endpoints and composition. Web references Application and Infrastructure. Infrastructure wiring belongs at the composition root. |
| `frontend/` | React/Vite resource views, generated TypeScript and extension slots. |
| `tests/` | Planned test root. GenerationPlan currently includes the directory as a project entry with no executable test adapter. |
| `reports/` | Architecture, build, test, inventory and runtime capability evidence for the starter. |

The SDK scaffold uses pinned `dotnet new classlib` and `web` templates. The
optional Clean Architecture projection uses four core shells from the pinned
MIT 10.8.0 package. It uses direct DI and pinned Mapster for typed reads.
Locked restore, dependency license audits, Release builds and a bounded
health check are required for this mode. [Scaffold entry point](../../scripts/generation/new-generated-app.sh) · Normalized scaffold acceptance

## 6. Architecture profile contract

[The v1 profile schema](../../business/schema/architecture-profile-v1.schema.json)
defines `schemaVersion`, `id`, `version`, the architecture dimensions and
`enabledCapabilities`. The [toolchain lock](../../business/architecture/toolchain.lock)
pins generation dependencies separately. The only selectable profile is
`modular-monolith-clean-ddd-vslice@1.0.0`. Unknown versions and unsupported
dimensions fail validation.

Project settings carry the exact profile ID and version. During enqueue, the
project registry persists the supported default for legacy settings with missing
profile fields. Control API snapshots the manifest and profile JSON and records
their SHA-256 digests.
The profile digest is computed from its canonical form. The request fingerprint
also includes the toolchain and generation options digests. Job options
preserve the requested configuration and effective mode. Starter builds use
Release. A worker rejects a pinned mode that differs from its configured executor.
[ProjectRegistry](../../src/BusinessForge.Infrastructure/Persistence/Projects/ProjectRegistry.cs) · [Domain profile catalog](../../src/BusinessForge.Domain/ArchitectureProfiles/ArchitectureProfileCatalog.cs) · [Pinned options](../../src/BusinessForge.ControlApi/Persistence/PinnedGenerationOptions.cs)

Deploy pending profile snapshot and generation option migrations explicitly
on existing Control API metadata databases. Generated application database
migrations have their own review and apply workflow.
[Profile snapshot migration](../../src/BusinessForge.ControlApi/Persistence/Migrations/20261130000001_AddArchitectureProfileSnapshots.cs) · [Generation option migration](../../src/BusinessForge.ControlApi/Persistence/Migrations/20261209000000_PinGenerationOptions.cs) · [Application migration review](../../README.md#optional-starter-exports-and-migration-review)

## 7. GenerationPlan contract

ModelGen compiles the typed IR snapshot against the resolved profile and
embedded toolchain. Compilation writes no generated source. The preview
returns `plan`, `canonicalJson` and the lowercase SHA-256 `digest` of that
JSON. The plan's `manifestDigest` references the canonical IR snapshot.
Control API separately stores the SHA-256 of the queued manifest snapshot.

| Plan section | Contract |
| --- | --- |
| Identity | `planVersion`, `projectId`, `manifestDigest`, `profileId`, `profileVersion`, `profileDigest`, `toolchainDigest` |
| `projects` and `projectReferences` | Relative roots, namespaces, kinds, template pins and allowed project references |
| `steps` | Versioned adapter IDs, dependency IDs, typed `inputRefs`, required `outputRefs`, `deterministicKey` and `implemented` |
| `outputs` | Normalized relative path, owner, generator, content kind, required flag and stable business ID |
| `compilerTargets` | Allowlisted command ID, working directory, configuration, dependencies and enablement condition |
| `diagnostics` | Stable code, severity, message and remediation, including `PLAN_TESTS_NOT_EXECUTABLE` for the starter |

Project and step cycles, invalid references and conflicting paths fail
validation. The same canonical IR, profile and toolchain produce the same
plan digest. The plan identifies the optional seed fixture by project ID.
Changing the fixture's contents can change generated output without changing
the plan digest.
[Compiler and validator](../../src/BusinessForge.ModelGen/IR/GenerationPlanCompiler.cs) · [Digest baselines](../../tests/Contract/fixtures/default-generation-plan-digests.json)

## 8. Module ownership and remaining gates

### 8.1 Business IR

ModelGen owns validation, binding, canonical serialization and typed diffs.
Execution **Flow** describes business actions, entity lifecycle **Workflow**
describes state transitions, and **GenerationPlan** orders build-time work.
Each has its own validation and execution semantics. Use the existing callable
registry and stable feature and rule IDs as inputs. [Business contracts](business/business-schema.md) · [Flow contract](platform/v2-flow-upgrade.md#flow-10-current-runnable-slice)

### 8.2 Profile resolution and planning

The Domain catalog resolves exact job snapshots. ModelGen validates the profile
for compilation and owns `GenerationPlanCompiler`. Both use the same
versioned profile and toolchain sources. A new profile needs adapters for
its advertised capabilities, stable plan fixtures and an independent Release
check. [Dependency-first policy](generation/dependency-and-generation-policy.md)

### 8.3 Adapter execution · AR-03

The starter resolves every adapter before running the plan steps
`scaffold`, `models`, `database`, `backend`, `frontend`, `inspection` and
`verify`. The runner checks declared required outputs before a fresh
destination is published. Additional work covers cancellation across steps,
verifiable per-step output receipts and enforcement of all owned output paths.
[Active dispatcher](../../src/BusinessForge.Engine/Generation/ExecutionGraph.cs) · [AR-03 contract](../contracts/backend-generation.md#ar-03)

### 8.4 Compilation and architecture conformance · AR-04

`reports/architecture-report.json` records starter layout, project reference
and source-boundary checks. `reports/release-build.json` records the .NET and
frontend builds when verification runs. `reports/test-report.json` separately
records test execution. Release verification evaluates MSBuild references and runs
Roslyn layer checks over the four generated .NET projects. A forbidden edge or
a disallowed symbol dependency blocks publication. [Layout checks](../../src/BusinessForge.Engine/Generation/GenerationArtifacts.cs) · [AR-04 contract](../contracts/backend-generation.md#ar-04)

### 8.5 Worker and artifacts · AR-05

Extend `IGenerationExecutor` through the existing worker. It owns claims,
lease renewal, retry, cancellation and attempt fencing. The opt-in executor
reads pinned inputs, stages source per attempt, checks Release and architecture
receipts and stores the source ZIP and reports with hashes and sizes. Artifact
reads require access to the owning workspace. The broader factory path needs
independent generated-app acceptance before a default executor rollout.
[Worker](../../src/BusinessForge.ControlApi/Workers/GenerationWorker.cs) · [Artifact store](../../src/BusinessForge.ControlApi/Persistence/GenerationArtifactStore.cs) · [AR-05 contract](../contracts/backend-generation.md#ar-05)

### 8.6 Regeneration and source ownership · BE-07

The current starter can carry reviewed developer-owned source in supported
`Custom/` roots into a fresh destination. It verifies the previous generated
inventory and rejects conflicts. In-place updates require a digest-bound
change set with explicit ownership, drift checks and atomic application.
[Ownership code](../../src/BusinessForge.Engine/Generation/GenerationArtifacts.cs) · [BE-07 contract](../contracts/backend-generation.md#be-07)

## 9. Reuse-first toolchain

| Need | Current path | Extension direction |
| --- | --- | --- |
| Scaffold and models | Pinned SDK templates or normalized 10.8.0 core, NJsonSchema C#/TypeScript model generation | Add profile-specific templates only after fixture and ownership verification. |
| Database and rules | EF Core/Npgsql, reviewable dotnet-ef migration tooling, FluentValidation and Stateless for supported contracts | Extend typed mappings and preserve stable rule IDs. |
| API and frontend | ASP.NET Core Minimal APIs, OpenAPI and typed client emitted from bound operations, React/Vite templates | Verify NSwag and Refine integration at the actual starter entry point before advertising it. |
| Build and tests | .NET/Node toolchains, workspace test profiles and starter smoke tests | Generate independent acceptance fixtures and run real generated test targets. |
| Architecture and source analysis | Starter layout and reference checks | Reuse MSBuild evaluation and Roslyn for semantic analysis. |

Use maintained, pinned and license-approved libraries and supported framework
generators first. Evaluate Scriban for repeated source templates with stable
input and ownership contracts. Record dependency decisions and audit
transitive licenses before using an upstream template.
[OSS policy](generation/oss-first-adr.md) · [Template protocol](generation/dependency-and-generation-policy.md#template-protocol) · [Dependency audit](../../src/BusinessForge.Engine/Quality/DependencyAuditor.cs)

## 10. MSBuild and local entry points

`ValidateBusiness`, `GenerateModels`, `BuildBackend`, `BuildFrontend` and
`FullBuild` build the platform path. The build project also exposes
`GenerateTemplateCatalog`, `CheckTemplateCatalog`, `VerifyWorkspace`,
`VerifyWorkspaceFull`, `VerifyTestProfile` and `CatalogPipeline`.
Bash delegates starter generation to the .NET Engine and its adapters. A full
generation target chain remains a design goal.
[Build project](../../BusinessForge.Build.proj) · [MSBuild guide](../guides/generation-and-msbuild.md)

Run from the repository root with the pinned SDK and Node 22. The two generation
examples require a fresh destination.

```bash
dotnet run --configuration Release --project src/BusinessForge.ModelGen -- \
  --input business/projects --schema business/schema/project-manifest-v1.schema.json \
  --validate-only true --plan-preview business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json
bash scripts/run-feature.sh business/projects/crm.json --output /tmp/bf-crm-starter
```

The plan preview is read-only with respect to generated application source.
The generation commands build locally and export source. Migration review,
test execution and publication have their own commands and receipts.
[CLI reference](../guides/cli.md#application-factory-cli) · [Quality gates](../operations/quality-gates.md)

## 11. Required engineering rules

1. Preserve the v1 manifest contract through additive changes or explicit versioning.
2. Generate from validated typed Business IR and keep compilation free of generation side effects.
3. Keep generated files in per-run staging with normalized paths, declared ownership and deterministic inputs. Preserve custom extension points and enforce inventory integrity.
4. Keep compile, architecture and business acceptance results independently verifiable. Publish only from the exact verified revision.
5. Review EF migration files and SQL before explicit apply. Ordinary builds and job exports may generate artifacts for review.
6. Preserve workspace authorization, job leases, fencing and artifact integrity. Keep generated applications independently buildable.
7. Prove the first profile against CRM, HRM and Inventory with the same factory pipeline.

## 12. Remaining implementation order and acceptance

1. Complete adapter receipts and cancellation with output ownership enforcement across generation steps (AR-03, BE-07).
2. Expand conformance to evaluated project references and semantic checks (AR-04). Connect generated NUnit, integration and browser tests to independent business acceptance for supported CRUD, custom actions and workflow contracts (BE-02–BE-05, T-02–T-06).
3. Run the complete worker acceptance against CRM, HRM and Inventory (AR-05), including exact-input replay, changed-input conflict, lost-lease fencing and workspace-scoped download.
4. Verify end-to-end delivery with the publication services, configured origin and the exact approved revision (G-01–G-07, C-06). Verify each additional profile before advertising support.

The factory milestone passes when the same canonical inputs produce an identical
plan and an empty source diff on regeneration, custom files are byte-preserved,
the generated application builds in Release, architecture rules pass, independent
business tests execute and pass, and the owning workspace can verify retrieved
artifact hashes. [Acceptance rules](../../tasks/ACCEPTANCE.md)

## v2 upgrade status

Flow 1.0 validation and fixture simulation use the canonical Business IR.
Flow 1.1 validates supported parallel group shapes. The standalone starter
rejects manifests with executable Business Flow declarations. Additional
profiles and runtime operators require their own adapters and acceptance
evidence. [Flow contract and upgrade audit](platform/v2-flow-upgrade.md)
