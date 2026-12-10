---
name: businessforge-product-design
description: Use when planning a BusinessForge feature, information architecture, wizard, onboarding, UX research, or acceptance criteria before UI implementation.
---

# businessforge-product-design

Start from the [engineering router](../../../docs/engineering-guidelines/README.md), [repository instructions](../../../AGENTS.md) and [pipeline skill](../businessforge-pipeline/SKILL.md). Read [the owning guideline](../../../docs/engineering-guidelines/engineering-principles.md) before implementation. Repository gates and explicit user scope override examples.

## Workflow

Identify actor and goal; ask what prevents the fastest safe completion. Trace the existing route and contract. Specify hierarchy, state, validation and independent acceptance IDs before proposing UI changes. Use a small observation script or fixture for research rather than inventing findings. For visual direction consult `frontend-design` or the existing `businessforge-ux` only if needed.

## Checklist and example

- Confirm scope, acceptance IDs and candidate.
- Record owning files, existing contract and reuse choice.
- Example: For opening a Project, route Designer, ERD and Generation through one Project context; define no-Project, dirty revision, denied and stale-result states. A user should explain where to start and how to recover without knowing the architecture.

## Avoid

Do not propose routes, status labels or keyboard paths as implemented without checking. Do not introduce new requirements through an illustration or a sample template.

## Verify

A screen/journey inventory, actor/permission map, stable acceptance IDs and a decision recording what the user sees and does. Provide site links or file/line evidence for existing claims.
