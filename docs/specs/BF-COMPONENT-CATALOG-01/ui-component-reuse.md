# BusinessForge Studio component reuse

Baseline: Studio at 98c0b60; no new business rules or API changes. Direct BUILD: reuse existing composition; no new visual concept or OpenPencil frame. Unit of change is Studio, not generated product templates.

## Design and ownership
Use shared components rather than copying CSS classes or introducing another library. Entity Designer composes Button and FormField while retaining its own edit state, select and checkbox controls. FormField accepts optional placeholder and inputRef; Button accepts optional ariaLabel. Review and Evaluation compose DataTable, which owns caption, empty status and mobile horizontal overflow; screen code owns row data, roles and actions. Change only reserved paths. Leave Flow fullscreen/discard behavior and standalone frontend untouched.

## Acceptance
- UI-01: Entity addition, rename/delete and relationship editing keep the same labels, native required validation, form submission and graph prefill focus. Viewer has no mutation controls. Test: studio-model-draft-browser-smoke (local fixture).
- UI-02: both permission grids retain role/feature/action and before/after values; Evaluation retains metrics and empty copy. Table names and headers remain accessible. Stored approval predicate is unchanged.
- UI-03: frontend lint errors on new native button/table/dialog and supported text controls outside shared/ui; reviewed pre-existing files have capped counts, generated Template Catalog form remains generator-owned. Unit negative probes: new/repeated primitives; positive probes: composition and select/checkbox. No inline ESLint bypass. CI uses the existing frontend lint entry point.

Run frontend lint, Studio TypeScript build, scoped Studio tests and browser smoke. Browser fixtures are not production DB evidence.

The policy counts direct JSX tags per file. It does not detect semantically equivalent custom widgets, and legacy caps only detect increases, not replacement within existing debt. The exception for generator-owned CreateForm is exact; other new feature files start with no allowance. Specialized native select/checkbox/file controls are not replacements for the current text FormField.
