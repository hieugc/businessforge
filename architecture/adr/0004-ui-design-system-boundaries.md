# ADR 0004: Separate UI runtimes with one semantic token specification

**Status:** Proposed · **Date:** 2026-12-09 · **Supersedes:** none.

## Context

Studio, standalone generated apps and MCP host views serve different actors and run in different environments. Current CSS literals drift. Sharing Studio's React runtime/styles would couple standalone outputs to a local workspace application, and conflict with host styling for MCP.

## Proposed decision

1. Use one versioned definition of semantic tokens and a reviewed v1 light baseline. Project CSS into Studio and standalone templates at build/generation time, not through runtime imports. Verify output fingerprints and token availability.
2. Studio owns shared presentation primitives; feature modules own data and interactions. The accepted feature dependencies remain in [ADR 0003](0003-studio-feature-boundaries.md). Generated components are template-owned or custom-owned by existing contract, not Studio components.
3. MCP host tokens take precedence. A scoped alias layer can supply fallbacks; do not add global resets, a Studio shell or remote font requests.
4. Themes remain presentation metadata. V1 has one default; don't change business schemas, IR or GenerationPlan to land tokens. Versioned customer overrides require a separate approved input contract and rollback path. Existing outputs retain their current style until explicit regeneration.
5. Require contrast, keyboard, visual fixture and standalone export evidence before calling the rollout complete. Reuse existing pnpm, .NET and Playwright checks; no new framework or Git hooks in the specification task.

## Alternatives considered

- Shared runtime UI package: premature and breaks independence; reconsider only after clear distribution/consumer ownership and independent build evidence.
- Duplicate CSS literals per surface: fast initially but no drift control.
- Adopt new component/route framework: unnecessary for first slice; revisit only with fit/license evidence.

## Consequences and approval conditions

Separate bundles may implement visually similar components, but common tokens and acceptance should agree. Resolve the proposed locale, token storage/renderer and supported runtime boundaries in [the handoff](../../docs/architecture/ui/11-implementation-handoff.md) before code. Accepting this ADR does not authorize a deployment, DB change or publishing.
