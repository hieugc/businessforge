# BusinessForge — Architecture

## Verified implementation state

- Control API provides workspace authentication and authorization, the project registry, PostgreSQL-backed job persistence, generation endpoints, and artifact storage.
- ModelGen validates v1 manifests, compiles supported contracts into typed Business IR, emits C# and TypeScript models, and exposes IR, EF metadata, and generation plan previews. [Business schema](../business/business-schema.md) · [MSBuild targets](../../guides/generation-and-msbuild.md)
- `GenerationWorker` handles claims, leases, retries, cancellation, and stale-attempt fencing. The default executor publishes the pinned manifest. The opt-in starter executor uses pinned manifest, architecture profile, and toolchain snapshots to build and export starter source. [Worker setup](../../guides/cli.md#application-factory-cli)
- Starter generation emits a standalone .NET/React solution with EF source and supported read-only features. The export includes architecture and Release build evidence when verified. Generated business acceptance tests and production readiness remain open. [Starter CLI](../../guides/cli.md#application-factory-cli)

Use the five runtime layers for platform features and generated applications. The blueprint maps each responsibility to its source project. [Five runtime layers](../engine-blueprint.md#five-runtime-layers) · [Source ownership map](../engine-blueprint.md#platform-source-map)

## Platform separation

- Control plane: workspace/project registry, authentication, metadata, job APIs and artifact APIs.
- Generation plane: pinned input snapshots, Business IR compiler, Architecture Profile resolver, GenerationPlan compiler, generator adapters, compiler and conformance validation.
- Application plane: independently generated software; each generated project owns its database, frontend, API and workers.
- Publication plane: isolated checkout, diff, quality gate and fast-forward main update.

## Target architecture

```mermaid
flowchart TB
  U["React Studio"] --> API["Control API"]
  API --> DB[("Metadata PostgreSQL")]
  API --> W["GenerationWorker"]
  W --> SNAP["Pinned manifest + profile + toolchain"]
  SNAP --> IR["Typed Business IR"]
  IR --> PROFILE["Architecture Profile validation"]
  PROFILE --> PLAN["Deterministic GenerationPlan"]
  PLAN --> ORCH["Generator Orchestrator"]
  ORCH --> OSS["dotnet templates / NJsonSchema / Scriban / EF Core / NSwag"]
  OSS --> APP["Independent generated application"]
  APP --> BUILD["Release build + tests"]
  BUILD --> ARCH["Architecture conformance"]
  ARCH --> ART["Immutable artifacts"]
  ART --> GH["GitHub main publisher"]
```

## Architecture dimensions

These patterns belong to different dimensions and must not be modeled as mutually exclusive choices:

| Dimension | Options |
|---|---|
| Deployment topology | Modular Monolith / Microservices |
| Application dependency style | Clean Architecture / Hexagonal / Layered |
| Domain modeling | DDD tactical / Transaction Script |
| Code organization | Vertical Slice / Layered |
| API/presentation | Minimal API / MVC / React SPA / MVVM |
| Integration | REST / gRPC / Messaging |
| Use-case organization | CRUD / Command-Query / Workflow |

The first supported profile is Modular Monolith + Clean Architecture + DDD tactical where justified + Vertical Slice + ASP.NET Core Minimal API + EF Core/PostgreSQL + React SPA. Microservices must be decomposed by bounded context and data ownership, not by entity or CRUD endpoint.

## Source ownership and generation rules

- Business manifest and typed IR are the source of truth; generated files are never manually edited.
- The generation plan declares projects, references, output paths, ownership, and generator steps for the supported profile.
- Starter generation writes into a staging directory before publishing a fresh output directory. The blueprint specifies the target for incremental regeneration and ownership checks.
- Build, tests and architecture conformance are separate gates and reports.
- EF migration generation is reviewable; normal generation must never apply migrations to production.
- GitHub publication is a separate stage and follows main-only, fast-forward policy.

## OSS-first baseline

Reuse NJsonSchema, Scriban, EF Core/Npgsql, dotnet-ef, ASP.NET Core OpenAPI, NSwag, FluentValidation, Stateless, Mapster, Roslyn/MSBuild, Refine, NUnit/xUnit, Testcontainers and Playwright where fit and license-approved. BusinessForge owns the business IR, architecture profile, semantic mapping, safe regeneration, conformance rules and acceptance mapping.

See the target pipeline and ownership contract in the [Architecture Engine design](../engine-blueprint.md).
