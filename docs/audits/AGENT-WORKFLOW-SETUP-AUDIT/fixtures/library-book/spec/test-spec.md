# Independent Test Specification — BF-SPEC-PILOT-LIB-01

## Source of expected behavior

- Draft business definition `BD-LIB-01`, [task sections 2–6](task-contract.md#2-business-outcome), source scenario `CR-LIB-03` plus the draft negative cases. Approved revision: unassigned.
- `UC-LIB-01/02`, `R-LIB-01/02/03/04`, grants `LIB.BOOKS.CREATE/READ`, operations `OP-LIB-01/02`, frontend actions `FE-A01/02/03`, expected effects in `DB-LIB-01`.
- Deterministic synthetic identities: workspace A `11111111-1111-4111-8111-111111111111`; B `22222222-2222-4222-8222-222222222222`. Authenticated actors use separately provisioned Editor A, Viewer A, Viewer B sessions. An anonymous client has no session. Resolve trusted sessions via the approved standalone provider. No tokens are part of this spec.

## Test matrix

| ID / AC | Layer | Given | When | Expected API/UI | Expected persisted state |
| --- | --- | --- | --- | --- | --- |
| `T-LIB-01` / `AC-LIB-01` | Browser/HTTP/SQL | Empty disposable DB, Editor A | Open `/books/new`, fill ` Audit Field Guide `, click once, then fully reload details | Exactly one observed POST. `201` ID is well-formed non-empty UUID, title `Audit Field Guide`, Location names same ID. No second POST on reload. Intercept observation only: require real GET `200` in the document reload window and exact same UUID/title on screen | Initial count 0, after reload total count 1, exactly one row equals expected scope, UUID and title |
| `T-LIB-02` / `AC-LIB-02` | Browser/HTTP/SQL | Empty DB, Viewer A | Open `/books/new`, then make direct POST with `{"title":"Denied Audit Book"}` | Forbidden screen, no enabled or present submit, zero UI POSTs; direct `403 BOOK_CREATE_FORBIDDEN` | Count 0 before and after |
| `T-LIB-03` / `AC-LIB-03` | Browser/HTTP/SQL | Empty DB, Editor A | Try spaces in form; independently POST `{"title":"   "}` | Focused `Enter a title.` inline, zero UI POSTs. Direct `400 BOOK_TITLE_INVALID`, `errors.title` non-empty | Count 0 before and after |
| `T-LIB-04` / `AC-LIB-04` | HTTP/SQL | Exactly one A Book seeded through fixture setup, Viewer B and anonymous client | GET A's UUID as Viewer B; anonymous POST `{"title":"Anonymous Audit Book"}` | Scoped GET `404 BOOK_NOT_FOUND`. POST `401 AUTH_REQUIRED` | Full row snapshot from before to after stays identical |

For `T-LIB-01`, keep the accepted ID from the live POST only to correlate records. Expected normalized text and workspace are declared above. Use a new document on full reload, verify the GET request and unique matching body after navigation, and finish the SQL read using an independent PostgreSQL connection. Disable any browser interception that mocks or rewrites data. Run again with a fresh DB at the mobile viewport. For negative tests, distinguish a frontend no-submit assertion from the direct independent HTTP request.

SQL checks on proposed `DB-LIB-01` are `SELECT count(*) FROM public.books` and `SELECT id, workspace_id, title FROM public.books WHERE id = @id AND workspace_id = @workspace_id`. Use bound `uuid` parameters and compare the returned title exactly against `Audit Field Guide`. For `T-LIB-04` compare `SELECT id, workspace_id, title FROM public.books ORDER BY id` before/after. If emitted DB mapping materially differs, return the relevant AC to SPEC.

## RED proof

Planned project `tests/Library.Acceptance/Library.Acceptance.csproj` under the verified extracted root, using the xUnit/VSTest filter and a Playwright client against the real candidate, Npgsql from an independent connection. Proposed test method suffixes `T_LIB_01` through `T_LIB_04`. Each planned command selects one case. `T_LIB_01` runs both desktop and mobile fixture variants inside that case.

| ID | Planned command from extracted root | Intended RED assertion |
| --- | --- | --- |
| `T-LIB-01` | `dotnet test tests/Library.Acceptance/Library.Acceptance.csproj --configuration Release --no-restore -nodeReuse:false --filter 'FullyQualifiedName~T_LIB_01'` | POST, real reloaded GET or one-row identity proof fails for missing create/read behavior |
| `T-LIB-02` | `dotnet test tests/Library.Acceptance/Library.Acceptance.csproj --configuration Release --no-restore -nodeReuse:false --filter 'FullyQualifiedName~T_LIB_02'` | Viewer grant or unchanged-database assertion fails |
| `T-LIB-03` | `dotnet test tests/Library.Acceptance/Library.Acceptance.csproj --configuration Release --no-restore -nodeReuse:false --filter 'FullyQualifiedName~T_LIB_03'` | Blank title is accepted or incorrectly exposed in the UI |
| `T-LIB-04` | `dotnet test tests/Library.Acceptance/Library.Acceptance.csproj --configuration Release --no-restore -nodeReuse:false --filter 'FullyQualifiedName~T_LIB_04'` | Unauthorized write or cross-workspace visibility is allowed |

No RED execution. Missing package, missing test file, compile error, unsupported runner/filter, absent browser, unavailable service and zero discovered tests are `Blocked` or `NotRun`. They do not count as business RED.

## GREEN proof

Re-run the same selected commands using individually clean fixtures, unchanged expected results and the same verified build candidate. Store exact command, exit code, test counts, screenshot/console/trace network receipts, and evaluated SQL values per AC. The case rollup distinguishes artifact identity, extraction, standalone build, API, browser and DB. All GREEN/runtime assertions remain `NotRun`.

## Regression and independence

1. Require approved Library manifest/capabilities and named authorized scope. Pin base/candidate SHA, project, workspace/revision, job, attempt, artifact ID, `packageMode`, manifest/seed/profile/toolchain/options/plan digests, archive SHA-256 and size from trusted metadata. Archive preflight rejects duplicate, linked, escaping and oversized entries before extract. Use `shasum -a 256 "$LIB_CANDIDATE_ZIP"` for checksum and an approved artifact validator for entry/inventory checks. Hash and build do not prove `T-LIB-01`.
2. In a fresh directory outside the repository, verify architecture references and profile. If the package contains the proposed `Library.slnx`, run `dotnet restore Library.slnx --locked-mode`, `dotnet build Library.slnx --configuration Release --no-restore -nodeReuse:false`, `pnpm --dir frontend install --frozen-lockfile --ignore-scripts` and `pnpm --dir frontend run build`, only after authorization. Obtain launch, browser and migration commands from that candidate's reviewed workflow. Resolve project/package names before invoking. Record material departures from this draft, withhold execution at the failing scope and report affected ACs.
3. Bring up only the authorized, short-lived standalone candidate and a separate disposable PostgreSQL database using the approved fixture. Review initial migration, enter loopback endpoints and exact fixture identity in the checkpoint, then apply the migration. Test a comparator snapshot using independent DB reads and run the tests above. If paused after a trigger with possible writes, read Book state before retry. Never use a source checkout, Studio dependencies or preview as a stand-in.
4. Capture expected worker/build/architecture provenance, request and correlation IDs, screenshots, redacted HTTP and SQL receipts, and count-based test exit status separately. Retain regressions against existing create/detail and package verification consumers if a supported binder is changed. Canary byte-preservation and deterministic regeneration are independent checks; `CR-LIB-05` status remains outside this slice.
