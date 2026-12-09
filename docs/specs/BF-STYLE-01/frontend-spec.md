# Frontend Technical Specification — BF-STYLE-01

## 1. Screen and route

No Studio routes, UI screen, viewport, token or generated-app changes. Only lint quality, phase 2.

## 2. Component tree

No component changes. Existing ESLint config and test fixtures are the tooling tree.

## 3. State ownership

No UI state change; candidate source and the locked toolchain provide lint inputs.

## 4. User actions and function call graph

No user action changes. Existing frontend-lint.sh → ESLint → current hooks plugin; qualify exhaustive-deps with a stale-closure test first.

## 5. API contract

No change to OpenAPI/transport/client contract.

## 6. Permission matrix

No change to roles or UI permissions.

## 7. Required UI states

No app UI state changes. CLI distinguishes pass, rule violation and missing tools.

## 8. Accessibility and interaction

No change to accessibility or interactions.

## 9. Browser acceptance

Browser benchmark and screenshots are out of scope. Run focused lint fixtures for valid and invalid hooks; do not configure automatic effect dependency fixes.

## 10. Reuse and ownership

Reuse quality/frontend/eslint.config.mjs, frontend-lint.sh and locked react-hooks plugin. No second configuration or formatter this phase.

## 11. Non-goals and unresolved questions

Do not touch concurrent Guide UI. Qualify existing violations and separate phased TS formatting if needed.
