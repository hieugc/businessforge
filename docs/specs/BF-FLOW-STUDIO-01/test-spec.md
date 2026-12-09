# Independent Test Specification — BF-FLOW-STUDIO-01

## Source of expected behavior
AC-F01..05, Flow schema/example, statuses in [API matrix](backend-spec.md). Distinguish: live read-only smoke, isolated real API/DB, mocked browser, compiler. Do not roll one green check into another.

## Test matrix
| ID | Layer | Case | Expected evidence |
|---|---|---|---|
| F-01 | API + PostgreSQL fixture | A01–A05 positive and response schema | Bearer/session, workspace IDs, manifest SHA, 204 empty head, validate no writes, valid save exactly one immutable revision |
| F-02 | API negative | 401, Viewer 403, foreign 404, bad digest 400, graph invalid 422, unavailable 503 | Correct status/code, no data exposure or revision written; assert persisted state |
| F-03 | Browser | Drag palette→canvas, connect branch and move node, undo/redo, inspect | Visual graph and canonical edges correct; no API per gesture; layout not hashed |
| F-04 | Browser A11y | Keyboard/touch/mobile create/connect, view-only role | Same semantic output, usable focus/labels, no writes as Viewer |
| F-05 | Compiler | If true/false, Switch case/default, duplicate/dangling/wrong branch, unsupported operators | Branch trace and diagnostics match independently expected values and node focus |
| F-06 | API + browser | Simulate pure fixture, then change draft/abort/retry | No writes or external calls, bounded steps/time, stale response ignored, same input deterministic |
| F-07 | Two tabs + real API | Race two editors on same base | Winner 201; loser 409, no overwrite, local draft retained |
| F-08 | Generation/artifact fixture | supported package job replay; metadata 200 and artifact good/missing/hash altered | Confirm clean-room output separately; 200 hash match, 503 for unreadable/mismatched content; no fake success |

## RED proof
NotRun for this spec. Suggested regression: drag handler mistakenly enqueues a request; fixture with authorization scope; invalid edge accepted on validate; relative artifact path missing while job Completed. Setup failures not acceptance RED.

## GREEN proof
NotRun. Existing focused groups `bash scripts/quality/studio-tests.sh workbench,graph`, `tests/E2E/studio-api-validation-browser-smoke.cjs`, revision real-browser smoke and focused compiler/control API tests. Add the proposed canvas and simulation cases; no full suite per interaction.

## Regression and independence
Read-only smoke at baseline: auth without bearer 401 ProblemDetails; login/me/list/manifest 200 JSON; validate of one existing snapshot 200, manifest digest recomputed and matched; head before/after 204 (no revision). No live commit/start job executed. A06 and current canvas behaviors are unverified by this smoke. Attach fixture SHA, stage endpoints, browser trace, and persisted-state comparison to candidate.

### Case chi tiết theo phụ lục
- Canvas: [D01–D05](canvas-diagrams.md) bổ sung expected focus, keyboard và no-write để kiểm F-03/F-04.
- Vòng lặp và toán tử: [OP-01–OP-09](operators-and-loops.md), tách Flow 1.2 đề xuất, NotRun.
- Đóng gói: [PK-T01–PK-T07](packaging-journey.md), phải thử đúng gói độc lập, NotRun.
- Kho component: [CK-T01–CK-T06](component-kit.md), yêu cầu contract và clean-room, NotRun.
