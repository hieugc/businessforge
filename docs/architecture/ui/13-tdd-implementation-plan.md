# BusinessForge UI Factory — Canonical Design & Implementation Plan (Resolved)

* **Author:** Elephant (hieugc)
* **Date:** 2026-12-11
* **Status:** RESOLVED AFTER GOLDFISH REVIEW (`GF-01..GF-08`)

## Overview

This specification unifies BusinessForge Studio's component catalog, 24-rule ESLint quality engine, 7 executable UI quality gates (`RC-01..RC-07`), Modal/a11y/reflow fixes, and reconciled screen inventory (`ST-01..ST-25`, `AW-01..AW-10`, traceable to `ST-UI-001..025`) without introducing a second frontend framework, router, global state store, or component library.

## 24-Rule ESLint Specification (Zero Double-Counting)

Target: **24 unique configured rules** in `quality/frontend/eslint.config.mjs` (all `'error'`):

* **Group A — React & Correctness (8):**
  1. `no-debugger`
  2. `no-dupe-else-if`
  3. `no-constant-binary-expression`
  4. `no-unsafe-finally`
  5. `no-unreachable`
  6. `no-fallthrough`
  7. `react-hooks/rules-of-hooks`
  8. `react-hooks/exhaustive-deps`
* **Group B — TypeScript Type-Aware (5):**
  9. `@typescript-eslint/no-unused-vars` (with `{ argsIgnorePattern: '^_', varsIgnorePattern: '^_' }`)
  10. `@typescript-eslint/no-explicit-any`
  11. `@typescript-eslint/consistent-type-imports`
  12. `@typescript-eslint/no-floating-promises`
  13. `@typescript-eslint/no-misused-promises` (with `{ checksVoidReturn: { attributes: false } }` or explicit `void` wrappers)
* **Group C — Accessibility (8):**
  14. `jsx-a11y/alt-text`
  15. `jsx-a11y/aria-props`
  16. `jsx-a11y/aria-unsupported-elements`
  17. `jsx-a11y/click-events-have-key-events`
  18. `jsx-a11y/interactive-supports-focus`
  19. `jsx-a11y/label-has-associated-control` (with `{ assert: 'either' }`)
  20. `jsx-a11y/control-has-associated-label` (with `{ ignoreElements: ['audio', 'canvas', 'embed', 'tr', 'video'] }` so unlabeled `<input>`/`<textarea>`/`<select>` are checked without `BFUI102` duplication)
  21. `jsx-a11y/no-static-element-interactions`
* **Group D — BusinessForge Custom Rules (3):**
  22. `businessforge/studio-boundaries`
  23. `businessforge/studio-ui-reuse`
  24. `businessforge/studio-design-tokens` (replaces `studio-ui-standards.mjs` paint/token checks `BFUI201`/`BFUI202`, traversing `ConditionalExpression`/`LogicalExpression` inside `style={...}`; `BFUI101`/`BFUI102` are handled by Group C `jsx-a11y/alt-text` and `control-has-associated-label` + `label-has-associated-control`).

Scope & Generator Exemption:
- `files: ['src/BusinessForge.Studio/src/**/*.ts', 'src/BusinessForge.Studio/src/**/*.tsx', 'src/BusinessForge.Studio/vite.config.ts']`
- `ignores: ['**/node_modules/**', '**/dist/**', '**/generated/**', 'src/BusinessForge.Studio/src/features/template-catalog/CreateForm.tsx']` (generator-owned `CreateForm.tsx` excluded so hand-edits are never required).
- `parserOptions: { projectService: true, tsconfigRootDir: resolve(import.meta.dirname, '../../src/BusinessForge.Studio') }`.

## Detailed Implementation Plan

1. **Dependencies & License Policy (`quality/frontend/`, `config/dependencies/dependency-policy.json`)**:
   - Install `@typescript-eslint/eslint-plugin@8.56.0` (matching `@typescript-eslint/parser@8.56.0`), `eslint-plugin-jsx-a11y@6.10.2`, and `@eslint/compat` (or pin ESLint `9.x` if cleaner — check peer deps with `--ignore-scripts`) via `pnpm --dir quality/frontend add -D --save-exact ... --ignore-scripts`.
   - Record all new direct packages + any transitive non-standard license exceptions (e.g. `language-subtag-registry` `CC0-1.0`) in `config/dependencies/dependency-policy.json`.
   - Update `.github/workflows/verify.yml` `lint` job to install `src/BusinessForge.Studio` frozen lockfile dependencies before running type-aware ESLint.
   - Verify: `dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj -c Release -- audit-dependencies` exits `0`.
