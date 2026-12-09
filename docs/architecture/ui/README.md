# BusinessForge UI specification

**Status: current Studio layout plus proposed design targets.** Read [Studio layout](02-ui-architecture.md#studio-layout-shell-standards-and-feature-ownership) for the local feature-first layout and [current-state audit](01-current-state-audit.md) for evidence boundaries. Unapproved theme rollout, generated frontend and MCP plans remain proposals. No business, API, data or generation contract changed here.

| Start here | Purpose |
| --- | --- |
| [Studio showcase screen catalog](../../specs/BF-STUDIO-UI-01/README.md) | Three reference boards, screen behavior, design tokens and acceptance scenarios |
| [01 Current-state audit](01-current-state-audit.md) | What is wired, partial, prototype or not available |
| [02 UI architecture](02-ui-architecture.md) | Project boundaries, call paths, and [Studio maintainability patterns](02-ui-architecture.md#d-maintainability-patterns-for-studio-proposed-extension) |
| [03 Design system](03-design-system.md) | Canonical token values and per-surface ownership |
| [04 Studio information architecture](04-studio-information-architecture.md) | Navigation, screen inventory and permissions |
| [UIX-04 filled pipeline spec](../../specs/UIX-04/README.md) | Seven real templates filled for Sign In/Projects; DRAFT for review |
| [05 Studio screens](05-studio-screen-specifications.md) | Layout, actual calls, states and acceptance IDs |
| [06 Generated UI](06-generated-app-ui.md) · [07 MCP UI](07-mcp-app-ui.md) | Separate application surfaces and contracts |
| [08 Component contracts](08-component-contracts.md) | Shared primitives, interfaces and feature owners |
| [09 Accessibility and responsive](09-accessibility-responsive.md) · [10 Quality gates](10-ui-quality-gates.md) | Verification matrix, fixtures and evidence |
| [11 Implementation handoff](11-implementation-handoff.md) | Dependency order, traceability and review gates |
| [Reference audit and migration](../../specs/studio-reference-review.md) | Ownership, dependency evidence, future-only migration plan |

[Business baseline](../business-baseline.md), [Engine blueprint](../engine-blueprint.md), [Studio contracts](../../contracts/frontend-studio.md) and [Visualization](../platform/visualization.md) retain ownership of business and API behavior. Capture task-specific details using the existing [frontend specification template](../../../config/agent-pipeline/templates/frontend-spec.md). [ADR 0004](../../../architecture/adr/0004-ui-design-system-boundaries.md) is proposed, not accepted.

The first implementable slice is tokens, primitives and Sign In → Projects → open a Workbench. The generated frontend and MCP panel adopt independently after review; they never load Studio's runtime. Do not infer capability from a task label or fixture. Do not start implementation until the reviewer resolves the open design decisions in the handoff.
