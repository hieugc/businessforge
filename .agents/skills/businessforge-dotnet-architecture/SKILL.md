---
name: businessforge-dotnet-architecture
description: Use when designing or reviewing a C# or ASP.NET Core BusinessForge API, typed interface, use case, worker, validation, DI composition, or runtime boundary.
---

# businessforge-dotnet-architecture

Start from the [engineering router](../../../docs/engineering-guidelines/README.md), [repository instructions](../../../AGENTS.md) and [pipeline skill](../businessforge-pipeline/SKILL.md). Read [the owning guideline](../../../docs/engineering-guidelines/backend-guidelines.md) before implementation. Repository gates and explicit user scope override examples.

## Workflow

Inspect the pinned SDK and one existing endpoint → use case → port → adapter. Record typed callers and statuses, authorization scope, validation and cancellation. Add interface and acceptance-derived RED before implementation. Use `dotnet-webapi` for HTTP specifics and `csharp-expert` as a reference only when its narrower routing is needed.

## .NET-specific implementation

- Inspect [global.json](../../../global.json) and [Directory.Packages.props](../../../Directory.Packages.props). Reuse approved framework facilities and packages; do not upgrade incidentally. Compile typed boundaries before acceptance RED; avoid interfaces for local helpers without a boundary. Interface-only requests stop after compiling declarations.
- Endpoints bind, authorize, call use cases and map typed outcomes. Domain owns invariants, Application owns orchestration/ports, Infrastructure owns I/O and composition owns DI. Never expose EF entities or duplicate error envelopes.
- Preserve workspace/resource authorization, ProblemDetails, revision and idempotency rules; test denied membership and stale revisions. Propagate cancellation. Route database or generation-specific changes to their owning specialist rather than duplicate their rules.

## Checklist and example

- Confirm scope, acceptance IDs and candidate.
- Record owning files, existing contract and reuse choice.
- Example: A new job operation accepts pinned Project/revision inputs, verifies membership/resource authorization, calls an Application port, then maps an existing typed result. Record replay, cancellation and diagnostics behavior.

## Avoid

No new service architecture, CQRS/Mediator, parallel error envelope or public DTO copy if contracts already solve the problem. Never treat an endpoint-local mock as evidence a real worker or DB ran.

## Verify

Compile the typed contract. Run the affected Release suite with a verified nonzero filter: `dotnet test tests/BusinessForge.ControlApi.Tests -c Release --filter '<verified-filter>' -nodeReuse:false` or the Engine tests when applicable. Run `bash scripts/quality/architecture-check.sh backend` for changed boundaries. Record request outcome, denied path and repo-specific error code; do not claim integration from unit tests.