2. **24-Rule ESLint Engine & CI/Hook Baseline Guard (`quality/frontend/`, `scripts/quality/`, `.github/workflows/verify.yml`, `.githooks/pre-push`)**:
   - Write RED tests first in `quality/frontend/studio-design-tokens.test.mjs` and `quality/frontend/eslint-24-rules.test.mjs` (asserting exactly 24 unique rules and positive/negative fixtures for all 24 rules using real tsconfig-backed temp files for Group B).
   - Implement `quality/frontend/studio-design-tokens.mjs` and update `quality/frontend/eslint.config.mjs` + `scripts/quality/frontend-lint.sh`.
   - Fix any existing Group A/B/C/D violations in `src/BusinessForge.Studio/src/` incrementally without increasing `studio-ui-reuse-baseline.json`.
   - Fix `.github/workflows/verify.yml` (`work/**` compares against `git merge-base refs/remotes/origin/main HEAD`) and `.githooks/pre-push` (runs `check-studio-ui-reuse-baseline.sh` on `work/*` against `merge-base origin/main`).
3. **Shared Component Catalog (`src/BusinessForge.Studio/src/shared/ui/component-catalog.ts`, `tests/shared-ui/component-catalog.test.mjs`)**:
   - Write RED test in `src/BusinessForge.Studio/tests/shared-ui/component-catalog.test.mjs` (discovered by `scripts/quality/studio-tests.sh shared-ui`) verifying all 14 `shared/ui/*.tsx` primitives are registered with `id`, `name`, `source`, `version`, `category`, `runtimeScope`, `license`, `variants`, `states`, `tokens`, `a11y`, and `slots` matching actual `.tsx` props (`Modal` slot fix, `DataTable` `emptyMessage`, remove feature-owned `bf-guide-3d` from shared catalog).
   - Update `component-catalog.ts` and `studio-ui-reuse.test.mjs` until GREEN.
4. **Modal Focus, Keyboard, Reflow, Theme & Navigation Fixes (`src/BusinessForge.Studio/src/`)**:
   - Keep `<dialog>` mounted in `Modal.tsx` and `GuideModal.tsx` (conditionally rendering children when `open` is true); capture `openerRef` on open and restore focus to `openerRef.current` (or documented fallback) on `Escape`, close button, backdrop click, AND programmatic `open: true -> false`. Add focus-return to `OnboardingModal.tsx` and `DraftDiscardDialog.tsx`.
   - Fix `UserGuideWorkbench.tsx`: convert clickable `<div onClick>` section/step cards to `<button type="button">` and replace hardcoded `280px 1fr` grid with responsive CSS (`1fr` below `768px`); remove false `(3D)` claim where no 3D scene is mounted, and add `prefers-reduced-motion` guard in `GuideScene3D.tsx`.
   - Fix `Tabs.tsx` overflow in `style.css` (`.tabs { overflow-x: auto; max-width: 100%; }`), replace raw hex in `modern.css` `.bf-button--danger` with `--bf-color-danger-*` tokens, and consolidate `PreferencesControls` / `AppShell` unused `theme`/`onThemeChange` props.
   - Add dirty-draft navigation guard to `WorkspaceDashboard.navigate()`, pass `onSignOut` to `AgentWorkbench`/`AgentEvaluationPanel`/`OperationsPanel`, normalize `.toLowerCase()` role checks, and remove `'default-project'` silent fallback.
5. **Executable UI Quality Gates (`scripts/quality/ui-quality-gates.sh`, `.gitignore`, `scripts/README.md`)**:
   - Add `artifacts/quality/` to `.gitignore`.
   - Implement `scripts/quality/ui-quality-gates.sh` running `RC-01..RC-07`, emitting `artifacts/quality/ui-gates-summary.json` with `PASS / FAIL / BLOCKED / NOTRUN` per gate, and registering it in `scripts/README.md`.
   - Expand `tests/E2E/studio-a11y-browser.cjs` (`1024x768`, `200%` zoom, dirty navigation guard, programmatic Modal close) and `tests/E2E/studio-contrast-browser.cjs`.
6. **Documentation, Verification & Post-Implementation Goldfish Review**:
   - Reconcile `docs/architecture/ui/04-studio-information-architecture.md`, `05-studio-screen-specifications.md`, `08-component-contracts.md`, `10-ui-quality-gates.md`, and write `docs/architecture/ui/FINAL-UI-FACTORY-REPORT.md`.
   - Run `bash scripts/quality/frontend-lint.sh`, `bash scripts/quality/studio-tests.sh all`, `pnpm --dir src/BusinessForge.Studio run build`, Playwright browser tests, `bash scripts/quality/ui-quality-gates.sh`, `bash scripts/verify.sh`, and a post-implementation fresh-context Goldfish review.
