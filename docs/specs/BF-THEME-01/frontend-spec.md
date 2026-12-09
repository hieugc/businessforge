# Frontend Technical Specification — BF-THEME-01

## 1. Screen and route

Studio app shell and generated QueryShell. Existing routes, state and workspace behavior unchanged.

## 2. Component tree

Studio mount loads tokens before shell CSS. Generated main imports its own bundled snapshot; both use semantic variables.

## 3. State ownership

No new theme state; versioned light default only.

## 4. User actions and function call graph

CSS references semantic variables; no HTTP operation, business action or role check added.

## 5. API contract

No API contract changes.

## 6. Permission matrix

Existing platform and generated permissions unchanged; theme not an auth control.

## 7. Required UI states

Use current states and components; preserve visible focus and error text. Improve input outline boundary by using the existing control-border token.

## 8. Accessibility and interaction

Validate selected WCAG 2.2 AA text/control contrast pairs; no full AA conformance claim.

## 9. Browser acceptance

Build Studio and generated starter. Browser visual/full AT evidence is separate from token math and build.

## 10. Reuse and ownership

Reuse shared/design-system CSS, currently in local workspace; style code does not live in features unless feature-owned.

## 11. Non-goals and unresolved questions

No dark mode, component framework, live font loading or cross-runtime Studio imports.
