---
name: businessforge-senior-dotnet
description: Use when planning, implementing, or reviewing BusinessForge C#, ASP.NET Core, EF Core/PostgreSQL, ModelGen, Engine, worker, or backend tests.
---

# Senior .NET for BusinessForge

Start with the [pipeline skill](../businessforge-pipeline/SKILL.md) Step 0. This skill adds engineering checks, not approval gates. Follow [AGENTS.md](../../../AGENTS.md), the [fullstack skill](../businessforge-fullstack/SKILL.md), and the [runtime blueprint](../../../docs/architecture/engine-blueprint.md#five-runtime-layers). Review only for review requests; don't edit runtime code for a spec-only task.

## Upstream reference

For HTTP endpoints, OpenAPI, or structured API errors, use [dotnet-webapi](../dotnet-webapi/SKILL.md) as a targeted reference. It does not replace repo contracts and does not apply to EF Core, ModelGen, or other non-HTTP work.

## Before implementation

1. Trace one comparable slice: endpoint → Application use case/port → Domain invariant → Infrastructure adapter. Document the actual call chain, owned files, existing interfaces, and acceptance case IDs. Use pipeline discovery and narrow symbol searches instead of loading whole projects.
2. Reuse the existing framework facility, approved dependency, generator, or versioned template before writing custom code. Keep business schema and generated contracts synchronized. Read the SDK and package pins from [global.json](../../../global.json) and [Directory.Packages.props](../../../Directory.Packages.props); don't upgrade them incidentally.
3. For a real cross-layer boundary, write and compile the typed C# contract first, then write the acceptance-derived test and run it to observe the expected failure. Don't create interfaces for local helpers without a boundary. If asked for interfaces only, stop after compiling those declarations.

## Implementation and review

- Endpoints bind, authorize, call the use case and map the result. Put invariants in Domain, orchestration and ports in Application, persistence and integrations in Infrastructure, and DI in composition. Don't return EF entities or add a second error envelope.
- Scope reads and writes to the verified workspace and resource. Preserve the existing ProblemDetails/error-code contract. Test denied membership and stale revisions when applicable; don't turn missing state into demo data.
- Propagate cancellation on I/O. Keep queries projected and bounded. Choose an explicit transaction boundary for related writes; preserve the job/revision idempotency contract where it applies. Review migration SQL separately; don't apply destructive migrations as a side effect.
- For Engine/ModelGen, keep Flow, Workflow and GenerationPlan separate. Keep fixed emitter text in constants/templates, never patch generated files by hand, and verify two renders of identical input produce identical output.

## Focused proof

Run the affected suite in Release with a verified test filter, e.g. `dotnet test tests/BusinessForge.ControlApi.Tests -c Release --filter '<verified-filter>' -nodeReuse:false`. Use `tests/BusinessForge.Engine.Tests` for Engine cases. Run `bash scripts/quality/architecture-check.sh backend` for backend boundary changes. Record each acceptance case, command and result; don't report a zero-test filter or a unit-only run as proof of integration. Follow the pipeline for handoff and release checks.
