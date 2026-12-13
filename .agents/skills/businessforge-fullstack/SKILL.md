---
name: businessforge-fullstack
description: Use only when a BusinessForge change crosses two or more actual contract boundaries (Business IR, API, persistence, React or generated artifacts). Coordinates specialists without duplicating their rules.
---

# Cross-layer integration

Follow the [pipeline](../businessforge-pipeline/SKILL.md) and [engineering router](../../../docs/engineering-guidelines/README.md). Do not re-run pipeline setup for each specialist. SPEC remains documentation-only.

1. Map acceptance IDs from the [feature contract](../../../docs/contracts/README.md) to canonical business IDs, typed interface, callers, API, persistence and UI. Identify the owner at each boundary; compile shared contracts before implementation. Do not register placeholder adapters or switch live call sites before the implementation and tests exist.
2. Trace the actual path using [fullstack code map](../../../docs/guides/fullstack-workflow.md) and bounded discovery. Record existing types and the smallest cross-layer slice. Keep canonical contracts synchronized and follow AGENTS.md dependency/reuse and source-size policy.
3. Load only the needed owning specialist for each stage from the router (product, UI, .NET, data, generation), plus quality engineering for BUILD. Do not load deprecated aliases or all specialists together.
4. Verify the same pinned business predicate across the affected boundaries. Record accepted/denied cases, real persisted state and browser evidence where required, and independent review on the same candidate. Use the specialist's scoped commands, not a separate duplicated checklist.

For structured errors or missing revisions, fail explicitly rather than silently fall back to mock data or loose files.
