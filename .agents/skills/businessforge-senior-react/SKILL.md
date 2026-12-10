---
name: businessforge-senior-react
description: Use when planning, implementing, or reviewing BusinessForge Studio or generated React/TypeScript UI, components, hooks, client state, rendering, or frontend tests.
---

# Senior React for BusinessForge

Start with the [pipeline skill](../businessforge-pipeline/SKILL.md) Step 0. Follow [AGENTS.md](../../../AGENTS.md), the [fullstack skill](../businessforge-fullstack/SKILL.md), and the [UI architecture](../../../docs/architecture/ui/02-ui-architecture.md). For visual or interaction decisions, also use [businessforge-ux](../businessforge-ux/SKILL.md). Spec-only stays spec-only.

## Upstream reference

For React rendering, request waterfalls, or bundle performance, use [vercel-react-best-practices](../vercel-react-best-practices/SKILL.md). Read only the relevant Vite-compatible rules; do not introduce Next.js or new dependencies.

## Before implementation

1. Trace the existing route → feature → API gateway → contract. Identify the component, hook, design token or generator to reuse, and name the affected test groups. Distinguish Studio from generated applications; change generator inputs/templates for generated UI, not its output.
2. Define typed props, states and API contracts from the approved spec and canonical contracts, not a parallel DTO or Flow schema. Write an acceptance-derived failing test before behavior changes. Keep business decisions and validation authoritative in the backend.
3. Keep the app shell for composition, features for their own behavior, and shared UI for genuinely reusable components. Respect public feature boundaries; don't import another feature's internals or create folders with no clear ownership.

## Implementation and review

- Keep render pure and state minimal; derive values during render. Effects synchronize with external systems, not data derivable from props. Guard against stale responses when inputs change; use stable domain keys. Add memoization only when profiling supports it.
- Use the existing [session API gateway](../../../src/BusinessForge.Studio/src/shared/api/session-api.ts) and documented typed contracts. Model loading, empty, success, error and conflict explicitly. Preserve API error codes, revision checks, permission boundaries and real failure states.
- Reuse design-system tokens and existing components. Cover VI/EN, light/dark/system, focus, keyboard operation and narrow layouts for changed interactions. For drag-and-drop, include a keyboard alternative; check the data produced, not just the rendered nodes.
- Use the pinned pnpm version and lockfile; don't introduce a state library, router or alternate component framework just to solve a local problem.

## Focused proof

Use `bash scripts/quality/studio-tests.sh --list <group>` to confirm which tests will run, then `bash scripts/quality/studio-tests.sh <group>`. Add `bash scripts/quality/frontend-lint.sh` and `pnpm --dir src/BusinessForge.Studio run build` as applicable. Keep unit tests behavior-focused; for changed keyboard, drag or route behavior verify in the existing browser setup when available. Report exact scope, commands, results and what wasn't run. Follow the pipeline for handoff and release checks.
