# Backend Technical Specification — BF-UI-CONTRAST-01

## 1. Runtime and architecture context
No backend runtime change. Checker uses Node 22/TS and Playwright already used by Studio. No DB/read of private project contents needed.

## 2. API contract
No HTTP changes. Proposed local endpoint-free runner: `bash scripts/quality/studio-contrast.sh --mode tokens|browser|all`; report candidate SHA, theme/OS matrix, pair/status values. A color failure is report data and nonzero exit.

## 3. Typed interfaces and functions
[Contrast checker contract](interface-contract.md). Reuse math for static and browser; comparator checks thresholds before rounding.

## 4. Actual call graph
Bash → scoped checks → token math and browser fixture → report file/summary → CI check receipt.

## 5. Data model and database effects
None. Use synthetic fixture data for text, error, tab, graph state. Screenshots never include live secrets.

## 6. Validation, authorization and transaction sequence
Validate fixture selectors and states first; fail on missing selector or invalid color format, mark complex surfaces manual-required. Count authorized fixture state separately from login and actual accessibility pass.

## 7. Test-first specification
CT-T01..06. Write fail fixture with intentionally low ratio and theme precedence regression before adding code to gates.

## 8. Tool plan
Grouped fast tokens test under shared-ui; scoped browser contrast when theme/CSS/shared component changes, full contrast matrix before release as appropriate. Do not use whole-project backend verify as substitute.

## 9. Generated/custom ownership
No generator/edit to standalone kit. Future test matrix for starter and MCP UI separately.

## 10. Observability and security
Only screenshot fixture, selector/state/colors and ratios. No access tokens, workspace data or raw Playwright traces outside review scope.

## 11. Non-goals and unresolved questions
Not adding production endpoint, collector or package in this spec.
