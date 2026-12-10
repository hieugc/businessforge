# Testing and traceability — BF-APPLICATION-FACTORY-01

Status: DRAFT test specification, 2026-12-10. Baseline HEAD `ce2a0ca8842a4ba6ea18c660e3682796853b158c` plus shared uncommitted changes. This document defines required acceptance and distinguishes current evidence from future tests. It creates no runtime receipt. Technical owners: [business/data contracts](business-and-data.md), [runtime interfaces/functions](runtime-contracts.md), [Studio and Workbench information architecture](studio-information-architecture.md), [architecture](architecture-spec.md), [archive intake](archive-intake.md), and [clean-room acceptance handoff](../BF-CLEANROOM-ACCEPTANCE-01/acceptance-handoff.md).

## Evidence meaning and current boundary

Keep feature maturity (VERIFIED, IMPLEMENTED, PARTIAL, PROTOTYPE, DOCUMENTED_ONLY, PROPOSED, MISSING) separate from check execution (PASS, FAIL, BLOCKED, NOTRUN). VERIFIED always names the actual behavior/candidate/fixture; it is never a blanket product label. A test source is IMPLEMENTED, an unexecuted case is NOTRUN, fixture setup failure is BLOCKED and cannot count as business behavior exercised. Historical PASS remains historical when candidate, input, dependency or environment changes. Structural spec completeness and a passing compiler are neither semantic review nor business acceptance.

The prior local agent-workflow audit records earlier observations with exact scope. They have **not** been rerun by this document owner: Engine focused 16/16 and architecture/backend/devops 14/14; Studio lint/typecheck/build pass; selected Studio tests 8 pass/1 contrast failure; ControlApi 1 pass/1 Docker setup failure; static Sign-In screenshots at 390×844 and 1440×900 without authenticated API behavior. Its workflow fixture demonstrated cross-worktree reservation and semantic gate gaps; full cross-model durable resume and release were NOTRUN. Its missing source ZIP/DB blocked clean-room runtime. Refer to that audit for commands/candidate and do not promote it to the current dirty tree.

Current focused suite reports ZIP intake 20/20 and registry/queue 4/4, with exact scope in [delivery evidence](delivery-evidence.md). Archive intake evidence covers a disposable ZIP fixture. The complete pinned Library application journey remains NOTRUN.

## Required test levels

| Level | Target / business-derived cases | Existing anchor / missing proof |
| --- | --- | --- |
| Unit | Canonical hashing, revision input diagnostics, candidate fingerprint/replay, Flow mapping, grants, artifact path/budget checks | Revision/Flow/generation suites and CleanRoomArchiveTests; inspect individual assertions rather than assuming class coverage |
| Integration | Real compiler adapter, worker→artifact store, transaction sharing, source generation, pinned capabilities | GenerationWorkerRuntimeTests, CompiledAsyncFlowTests; no endpoint-local fake proves real generation |
| Contract | Typed input/output, exact function overloads, OpenAPI/schema/client generation, explicit missing/unsupported/conflict outcomes | Runtime F-01–21 and child interface contracts; exhaustive per-function/test mapping remains incomplete |
| API | Authenticated HTTP new/replay/conflict/denied/not-found, content streaming, settings/approval, validation and cancellation | GenerationJobRoutesIntegrationTests, ValidateRevisionDraftTests; use trusted auth fixture and independently check mutations |
| Database | Real PostgreSQL unique/FK/append-only triggers, advisory locking, claim/reclaim race, retry fences, rollback, tenant filters | ProjectRevisionStoreTests, GenerationJobPersistenceTests; require disposable DB, no production migrations |
| UI component | Form edits, draft preservation, stale responses, interaction states, focus and accessible names | Studio draft/graph/generation/shared-ui suites; snapshots alone cannot prove API/DB behavior |
| Browser E2E | Onboarding→revision→job, graph save/simulate, protected download, generated CRUD, Workbench resume | Existing onboarding/starter-worker/browser scripts are anchors; run against actual APIs and disposable DB |
| Visual regression | Candidate screenshots of eligible screens, responsive layout, theme tokens, readable states | Real candidate captures; approved baseline plus human review for intentional deltas; mockups stay prototype evidence |
| Accessibility | Keyboard add/connect/edit/reorder, dialog focus trap/restore, labels/errors/live regions, zoom/reflow, reduced motion | Contrast/a11y/browser tests plus manual relevant screen-reader journeys; automated score alone insufficient |
| Security | Workspace/role/resource denial, stale approval, secret/log redaction, malicious ZIP, download scope, dependency/license review | Repository defensive checklist and isolated fixtures; no adversarial production or external probing |
| Performance | Bounded manifest/graph/archive budgets, claim contention, polling freshness/load, large-page UI response | Record fixture size, concurrency, environment, p50/p95 and agreed budget; no invented SLA or benchmark PASS |
| Clean-room | Hash-pinned ZIP→safe extraction→independent restore/build/test→actual React→API→PostgreSQL→security cases | BF-CLEANROOM-ACCEPTANCE-01; source ZIP or local build alone is insufficient |

