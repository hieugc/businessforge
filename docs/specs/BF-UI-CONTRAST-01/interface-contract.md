# Interface and Function Contract — BF-UI-CONTRAST-01

## Boundary declaration
Proposed types: `ThemeMode = 'light'|'dark'|'system'`, `ResolvedTheme = 'light'|'dark'`, `ContrastPair {id,foreground,background,minRatio,reason}`, `ContrastFinding {pairId,theme,route,selector,state,foreground,background,ratio,minRatio,result}`. result = pass/fail/manual-required/not-run, never omit an uncovered fixture.

## Method inventory
`relativeLuminance(rgb: Rgb): number`; `contrastRatio(fg: Rgb,bg: Rgb): number`; `composite(fg: Rgba,bg: Rgb): Rgb`; `checkPairs(theme: ResolvedTheme,pairs: readonly ContrastPair[]): ContrastFinding[]`; browser `captureContrast(target: SurfaceFixture): ContrastFinding[]`. Use getComputedStyle/ancestor stack; alpha to effective surface; don't claim exact unsupported blend/filter routes.

## Function call graph
Static runner → CSS token resolver → contrast math → report. Playwright fixture → theme/state/OS set → capture effective paint → same contrast math → failure evidence.

## Dependency rules
No source color duplicated as runtime table. Do not round threshold comparison: 4.499 fails 4.5. Full ratio compare; report rounding display only after pass/fail decided.

## Compile and contract checks
Use schema version 1 with stable ID/theme/state; CLI 0=pass, 1=fail/blocker, 2=config/fixture invalid. Include black/white known values and transparency fixtures before checking product tokens.
