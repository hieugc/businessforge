# Independent Test Specification — BF-UI-ACCESSIBILITY-01

| Test ID | Layer | Given | When | Expected Result | Command |
|---|---|---|---|---|---|
| UIA-T01 | Unit | Light/Dark/System tokens | `theme-contract.test.mjs` + `tokens-contract.test.mjs` | Semantic palette consistent across all themes | `node --test tests/shared-ui/*.test.mjs` |
| UIA-T02 | E2E | 1440×900 + 390×844 viewports | `studio-preferences-browser-smoke.cjs` + Playwright a11y | Zero focus traps/clipping, VI/EN toggle & reduced motion pass | `node tests/E2E/studio-preferences-browser-smoke.cjs` |
