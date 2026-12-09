# Task Contract — BF-UI-ACCESSIBILITY-01

Status: DRAFT
- **Single Token Source**: `src/BusinessForge.Studio/src/shared/design-system/tokens.css` (Light/Dark/System) — `BF-UI-CONTRAST-01` merges into this single token contract rather than creating a second stylesheet.
- **Scope**: AA contrast on all paired surfaces, VI/EN message catalog (`shared/preferences/messages.ts`), full keyboard navigation (`Tab`/arrow/Home/End/Escape), screen-reader live regions (`StatusMessage`), `prefers-reduced-motion`, 44px mobile touch targets, loading/empty/error/conflict states, and Playwright visual regression baselines.