Test-first implementation captures RED for the intended rule, then GREEN and focused regression. Do not credit a setup error as RED for the implementation, weaken assertions to reach GREEN, or accept a filter matching zero cases. Use existing canonical scripts/toolchain and pinned locks. Architecture gate proves dependency direction; it does not substitute for independent domain behavior. Before commit, run required repository verification and review only owned staged changes.

## End-to-end traceability matrix

IF references identify existing declarations in runtime-contracts; where a concrete class serves as boundary it is labeled accordingly. Proposed interfaces must be implemented and compiler-checked before live wiring. This table establishes representative vertical chains; it does not claim exhaustive coverage of every function or 34 product feature groups.

| Requirement → UC → business rule | Architecture / IF → function | API / UI | Database or owned state | Independent test / evidence requirement |
| --- | --- | --- | --- | --- |
| AF-B01 → create application → validate and save before enqueue | HTTP→Application validator→revision adapter→job adapter; IProjectRevisionValidator F-01, ProjectRevisionStore F-02, registry F-05 | project create/revision/job POST; ST-02/07/13/18, UX-W02 | project registry/settings currently files; project_revisions, generation_jobs | AFD-01 / T-AF-01: real wizard produces exact saved digest/profile and one job; retry each stage; API request trace + SQL read + screenshot |
| AF-B02 → visual edit → one lossless canonical draft, rejection does not save | validator F-01 / revision F-02 | revision validate/commit; ST-07–10, UX-B01 | canonical snapshot and head | AFD-02 / T-AF-02: independent field/rule/relationship examples; JSON round-trip; rejected write no row and retained draft |
| AF-B03 → concurrent commit → one child per base | persistence/advisory lock; concrete store F-02–04 | revisions POST; conflict UI UX-B01 | unique workspace/project/base and append-only triggers | AFD-03 / T-AF-03: two DB contexts same base, exactly one success/one conflict; direct update/delete/truncate rejected on disposable fixture |
| AF-B04 → author/execute Flow → only declared runtime capabilities | typed IR→compiler→runtime; AsyncFlowCompiler F-17 | Flow API + ST-11/12/17, UX-F01 | revision snapshot; simulation has no business mutation | AFD-04 / T-AF-04: supported branch uses independent input/output oracle; unsupported operator rejects; saved topology stable; standalone parity trace |
| AF-B05 → generate exact revision → DB-only pinned lineage and stable replay | admission→registry F-05; IGenerationExecutor F-12 | POST generation-jobs; ST-17/18 UX-G01 | revision + job snapshot/profile/toolchain/options; no mutable fixture substitute | AFD-05 / T-AF-05: remove repo samples, enqueue DB revision, then edit head/settings; retry preserves original bytes; missing revision→explicit error/no job |
| AF-B06 → recover worker → old lease cannot finalize | worker→registry F-08–11; executor F-12 | job GET; ST-18/19 UX-G01 | job worker/attempt/lease + artifacts | AFD-06 / T-AF-06: deterministic old-worker completion and failure versus reclaim; no stale artifact refs/status; crash/retry/max-attempt assertions |
| AF-B07 → download and run standalone → verify content, independent runtime | artifact adapter F-14–16 → intake contract | artifact content GET; ST-20/21 UX-G01 | artifact hash/size/path + fresh output directory + generated DB | AFD-07 / T-AF-07: ZI-01–05 safe extraction, then real generated CRUD + denied role operation; checksummed inventory, browser/API/SQL evidence |
| AF-B08 → resume implementation → exact approved spec, scope and checkpoint | Engine pipeline + future authorized orchestration; no invented durable port | AW-01–10 UX-AG01 | versioned spec/task; current local receipts versus proposed durable checkpoints | AFD-08 / T-AF-08: model A stops after persisted action; model B re-reads checkpoint and safely continues once; overlapping claim/review denial; actual provider/model IDs |
| AF-B02/07 → permission-aware app → UI grant cannot bypass server | generated API/domain + catalog IF reader/writer F-18–21 | AP-03/04/07/08, UX-A01; actual emitted routes | generated app operational DB, separately scoped identity | T-AF-09: independent Viewer/Editor/Admin or app-domain equivalent grants, forged request, forbidden field, foreign resource; no mutation and no data leak |
| AF-B07 → regenerate → preserve owned extensions and deterministic outputs | ModelGen/templates→generated frontend/backend | AP-01–08 UX-A01 | IR/profile/template identity + custom files | T-AF-10: regenerate twice byte-stable; custom extension unchanged; incompatible stable binding fails explicitly; standalone build |
| AF-B01–08 → operate eligible UI → truthful state and recovery | scoped gateways and shell boundaries | UX-W01, UX-OP01, UX-Q01 | actual owner for every metric/status | T-AF-11: below UI matrix; denied/stale requests render safely; no placeholder counters or silently successful fallback |

For every future inventory row add exact test method/case ID, command/filter, evidence location and candidate. A suite name without a matching business assertion is a missing mapping. Pending signatures, APIs or DB tables must remain Proposed until source exists; current source diagrams and child specs are not proof of implementation completeness.

## UI execution matrix

