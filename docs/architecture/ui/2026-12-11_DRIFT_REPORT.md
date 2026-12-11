# BusinessForge UI Architecture — Drift Report

* **Date:** 2026-12-11
* **Author:** Elephant (reconciled against `main` @ `98c0b60` + local working tree)
* **Target Directory:** `docs/architecture/ui/`

## `08-component-contracts.md` & `component-catalog.ts`

* **[High] Missing implementation**: `STUDIO_COMPONENT_CATALOG` registers only 7 descriptors (`bf-button`, `bf-form-field`, `bf-panel`, `bf-tabs`, `bf-data-table`, `bf-modal`, `bf-guide-3d`) while 8 of the 14 shared UI components in `src/BusinessForge.Studio/src/shared/ui/` (`AppShell`, `Badge`, `BrandLogo`, `EmptyState`, `Icon`, `PageHeader`, `StatusMessage`, `ThemePicker`) are unregistered, and `bf-guide-3d` is a feature component rather than a shared primitive.
  * Design: `docs/architecture/ui/08-component-contracts.md` and `docs/specs/BF-COMPONENT-CATALOG-01/ui-component-reuse.md`
  * Code: `src/BusinessForge.Studio/src/shared/ui/component-catalog.ts:11-19` vs `src/BusinessForge.Studio/src/shared/ui/*.tsx` (14 files)
  * Priority: Agents and catalog tests (`CC-T02`) rely on `STUDIO_COMPONENT_CATALOG` as the canonical shared primitive registry.
  * Proposed action: Code change (reconcile `STUDIO_COMPONENT_CATALOG` with all 14 shared primitives and update `08-component-contracts.md`).

* **[Medium] Missing implementation**: `GuideModal` has unreachable `dialog.close()` in `useEffect` because `if (!open) return null;` unmounts `<dialog>` first, so parent-driven `open=false` drops focus instead of restoring it to `openerRef`.
  * Design: `docs/architecture/ui/08-component-contracts.md:55` (Modal traps focus, Escape cancels and focus returns)
  * Code: `src/BusinessForge.Studio/src/features/guide/GuideModal.tsx:25-34, 73`
  * Priority: Keyboard/a11y focus restoration contract is broken on programmatic close.
  * Proposed action: Code change.

## `10-ui-quality-gates.md` & `quality/frontend/`

* **[High] Missing implementation**: ESLint currently configures only 9 rules (`no-debugger`, `no-dupe-else-if`, `no-constant-binary-expression`, `no-unsafe-finally`, `no-unreachable`, `react-hooks/rules-of-hooks`, `studio-boundaries`, `studio-ui-reuse`, `studio-ui-standards`), missing `no-fallthrough`, `react-hooks/exhaustive-deps`, all 5 `@typescript-eslint/*` rules, and all 8 `jsx-a11y/*` rules (24-rule target).
  * Design: Target 24 ESLint rules (Groups A/B/C/D) and `docs/architecture/ui/10-ui-quality-gates.md`
  * Code: `quality/frontend/eslint.config.mjs:14-24`, `quality/frontend/package.json:6-11`
  * Priority: Missing type-aware TypeScript and `jsx-a11y` enforcement leaves hooks dependencies, unsafe promises, and static a11y gaps unguarded.
  * Proposed action: Code change.

* **[Medium] Unexplained deviation**: `.github/workflows/verify.yml:55-64` compares `github.event.before` on `work/**` pushes, allowing a second push on a `work/**` branch to pass even if the branch remains above `main`'s `studio-ui-reuse-baseline.json`; `.githooks/pre-push:42` only checks `refs/heads/main`.
  * Design: `docs/specs/BF-COMPONENT-CATALOG-01/ui-component-reuse.md:29`
  * Code: `.github/workflows/verify.yml:55-64`, `.githooks/pre-push:42`
  * Priority: Legacy reuse baseline cap can be bypassed on `work/**` repeat pushes.
  * Proposed action: Code change.

* **[Medium] Missing implementation**: `studio-ui-standards.mjs` skips conditional/logical/spread `style` objects, misses `useId()` variable `htmlFor`/`id` matching at file scope, and flags `<input type="submit|button|reset|image">` with `BFUI102`.
  * Design: `docs/specs/BF-COMPONENT-CATALOG-01/ui-component-reuse.md:39-41`
  * Code: `quality/frontend/studio-ui-standards.mjs:100-127`
  * Priority: Causes both false positives on valid React `useId()` forms and false negatives on conditional inline styles.
  * Proposed action: Code change.

* **[Medium] Missing implementation**: `RC-01..RC-07` UI quality gates exist only as proposed table rows in `10-ui-quality-gates.md` without a unified executable gate runner or machine-readable evidence output.
  * Design: `docs/architecture/ui/10-ui-quality-gates.md:5-15`
  * Code: `scripts/quality/` (has `frontend-lint.sh`, `studio-tests.sh`, `cleanroom-accept.sh`, no `ui-quality-gates.sh`)
  * Priority: Without executable `RC-01..RC-07` reporting, UI gate status cannot be verified deterministically.
  * Proposed action: Code change.

## `04-studio-information-architecture.md` & `05-studio-screen-specifications.md`

* **[High] Design drift**: `04-studio-information-architecture.md` and `01-current-state-audit.md` predate the implemented `AgentWorkbench`, `AgentEvaluationPanel`, `OperationsPanel`, `SpecificationFactoryPanel`, `ImplementationFactoryPanel`, `AgentManagementPanel`, and the 8-item `AppShell` navigation (`overview`, `projects`, `templates`, `factory`, `agent-workbench`, `agent-evaluation`, `operations`, `guide`).
  * Design: `docs/architecture/ui/04-studio-information-architecture.md`
  * Code: `src/BusinessForge.Studio/src/shared/ui/AppShell.tsx`, `src/BusinessForge.Studio/src/app/shell/WorkspaceDashboard.tsx`
  * Priority: Readers consulting `04` or `05` see outdated navigation and missing Agent Platform (`AW-01..AW-10`) classifications.
  * Proposed action: Design correction (update `04` / `08` / `10` and write `13-tdd-implementation-plan.md`).
