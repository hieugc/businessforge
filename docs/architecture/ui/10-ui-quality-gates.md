# 10. UI quality gates and evidence

Existing gates (run separately from this specification task): Studio lint, architecture/backend/DevOps gates and pnpm Release build in [quality guide](../../operations/quality-gates.md). `scripts/quality/performance.sh` is opt-in and not a pre-push threshold. Existing browser fixtures are not proof a visual-regression job or a complete AA gate already runs.

## Proposed gate contracts

| Gate | Fail closed when | Evidence |
| --- | --- | --- |
| RC-01 Tokens | Unauthorized color/font literal, duplicate semantic meaning with divergent value, missing token, unsupported version, out-of-policy override, generated snapshot drift. Approved data-driven graph sizes/host-mapped colors have explicit exceptions. | Token/schema output with SHA and exact offending path/role. Compare two clean outputs from same inputs. |
| RC-02 Boundaries and primitives | Shared primitives import feature/CSS for other surface/business state; unsupported imports across Studio features; duplicate primitive with no reuse decision; generated app references Studio; MCP leaks styles outside root. | Static import report and isolated standalone build. Check negative import fixture per gate. |
| RC-03 Browser correctness | Core journey fails, cross-workspace mismatch, invalid write mutates data, retry resends a mutation, abort updates next view, stale revision/manifest digest accepted, or ignored network/HTTP errors. | Focused test/check with scope, revision/digest, redacted browser report and applicable DB assertion. |
| RC-04 Accessibility and responsive | Any blocking defect in [09](09-accessibility-responsive.md), missing keyboard alternative, or lost action at supported width. | Keyboard steps, automated accessibility output where available, and manual assistive technology results. |
| RC-05 Visual baseline | Unexpected screenshot drift on same Chrome version/OS/fonts/fixture/viewport. Do not auto-update approved baselines. | PNG + diff + before/after revision; approved baseline per profile. First version establishes baselines, not unsupported historic comparisons. |
| RC-06 Independent output | ZIP references repo/runtime path, fails clean install/build, hides unauthorized action only in UI or modifies custom sources. | Clean extracted directory and disposable PostgreSQL receipts, hash inventory, and Playwright UI → API → DB results. |
| RC-07 MCP capability | Calls on missing capability, malformed structured result is shown as success, or context leaks source/credentials; host resource not registered. | Mock-host negative checks plus a real supported host transcript for integration approval. |

## Existing suites to reuse and proposed cases

| Acceptance IDs | Existing entry points / evidence | Proposed additions |
| --- | --- | --- |
| S-01–S-02 | [Session tests](../../../src/BusinessForge.Studio/tests/auth/session-api.test.mjs), [catalog tests](../../../src/BusinessForge.Studio/tests/projects/project-catalog.test.mjs) | Playwright isolated Viewer/Editor; login × failure/retry; create 409; layout screenshots. |
| S-03–S-04b, S-08–S-09 | [Real revision smoke](../../../tests/E2E/studio-revision-real-browser-smoke.cjs), [model draft smoke](../../../tests/E2E/studio-model-draft-browser-smoke.cjs), [model tests](../../../src/BusinessForge.Studio/tests/workbench/model-draft.test.mjs) | Two-tab conflict, keyboard relationship alternative and dirty navigation retained; no write on invalid draft. |
| S-05a–S-07, S-10a–S-10b | [Validation smoke](../../../tests/E2E/studio-api-validation-browser-smoke.cjs), [graph tests](../../../src/BusinessForge.Studio/tests/graph/graph-views.test.mjs), [permission tests](../../../src/BusinessForge.Studio/tests/workbench/permission-diff.test.mjs) | Explicit service unavailable, live-vs-declared distinction, pinned evidence, fixture review and sequence textual alternative. |
| S-11–S-13 | [Generation explorer tests](../../../src/BusinessForge.Studio/tests/generation/generation-explorer.test.mjs), [starter worker smoke](../../../tests/E2E/starter-worker-browser-smoke.cjs), [catalog smoke](../../../tests/E2E/native-template-catalog-browser-smoke.cjs), [inventory smoke](../../../tests/E2E/factory-views-browser-smoke.cjs) | Test same-tenant artifact download/old attempt, no false Verified, unavailable vs empty catalog. |
| S-14 | Source observed in concurrent work only | Approve separately; verify accessible text without WebGL, dirty import and no external calls. |
| G-01–G-03 / GEN-UI-01–07 | [Real generated create](../../../tests/E2E/generated-create-real-browser-smoke.cjs), [generated extension smoke](../../../tests/E2E/frontend-extension-browser-smoke.cjs), [Engine generation tests](../../../tests/BusinessForge.Engine.Tests/IntegrationAndE2ETests.cs) | G-01 standalone load + error states; G-02 supported create/edit authorization + conflict; G-03 two reproducible produces and preservation while rebranding approved default. |
| M-01 | Source-only/partial transport, see [07](07-mcp-app-ui.md) | Missing capabilities, structured payload verification and redacted host acceptance. |

Run historically verified existing commands only during future implementation. For each changed use case record `commit, definition digest, profile, toolchain, role, fixture, dimensions, command, result, skipped reason, log/artifact paths`. Do not mark a business journey verified by a static test, an in-memory mock, or task status.