Use [screen and interaction IDs](studio-information-architecture.md), including ST-01–25, AP-01–08 and AW-01–10 only when eligible/live. Planned screens receive prototype/design review, not fabricated browser acceptance. Each live screen records layout/component tree/data owner/state owner/API calls/actions/grants and acceptance state before execution.

| Dimension | Required execution |
| --- | --- |
| Viewport | 1440×900, 1024×768, 390×844, 320 CSS-pixel width; 200% browser zoom with recorded effective viewport |
| Theme | Light, Dark, System; switch OS preference during active session and verify semantic status/focus contrast |
| Authority | Viewer, Editor, Admin and foreign/no workspace; separately declared generated-app roles; revoked session/deep link |
| States | Loading, empty, unavailable/error, validation error, success, conflict/stale revision, disabled with reason, forbidden; never treat failed load as empty |
| Input | Keyboard-only journey, visible focus, skip navigation, pointer alternatives for graph drag/connect/reorder; relevant screen-reader reading/error/status flow |
| Recovery | Refresh/deep link/Back, project/workspace switch, request cancellation and out-of-order response, network failure/retry without duplicate mutation |
| Accessibility | Programmatic labels, table headers, dialog focus trap/restore, error association, restrained live announcements, reduced motion, readable zoom/reflow |

Execute core critical paths across all viewport/theme/role combinations; for large screen sets, record explicit risk-based pairwise sampling for secondary paths and list untested combinations as NOTRUN. A blanket matrix checkmark is forbidden. Capture failing state as well as success. Screenshots require exact app URL/origin, candidate, viewport/zoom/theme/role and trace reference; redact credentials/tokens and personal data. Static Sign-In screenshots remain evidence for that render only. Reference layouts/prototypes cannot replace running candidate captures.

## Fixture independence and clean-room procedure

Business acceptance expected results derive from reviewed rule examples and permissions, not generated code or the generator's own report. Include CRM, HRM and Inventory as separately pinned DB fixtures plus a small independent Library/Book case where its reviewed contract is eligible. A fixture explicitly seeds the workspace database and records revision ID/digest/sample seed identity. Repository JSON is explicit fixture setup or CLI diagnostic input only; it is never an implicit Studio runtime fallback.

Use temporary artifact roots, a new extraction destination outside checkout, disposable isolated database/identity and bounded test processes. Do not launch extra long-lived hosts, apply production migrations or mutate existing live jobs. Generated output is produced by owning generator/templates and never manually patched for acceptance. The runtime must restore with pinned dependencies, build Release, test, start through the approved existing runner, serve actual UI/API/database operations without Studio or checkout imports, then stop and clean up fixture services.

Clean-room stage evidence distinguishes SourceZipAvailable, ZipIdentityVerified, ZipExtracted, DependenciesRestored, ReleaseBuilt, TestsPassed, RuntimeStarted, BusinessAccepted and SecurityAccepted. These are receipt concepts until represented in actual contracts; do not invent current database status fields. Archive intake ZI-01–05 only establishes bytes/extraction safety. Metadata provenance from authorized job/revision remains a separate prerequisite. Runtime failures preserve logs and safe diagnostics; no success receipt or fallback to fixture HTML.

## Security and independent review

Review own code using repository defensive guidance; independent reviewer checks concrete diff, exact candidate and adversarial acceptance cases. Cover tenant scope before paging/counting, guessed resource/artifact IDs, role spoofing, expired/revoked session, approval superseded by revision, double submit, stale worker fence, ZIP traversal/case alias/symlink/conflict/budget, unauthorized generated operation and sensitive-field/log leakage. Inspect pinned dependency/transitive license/compatibility evidence when dependencies change. Do not add external scans or production attacks to obtain a green result.

For architecture decisions compare at least two source-backed alternatives, record core types/failure modes, run a reversible bounded prototype and obtain independent cross-model review identifying actual model/provider, input revision and concrete findings. A second invocation of one model is not automatically cross-model evidence. Author self-review and maintainer approval remain separate from independent business acceptance. Current capability gaps in orchestration must be explicit; manual reproducible handoff may be evidence for that manual path only.

## Receipt and completion gate

Every executed case records: requirement/UC/rule IDs; exact interface/function/source revision; selected API/screen and DB fixture; task/spec version; base/candidate SHA and dirty diff identity; command/tool versions; start/end and exit status; discovered/executed/pass/fail/skip counts; environment and fixture digests; expected/actual assertions; output/log/screenshot/trace links; reviewer identity/result; missing checks and next action. No secrets or hidden reasoning. A changed candidate invalidates affected receipts; retain previous evidence as history rather than editing it to imply a rerun.

DONE requires focused RED/GREEN where implementation changed, relevant contract/database/UI checks, architecture and lint/typecheck/Release verification, required repository verify/staged/outgoing checks, independent acceptance and maintainer review under policy. CI links must identify the tested revision and skipped jobs. BLOCKED records a concrete missing prerequisite; NOTRUN records unexecuted behavior. The current product remains partially evidenced until the complete standalone UI→API→DB and agent continuity chains run on the intended candidate.

This document owner ran no runtime, database, browser, security or performance checks. Only source/audit inspection and document whitespace validation apply to this documentation change.
