# EGM Goldfish Resolution Log — BusinessForge UI Factory

* **Date:** 2026-12-11
* **Reviewers Executed:** `GF-01/GF-04` (`egm-zoom-out`), `GF-02/GF-05` (`egm-design`), `GF-03/GF-07` (`egm-codebase-details`), `GF-06/GF-08` (`egm-implementation-readiness`).

| Finding IDs | Severity | Resolution | Action Taken in Plan / Implementation |
|---|---|---|---|
| `GF03-01` | BLOCKER | **PROPOSE FIX** | Pin `@typescript-eslint/eslint-plugin@8.56.0` + `eslint-plugin-jsx-a11y@6.10.2` + `@eslint/compat` (or ESLint 9.x) and verify `eslint --max-warnings 0` runs cleanly. |
| `GF03-02`, `GF-08-03` | BLOCKER | **PROPOSE FIX** | Use `--save-exact` and update `config/dependencies/dependency-policy.json` (`decisions` + any `resolvedLicenseExceptions` such as `CC0-1.0`); verify `audit-dependencies` exits `0`. |
| `GF03-03`, `GF-08-02`, `GF-02-01` | BLOCKER | **PROPOSE FIX** | Enumerated all 24 unique ESLint rules, added `CreateForm.tsx` override, added `src/BusinessForge.Studio` install to `verify.yml` `lint` job, configured `control-has-associated-label` for `<input>`/`<textarea>`/`<select>` so `BFUI102` coverage is preserved without double counting, and updated `frontend-lint.sh`. |
| `GF03-04` | BLOCKER | **PROPOSE FIX** | Scoped `eslint.config.mjs` `files` to `src/` + `vite.config.ts`, set `tsconfigRootDir`, and use real tsconfig-backed temp files in `eslint-24-rules.test.mjs`. |
| `GF-08-01`, `GF-02-02`, `GF-03-06` | BLOCKER | **PROPOSE FIX** | Moved catalog test to `src/BusinessForge.Studio/tests/shared-ui/component-catalog.test.mjs` so `studio-tests.sh` discovers and executes it. |
| `GF-06-01`, `GF-02-05`, `GF03-08` | BLOCKER / MAJOR | **PROPOSE FIX** | Keep `<dialog>` mounted in `Modal.tsx` and `GuideModal.tsx`, capture/restore `openerRef` on all close paths (including `open: true -> false`), and add focus-return to `OnboardingModal.tsx` / `DraftDiscardDialog.tsx`. |
| `GF-06-02`, `GF-02-08` | BLOCKER / MAJOR | **PROPOSE FIX** | Convert `UserGuideWorkbench` clickable `<div>` cards to `<button type="button">`, make grid responsive below `768px`, add `.tabs { overflow-x: auto }`, add `prefers-reduced-motion` check in `GuideScene3D.tsx`, fix `.bf-button--danger` raw hexes in `modern.css`. |
| `GF-02-03` | BLOCKER | **PROPOSE FIX** | Add dirty-draft navigation guard to `WorkspaceDashboard.navigate()`. |
| `GF-01`, `GF-02`, `GF-02-06` | BLOCKER / MAJOR | **PROPOSE FIX** | Reconcile `04-studio-information-architecture.md` and `05-studio-screen-specifications.md` honestly (`ST-05`, `ST-11`, `ST-14`, `ST-15`, `ST-17`, `ST-24`, `AW-01..10`, `sessionStorage`, non-3D guide). |
| `GF-03`, `GF-04`, `GF-02-04`, `GF-02-09` | MAJOR / MINOR | **PROPOSE FIX** | Pass `onSignOut` to Agent/Evaluation/Operations panels, normalize `.toLowerCase()` role checks, remove `'default-project'` fallback, and remove unused `theme`/`onThemeChange` props. |
| `GF-08-04`, `GF07-01`, `GF07-02`, `GF07-03`, `GF-08-05` | MAJOR / MINOR | **PROPOSE FIX** | Fix `verify.yml` & `.githooks/pre-push` `work/**` `merge-base` check; add `artifacts/quality/` to `.gitignore`; implement `scripts/quality/ui-quality-gates.sh` (`RC-01..RC-07`); expand `studio-a11y-browser.cjs`. |
| `GF-05`, `GF-06` (YAGNI challenge on 24 rules & `ui-quality-gates.sh`) | MAJOR | **CONTEST (scoped)** | The user prompt explicitly requires **Phase 4: 24 ESLint rules** (exact Groups A/B/C/D) and **Phase 5: RC-01..RC-07 executable gates**. We keep both requirements while avoiding bloat (single `ui-quality-gates.sh` orchestrating existing scripts, minimal `ComponentDescriptor` contract fields). |
