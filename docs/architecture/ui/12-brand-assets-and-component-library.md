# 12. BusinessForge Studio brand assets and component library

## Ownership and runtime boundary

This package belongs to the real Studio at \`src/BusinessForge.Studio\`. It is a presentation layer only. Authentication, project catalog, project creation, Business Definition revisioning, validation, generation, template access and workspace authorization continue to use their existing feature modules and typed API clients.

No new UI framework, router, global store, API endpoint or business DTO is introduced.

## Brand assets

| Asset | Path | Use |
| --- | --- | --- |
| Geometric mark | \`public/brand/businessforge-mark.svg\` | Sidebar, compact brand lockup |
| Wordmark | \`public/brand/businessforge-logo.svg\` | Documentation and light-surface brand use |
| App icon | \`public/brand/app-icon.svg\` | Browser favicon and app tile |
| Icon sprite | \`public/assets/icons.svg\` | Shared outline icons through \`shared/ui/Icon.tsx\` |
| Empty projects | \`public/illustrations/empty-projects.svg\` | Empty workspace and project selection |
| Empty search | \`public/illustrations/empty-search.svg\` | Search/no-result state |
| Empty generation | \`public/illustrations/empty-generation.svg\` | Generation and onboarding state |

All artwork is original, self-contained SVG. Do not add embedded scripts, raster image payloads or remote image URLs to these assets.

## Shared UI components

| Component | Responsibility |
| --- | --- |
| \`BrandLogo\` | Consistent brand mark and wordmark variants |
| \`Icon\` | Typed access to the shared SVG symbol sprite |
| \`Button\` | Native button with primary/secondary/quiet variants, busy and disabled states |
| \`Panel\` | Shared surface container |
| \`Badge\` | Text-plus-shape status indicator |
| \`EmptyState\` | Shared empty-state illustration and action |
| \`PageHeader\` | Page title, description and primary action |
| \`AppShell\` | Sidebar, top bar, workspace identity and navigation |
| \`ThemePicker\` | Light, dark and system theme selection |

Feature-specific components remain owned by their current features. Entity Designer, Graph/ERD, revision comparison, rule tests and generation artifacts are not moved into the shared UI layer.

## Theme contract

\`shared/design-system/tokens.css\` remains the canonical Studio semantic token source. The default light values preserve the approved v1 palette. Dark mode overrides the same semantic roles; system mode follows \`prefers-color-scheme\`. The preference is stored as \`businessforge.theme\` and does not contain session or credential data.

The new shell and shared primitives consume the semantic tokens; some legacy feature CSS still has direct values and is not yet fully migrated. The generated application and MCP surfaces remain independent consumers. This Studio stylesheet is not imported by generated output.

## Verification

Run from the repository root:

\`\`\`bash
node --test src/BusinessForge.Studio/tests/shared-ui/brand-assets-contract.test.mjs
node --test src/BusinessForge.Studio/tests/shared-ui/theme-contract.test.mjs
bash scripts/quality/frontend-lint.sh
\`\`\`

The browser review should cover 1440×900 and 390×844, light/dark/system, keyboard focus, sign-in errors, Viewer versus Editor create permissions, empty project state, Workbench dirty-draft navigation and generation artifact states.
