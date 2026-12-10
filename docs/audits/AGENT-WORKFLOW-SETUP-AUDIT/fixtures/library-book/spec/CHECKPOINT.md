# SPEC checkpoint — BF-SPEC-PILOT-LIB-01

| Field | Value |
| --- | --- |
| Mode and stage | SPEC / audit-only synthetic draft complete. BUILD has not started |
| Owner | SPEC audit; independent BUILD agent unassigned; repository claim and reservations absent |
| Case | `CR-LIB-03`, canonical bundle `BF-CLEANROOM-ACCEPTANCE-01` |
| Repository and base/candidate SHA | `/Users/phamminhhieu/Projects/main_projects/businessforge` at base `ce2a0ca8842a4ba6ea18c660e3682796853b158c`, dirty shared checkout. Implementation candidate SHA: unassigned |
| Spec path and revision | `/tmp/bf-cr-lib-03-spec.vmpvQt`, `BF-SPEC-PILOT-LIB-01/draft-01` |
| Bundle identity | SHA-256 of the exact bytes of `SHA256SUMS`: `1a03b7d8f63819b9d4224a0e2eea04cbd36088810c67d6909566b96b3cd56292` |
| Manifest scope | Seven template-named SPEC Markdown files in fixed lexical order. Checkpoint, observations and validation are accompanying evidence, outside this digest |
| Changed contract paths | Seven audit-only documents outside Git. Proposed contract paths in [architecture](architecture-spec.md), no repository paths reserved and no versioned business contract changed |
| Approval, ownership and artifact | SPEC review and BUILD authorization absent. Project, workspace, revision, job, attempt and artifact IDs, candidate inputs and ZIP hash/size require a real authorized candidate |
| Data and runtime | No app/DB state, writes, migrations or jobs started by the SPEC audit. `CR-LIB-03` and `T-LIB-01/02/03/04` all `NotRun` |

## Work completed and evidence

The Business outcome, API and typed method contracts, database, desktop/mobile states, ADR and test cases are complete for the proposed fixture. Start with [task scope](task-contract.md) and [independent tests](test-spec.md). [Repository and source observations](OBSERVATIONS.md) record verified source paths and exact command results. [Validation receipt](VALIDATION.txt) covers bundle structure and internal references. The draft is preserved outside the repository for handoff.

## First action from a fresh session

1. Independently compare the handed-off digest against `shasum -a 256 SHA256SUMS`, then run `shasum -a 256 -c SHA256SUMS` in the handoff directory. Read this checkpoint, [observations](OBSERVATIONS.md), [task contract](task-contract.md) and the rest of the seven files. Re-read `AGENTS.md`, the repository's `docs/guides/agent-workflow-modes.md` and `.agents/skills/businessforge-build/SKILL.md`. Run `git rev-parse HEAD` and `git status --short` in the live checkout. Record differences and resolve any scope ambiguity before treating its working tree as the baseline.
2. For the independent AUDIT ONLY handoff, perform a read-only contract/source comparison and report the next blocked stage and affected ACs. Do not route this as an auto task, claim/reserve paths or create APPROVED state. Mark the known divergences below as material where they affect live acceptance. The seven-file draft shape alone confers no implementation authority.
3. When separately authorized for real BUILD, request the approved versioned Library definition and runtime binding, approved review/ownership/reserved paths, and actual pinned clean-room candidate or approved generation scope. The actual candidate must include its effective workspace/project/revision, job/attempt/artifact identity, manifest/seed/profile/toolchain/options/plan digests, package mode, ZIP SHA-256 and byte size. Check compatibility against draft acceptance. A material mismatch goes back to SPEC with the exact `AC-LIB-*` and source location. Only a reviewed exact specification and passing repository `ready` permit implementation. Use the existing evidence location for later checkpoints.

## Unresolved decisions and mismatch stop

- Existing baseline generic Create requires a companion same-route List and its scope grants, while the draft deliberately specifies only Create/detail. Existing success/validation output and frontend route differ: `.Trim()` and `201` entity JSON without `Location`; generated hash routes and list navigation; framework denial/validation shapes. Affects `AC-LIB-01`, `AC-LIB-02` and `AC-LIB-03`. Independent owner/reviewer decision is needed on whether to align the fixture contract with the supported template or approve a change to the existing generated capability. It is not permissible to silently revise the drafted test during BUILD.
- A versioned and approved Library `BD-LIB-01` with binding, approved authentication fixture and scoped database placement are still needed to evaluate `AC-LIB-01` through `AC-LIB-04` against emitted source. The local scan found no verified Library archive. If a real ZIP cannot be obtained, record the input gate `Blocked` and `CR-LIB-03` runtime `NotRun`.
- Confirm emitted source paths, layout/tokens, dependency locks, exact required tool versions and reviewed standalone application launch/migration instructions only after a candidate is pinned. The default PATH loses SDK `10.0.404`; the explicit user-local path worked for read-only Engine calls. Named triage cannot select an external draft or the unconfigured canonical Clean-Room ID. Do not imply those cases passed triage or `ready`.
- A later pause after a possibly successful write needs the exact candidate, disposable database identity, actor, operation and proof read. Inspect PostgreSQL and the candidate before attempting any POST again. No such state exists at this checkpoint.
