---
name: businessforge-ui-engineering
description: Use when implementing or reviewing Studio React/TypeScript, design tokens, dialogs, forms, tables, canvases, responsive layout, accessibility, or browser behavior.
---

# businessforge-ui-engineering

Start from the [engineering router](../../../docs/engineering-guidelines/README.md), [repository instructions](../../../AGENTS.md) and [pipeline skill](../businessforge-pipeline/SKILL.md). Read [the owning guideline](../../../docs/engineering-guidelines/frontend-guidelines.md) before implementation. Repository gates and explicit user scope override examples.

## Workflow

Find the existing feature boundary, component and gateway. Prefer existing tokens and primitives. Define typed props, slots and state transitions, then a behavior test before implementation. Test at desktop and narrow sizes, keyboard/focus, colors, locale, and error/loading when affected. Consult composition for real API complexity, web-design-guidelines for review, building-components for primitives, or React best practices when there is measured rendering/network evidence.

## Checklist and example

- Confirm scope, acceptance IDs and candidate.
- Record owning files, existing contract and reuse choice.
- Example: For Flow, render a read-only ERD, open a dialog for the editable Flow, return focus on close, scope tours to visible targets, and verify no lost Project context. Reuse React Flow rather than a second graph engine.

## Avoid

No Next.js-only API on Vite; no generic new UI kit, cross-feature internal import, visual redesign pretending to be a bugfix, or screenshots as sole evidence.

## Verify

Name the component/contract, relevant scoped Studio suite and Playwright case, record viewport, real vs mocked API, and the observed accessibility behavior.
