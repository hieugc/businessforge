# Architecture and component boundaries

```mermaid
flowchart TB
  U[Studio React + Refine] --> API[Control API .NET / ASP.NET Core]
  API --> DB[(Metadata DB: EF Core + Npgsql)]
  API --> W[BackgroundService Worker]
  W --> SC[Business Definition + Typed IR]
  SC --> NS[NJsonSchema validation / model generation]
  SC --> BG[EF Core + Scriban backend generation]
  SC --> OA[OpenAPI + NSwag]
  OA --> FG[React resources / typed client]
  SC --> EG[Stateless workflows + business test scenarios]
  BG --> A[Generated Project Repo]
  FG --> A
  EG --> A
  W --> G[GitHub Direct Main Push]
  A --> C[Roslyn / TypeScript Source Index]
  C --> U
  W --> O[OpenTelemetry]
```

## Platform repository

`src/BusinessForge.ControlApi` is an initial health and project catalog API; `tools/BusinessForge.ModelGen` is a real small schema-based C#/TS type generator. `BusinessForge.Build.proj` is an MSBuild orchestrator. The eventual orchestration worker, business compiler, EF migration generator and graph indexer are tasks, not shipped implementations.

## Separation

- **Control plane**: workspace/project registry, drafts, repo binding, audit, jobs, roles.
- **Generation plane**: isolated per-project checkout of main, generator and test runners, artifact mapping.
- **Application plane**: generated software, database, frontend, workers; each project owns its own repo.
- **Runtime plane**: Aspire demo or production deployment outside generation.

## Source ownership

Generated files have stable markers and must be safely replaceable. Custom code lives in extension points or separate files; regeneration must not overwrite or silently bypass it. Generated inputs are revisioned business manifests, not uncontrolled runtime YAML. Use deterministic templates and output hashing.

## Source and dependency graph

Business IDs, API routes, symbol IDs, file spans, and Git SHA form a unified graph. Compile-time C# analysis uses Roslyn, frontend TypeScript compiler API, execution traces supplement dynamically dispatched calls. Static call graph is evidence, not proof of every possible runtime path.

## Project registry and isolation (P0)

The Control API discovers existing manifests under `business/projects/<slug>.json` and persists a local registry index at `.businessforge/projects.json`. New projects receive an isolated manifest file and a separate settings file at `.businessforge/project-settings/<slug>.json`. Registry metadata and settings are workspace-local and must not be committed as application secrets or platform source.

Project IDs are lowercase slugs, not filesystem paths. Every manifest/settings path is resolved under its configured directory; callers cannot supply an arbitrary path. Project settings are independently stored and validated per project (database provider, build configuration, backend generation and frontend generation). The metadata database migration is a separate task (F-05).

## OSS-first technology baseline

The accepted component/license decision is recorded in [ADR-001](12-oss-first-architecture.md) and the [resource matrix](11-resources.md).

- Backend: CleanArchitecture MIT template, normalized for dependency licenses; ASP.NET Core Identity/JWT/policies, EF Core + Npgsql, FluentValidation, Mapster, Stateless.
- Schema/code generation: NJsonSchema + Scriban; Roslyn for source/symbol analysis.
- Frontend: existing React/Vite + Refine; NSwag-generated TypeScript clients; React Flow for the graph canvas.
- Jobs/observability: .NET BackgroundService, Quartz.NET only for recurring schedules, OpenTelemetry.
- Tests: NUnit or xUnit, Testcontainers, Playwright and Vitest.

Do not duplicate infrastructure that these packages already provide. BusinessForge owns the Business Definition, typed IR, semantic rules, feature/execution graph, adapters, safe incremental generation and acceptance-scenario mapping.
