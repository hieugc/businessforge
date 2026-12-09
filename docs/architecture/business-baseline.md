# BusinessForge business baseline

BusinessForge is an **application factory**, not a CRM, HRM or inventory product.
It turns a versioned business definition into an independent .NET/React
application that can be built, tested and maintained without Studio. The Control
API and Studio are the authoring/operations platform, not the generated app.

- Product source: [current product scope](business/product-overview.md) and the
  [original design pinned at 2d3421f](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/superpowers/specs/2026-11-21-businessforge-application-factory-design.md).
- The product targets multiple workspaces and projects, with independently
  versioned repositories. CRM, HRM, inventory, ERP, e-commerce and CAD are
  intended domains; they are **not** a list of implemented products.

## Product use cases

| Actor or subsystem | Intended behavior |
| --- | --- |
| Workspace Owner | Establish workspace access; link repositories; create/import projects. |
| Business Architect | Define entities, relations, types, permissions, rules, workflows and acceptance cases. |
| Developer | Reuse generators/adapters first; add approved interfaces, handlers and custom integrations only where needed. |
| Studio / Control API | Edit and validate revisions, preview effects, enqueue jobs, and expose scoped artifacts and source traces. |
| Factory | Compile business definitions, select a versioned architecture profile, generate owned source, then build, test and package independently. |
| Publisher | Publish only an explicitly reviewed candidate; generating or building does not authorize a push or database change. |

Expected capabilities include data modeling and migration review, backend
queries/CRUD/actions, React views and forms, workflow and execution graphs,
async/cancellation/retry/outbox where the contract requires it, simulation and
tests, visibility into generated code, and an auditable CLI/publish flow.
This is **product scope**, not an assertion that all paths are shipping.

## Canonical inputs and invariants

`Business Definition → typed IR → versioned profile + GenerationPlan → generated
source → verification → optional packaging/reviewed publication`.

1. Keep stable business IDs and explicit rights; never infer workspace or role
   from an untrusted client payload. Do not add rules, transitions or permissions
   to make an example work.
2. Treat manifests as the source for declared behavior. The feature contract
   defines behavior at API boundaries. Flag discrepancies for review, rather
   than silently selecting a new default.
3. Preserve the difference between entity lifecycle **Workflow**, runtime
   **Flow**, and build-time **GenerationPlan**. Do not add a second compiler.
4. Generated outputs and written-by-hand `Custom/` have separate ownership.
   Deterministic generation must preserve permitted custom files. Never
   copy a domain example into generic engine logic just to make it pass.
5. A successful starter build, a task marked DONE or a passing local receipt
   is not clean-room, security, or production acceptance. No automatic
   destructive migration, deploy or publication.

Current profile: [modular monolith / Clean Architecture / tactical DDD /
vertical slice](../../business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json).
The [source ownership map](engine-blueprint.md#platform-source-map) defines
where code belongs. The [schema guide](business/business-schema.md) explains the input format.

## Public example manifests

| Fixture | Actual declaration | Do not infer |
| --- | --- | --- |
| [CRM](../../business/projects/crm.json) | Lead and Contact; `CRM.LEADS.ASSIGN`, `LIST`, `QUALIFY`, `CONVERT`, and Lead lifecycle. Assign checks active same-workspace membership and its typed contract; the HTTP binding is opt-in. | Canonical CRM does not opt into all CRUD just because the [CRM CRUD contract](../contracts/crm-lead-crud.md) has test fixtures. Do not apply Assign-specific rules to Create. |
| [HRM](../../business/projects/hrm.json) | Employee and LeaveRequest, employee relationship and leave states. | No feature/workflow declaration in the canonical manifest. Do not promise a leave-approval API. |
| [Inventory](../../business/projects/inventory.json) | Product and StockItem, SKU/price and relation constraints. | No feature/workflow declaration in the canonical manifest. Do not infer a reservation or stock-adjustment API. |

Use independent fixtures and accepted contracts for tests. PostgreSQL or
browser readiness is not inferred from a manifest or a UI screenshot.

## Internal self-generation pilots

- [Factory views](../../business/internal/forge_factory_views.json): 14
  read-only model/view groups for authoring, trace, quality and impact.
  These are not a separate Flow runtime.
- [Architecture profiles](../../business/internal/forge_profile_catalog.json)
  and [read-only templates](../../business/internal/forge_template_catalog.json):
  catalog projections, not live service replacements.
- [Template validation](../../business/internal/forge_template_validation.json):
  list/read/create/update declarations. Do not infer a Delete route.
- [Git control slice](../../business/internal/git_control_slice.json):
  internal Git integration contracts; use its own schema. See
  [Git/CLI feature contracts](../contracts/git-cli.md).

## UI maintainability and presentation scope

Studio should retain feature ownership, explicit UI contracts and reusable
accessible components. An independently built starter should be able to
consume a versioned presentation snapshot without Studio runtime. One
canonical semantic source, stable component roles and separate browser
acceptance are user-facing quality requirements, not a mandate to install
a UI library or rearrange all files. See the [reference and migration review](../specs/studio-reference-review.md)
and [draft token spec](../specs/BF-THEME-01/README.md).

## Reference material, not dependencies by default

The [dependency policy](../../config/dependencies/dependency-policy.json), central version
pins and lockfiles decide what actually ships. The
[dependency inventory](../guides/dependencies.md) records OSS rationale and links.
The optional [reference checkout script](../../scripts/bootstrap/clone-references.sh)
uses `--minimal` for the CleanArchitecture reference and `--all` for the
wider catalog; record the chosen revision. Read reference source for guidance,
do not import it blindly into output.

| Topic | Reference projects in the repository's selection |
| --- | --- |
| .NET solution / comparison | CleanArchitecture is the reference baseline; ABP is a comparison, not the approved default. |
| Schema, templates and source analysis | NJsonSchema, Scriban, Roslyn, NSwag. |
| Persistence, validation and workflow | EF Core, Npgsql, FluentValidation, Mapster, Stateless. |
| UI, graph and visualization | Refine and xyflow/React Flow. |
| Scheduling, telemetry and testing | Quartz.NET, OpenTelemetry, Testcontainers and Playwright; xUnit is used in platform tests; verify any other candidate against policy. |

The [v2 Flow comparison](platform/v2-flow-upgrade.md) is an adaptation reference, not a
replacement business definition. Distinguish a reference, an approved runtime
dependency, a template option and independently tested behavior.
