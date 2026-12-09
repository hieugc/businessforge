# 03. Design system and token contract

**Studio v1.0.0 implementation.** The light palette remains the default; Studio also supports explicit dark and system themes by overriding the same semantic CSS variables. The preference is local presentation state, not part of the API/session. No font CDN, UI framework or package change. Use CSS Custom Properties under the shell for live styles; `shared/design-system/tokens.css` is the Studio runtime source of truth. Names are semantic `--bf-color-text`, `--bf-space-3` and `--bf-radius-md`; avoid duplicate aliases unless they represent different roles.

| Role / semantic CSS variable (prefix `--bf-`) | v1 value | Mapping / constraint |
| --- | --- | --- |
| `color-bg` · `color-surface` | `#f5f7fb` · `#ffffff` | Existing page/background and panel |
| `color-text` · `color-text-muted` | `#162239` · `#56657b` | Existing primary; replace inconsistent `#627188`/`#6c7b92` in normal text with stronger muted tone |
| `color-border` · `color-control-border` | `#dfe5ee` · `#6b7c94` | Decorative divider; stronger control boundary on surface |
| `color-primary` · `color-primary-hover` · `color-on-primary` | `#3157a7` · `#244b9a` · `#ffffff` | Existing buttons/link and active tone |
| `color-selected` | `#eaf1ff` | Existing selected fill paired with primary-hover text and state semantics |
| `color-error` · `color-success` · `color-warning` | `#b42318` · `#067647` · `#8f4b00` | First two existing, warning proposed. Always pair with text/icon |
| `color-focus` | `#3157a7` | 3px outline, 2px offset on light surface; never clip it |
| `color-disabled-text` · `color-disabled-bg` | `#56657b` · `#eef2f7` | Visible labels; native disabled behavior for true non-actions |

| Category | Tokens and exact scale |
| --- | --- |
| Fonts | `font-sans` = Inter, ui-sans-serif, system-ui, -apple-system, sans-serif; `font-mono` = ui-monospace, SFMono-Regular, monospace. No Inter download by default. |
| Text roles | `type-xs` 12/18; `type-sm` 14/20; `type-body` 16/24; `type-title` 20/28; `type-heading` 28/36; `type-display` 36/44 (size/line-height px). Weights `regular` 400, `medium` 500, `semibold` 600, `bold` 700. Existing 13px secondary → 14px; 38px hero → 36px. |
| Spacing/dimensions | `space-1/2/3/4/5/6/8/10/12` = 4/8/12/16/20/24/32/40/48px. Standard control 40px high, touch target 44px. Content max 1440px; form max 440px. |
| Geometry | `radius-sm/md/lg/pill` = 6/8/12/999px. Current 7/8px controls → 8px; 12px panels stay. `shadow-1` = 0 4px 12px rgb(21 41 68 / 8%); `shadow-2` = 0 8px 24px rgb(21 41 68 / 14%). |
| Elevation and icons | `z-sticky` 10, `z-overlay` 30, `z-dialog` 40, `z-feedback` 50. Dialog top layer stays above CSS stacking. `icon-sm/md/lg` = 16/20/24px. Hide decorative icons from AT. |
| Breakpoints | `bp-tablet` 768px, `bp-desktop` 1200px; CSS custom properties cannot appear in ordinary media queries, so use the reviewed literal queries from the same source, verify by static check. |
| Motion | `motion-fast/normal` 120/180ms ease-out; disable non-essential transition/animation under reduced motion, preserve focus/reading order. |

## Source and theme ownership

The Studio implementation loads `src/BusinessForge.Studio/src/shared/design-system/tokens.css` once before app CSS. The new shell and shared primitives consume semantic variables; legacy feature selectors still contain some direct values and remain a follow-up. The versioned `business/presentation/tokens-v1.json` and deterministic Studio/starter projections remain proposed; a template CSS file alone is not generator integration or evidence of equivalent output. The spec table above defines the initial schema values; generation/export mechanics need ADR approval. Token metadata: `schemaVersion: "1"`, `id: "businessforge-light"`, `version: "1.0.0"`, sorted `tokens` of fixed key/type/unit/value. A proposed small TS contract is `type ThemeIdentity = Readonly<{ id: string; version: string; sha256: string }>`. Theme identity does not belong in request DTOs.

- **Studio:** CSS loaded once by app; feature styles consume semantic variables. No inline arbitrary color/font/spacing. Allow graph coordinates/data-driven sizes only with an owner and justification.
- **Generated app:** copy standalone token snapshot into each output from a versioned template; no import from Studio after export. At v1 there is one default light theme; scaffolder emits token revision/hash in its existing evidence extension only after contract review.
- **MCP:** map semantic aliases to host tokens with local safe fallback inside the app root only. Host typography and reduced motion win.
- **Future brand profiles:** optional `PresentationProfileV1` may contain `schemaVersion`, `id`, `version` and a bounded semantic override map (colors and reviewed font stack only); canonical ordered JSON → digest; reject unknown keys, CSS URLs, unsupported token versions or invalid contrast. Existing outputs keep the old theme without explicit regeneration; version migration goes through approved profile/plan contract, not through the Business Definition. No profile settings UI in v1.

Validate contrast on actual paired surfaces, deterministic snapshots, missing tokens, incomplete aliases and dialog focus in [09](09-accessibility-responsive.md) / [10](10-ui-quality-gates.md). Approval pending in [ADR 0004](../../../architecture/adr/0004-ui-design-system-boundaries.md).
