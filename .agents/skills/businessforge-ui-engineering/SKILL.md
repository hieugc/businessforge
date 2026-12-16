---
name: businessforge-ui-engineering
description: Use when implementing or reviewing Studio React/TypeScript, design tokens, dialogs, forms, tables, canvases, responsive layout, accessibility, or browser behavior.
---

# businessforge-ui-engineering

Start from the [engineering router](../../../docs/engineering-guidelines/README.md), [repository instructions](../../../AGENTS.md) and [pipeline skill](../businessforge-pipeline/SKILL.md). Read [the owning guideline](../../../docs/engineering-guidelines/frontend-guidelines.md) before implementation. Repository gates and explicit user scope override examples.

## Workflow

Find the existing feature boundary, component and gateway. Prefer existing tokens and primitives. Define typed props, slots and state transitions, then a behavior test before implementation. Test at desktop and narrow sizes, keyboard/focus, colors, locale, and error/loading when affected. Consult composition for real API complexity, web-design-guidelines for review, building-components for primitives, or React best practices when there is measured rendering/network evidence.

For BF-STUDIO-UI-01 adoption, read the verified local Support checkout described in [agent context](../../../docs/guides/agent-context.md). Merge the relevant Support JSX and CSS into the existing Studio components and semantic tokens. Use Support's backend handoff to identify capability needs and verify them against actual production routes and gateways.

## React-specific implementation

- Trace route → feature → existing [session API gateway](../../../src/BusinessForge.Studio/src/shared/api/session-api.ts) → canonical contract. Change templates for generated UI, not generated output. Keep business rules authoritative in the backend.
- Keep shell composition separate from feature behavior; reuse public feature boundaries, typed props and semantic tokens. Do not copy DTOs or create a parallel Flow schema.
- Keep rendering pure and state minimal; derive values during render. Effects synchronize external systems; guard stale requests, use stable keys, and add memoization only with evidence.
- Preserve revision checks, API errors and permission boundaries. Cover loading, empty, success, error and conflict; VI/EN, light/dark/system, keyboard, touch and narrow layouts. For drag/drop verify actual output data and keyboard alternatives. Use the pinned pnpm lockfile.

## Checklist and example

- Confirm scope, acceptance IDs and candidate.
- Record owning files, existing contract and reuse choice.
- Example: For Flow, render a read-only ERD, open a dialog for the editable Flow, return focus on close, scope tours to visible targets, and verify no lost Project context. Reuse React Flow rather than a second graph engine.

## Avoid

No Next.js-only API on Vite; no generic new UI kit, cross-feature internal import, visual redesign pretending to be a bugfix, or screenshots as sole evidence.

## Verify

Name the component/contract, relevant scoped Studio suite and Playwright case. Confirm selected tests with `bash scripts/quality/studio-tests.sh --list <group>`, then run the group. Add `bash scripts/quality/frontend-lint.sh` and `pnpm --dir src/BusinessForge.Studio run build` as applicable. Record viewport, real vs mocked API and observed accessibility behavior.
