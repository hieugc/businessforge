# ADR 0001: Introduce feature-first layers without moving live entry points

> Historical migration record. Use [the current architecture](../../docs/architecture/engine-blueprint.md) and [quality guide](../../docs/operations/quality-gates.md) for today's commands.

Status: accepted for the scaffold. Migration is incremental.

## Decision

The .NET SDK class library template creates BusinessForge.Domain,
BusinessForge.Application, and BusinessForge.Infrastructure. Keep the Domain
independent; Application references Domain; Infrastructure references
Application. The existing Control API remains the executable composition root
and retains its existing GeneratedModels reference until a vertical slice
is migrated and verified. No new packages are required for the scaffold.

The new feature directories show ownership, not implemented behavior.
tools/BusinessForge.ModelGen and studio remain the only executable compiler
and UI; src/BusinessForge.ModelGen and src/BusinessForge.Studio are migration
destinations, not duplicate projects. Existing tests remain where they are
until their test discovery and CI are migrated with them.

## Verification

architecture/rules/scaffold.json records directory ownership and the initial
project reference graph. Python unittest runs the architecture smoke through
the existing Release verification entry point. Build the solution in Release
and smoke the active API and Studio before moving the first vertical slice.

The next port should be a small read-only module generated from its Business
Definition. Existing workspace authentication, trusted profile selection,
and worker orchestration are not generated or replaced by this step.
