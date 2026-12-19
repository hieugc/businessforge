# ADR 0005: Studio feature ownership and independent design system

**Status: Proposed; architecture direction, not approval of a file migration.**
Builds on [ADR 0003](0003-studio-feature-boundaries.md) and
[ADR 0004](0004-ui-design-system-boundaries.md). See the
[reference and dependency review](../../docs/specs/studio-reference-review.md).

## Decision

Prefer Feature-First + Composition + Dependency Inversion. Keep related
feature files close, make ownership obvious, minimize coupling, and keep one
source for a contract, derived state or token. Judge outcomes, not folder count.

- `app/` owns composition, entry and session lifetime; no business rules.
- `features/` owns local state and implementation. Other features consume
  a deliberate public typed contract, or compose through the parent. Existing
  policy-approved edges are transitions, not blanket exceptions.
- `shared/ui` is truly reusable presentation, not a second token source;
  `shared/design-system` consumes the approved visual design source. Feature
  CSS/assets stay with the owning feature.
- Keep API access at the known boundary. Feature ports represent meaningful
  variation or test seams, not abstractions for every component. Generated
  artifacts are compiler-owned; tests are grouped by behavior, not hierarchy.
- Create `navigation/`, `hooks/`, `utilities/` or a feature subfolder only
  when there is real content and ownership. Retain React/TS/Vite/CSS and
  local state. No new runtime, router, global store or UI library.

## Consequences and verification

No move while agents own overlapping paths. Scope first, migrate one slice
with exact regression coverage, and prove ownership of tests and imports.
A clean dependency scan is not browser acceptance. Canonical tokens and
independent output are specified in [BF-THEME-01](../../docs/specs/BF-THEME-01/README.md).
