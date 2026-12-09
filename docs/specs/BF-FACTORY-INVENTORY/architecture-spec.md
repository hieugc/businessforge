# Architecture and Ownership Specification — BF-FACTORY-INVENTORY

## Placement and verification

Keep fixture work under `tests/BusinessForge.Engine.Tests`, `tests/BusinessForge.ControlApi.Tests` or `tests/E2E` according to ownership. Source contracts are the existing Business Definition, Studio adapters, Control API and starter reports. The workspace database supplies the pinned revision and selected seed records to the [shared generation path](../factory-acceptance.md#manifest-driven-acceptance).

## Actual project graph

~~~mermaid
flowchart LR
    S[Studio Workbench] --> C[Control API + workspace authorization]
    C --> W[Metadata + GenerationWorker]
    W --> M[Engine and ModelGen]
    M --> Z[Verified scoped source ZIP]
    Z --> N[Fresh standalone .NET and React]
    N --> P[Disposable PostgreSQL fixture]
~~~

## Dependency matrix

| Edge | Allowed / proof |
| --- | --- |
| Studio → Control API | Existing scoped HTTP only |
| Worker → Engine/ModelGen | Pinned contract and attempt-scoped output |
| Extracted generated app → Studio/Engine or local assets | Forbidden at runtime; clean-room evidence |
| Generated app → its test DB | Allowed with explicit disposable target; no main DB writes or migration |


## Ownership

The job owns an immutable snapshot of the database revision and selected seed records. Compiler owns generated files; permitted `Custom/` files are carried byte-for-byte. Report/state outputs are test artifacts and must not include tokens, private user data or env files.

## Impact graph

Changes should affect test harness/fixtures and evidence first. Check worker report semantics, source inventory, build and runtime capabilities. Versioned business/auth decisions require separate approval; do not reference source paths outside declared ownership when implementing.

## Required checks

Reuse current Release reflection/conformance gates, no missing artifact bypass, exact workspace/attempt and SHA verification, frozen clean-room build, independent schema/runtime and two-output comparison. See [shared factory acceptance](../factory-acceptance.md).
