# Shared agent pipeline

Use the [SPEC and BUILD workspace modes](agent-workflow-modes.md) for explicit specification-only work or implementation from a selected spec. The bare pipeline invocation keeps the behavior documented below.

Codex invokes `$businessforge-pipeline`; Antigravity invokes
`/businessforge-pipeline` in the BusinessForge workspace. Both read
[AGENTS.md](../../AGENTS.md), this guide, and the same
[SKILL.md](../../.agents/skills/businessforge-pipeline/SKILL.md).
The [fullstack skill](../../.agents/skills/businessforge-fullstack/SKILL.md)
is additional technical guidance, not a second pipeline. A bare invocation
starts standing local execution unless a narrower action was requested.

## Tool first, bounded context

For a bare invocation or unnamed implementation use `bash scripts/bf-pipeline.sh triage --mode auto`. For status or counts use read-only `triage`. For a known
[versioned review bundle](../specs/README.md) use `bash scripts/bf-pipeline.sh triage --spec SPEC-ID`.
For a named registry task use `bash scripts/operations/task-status.sh show TASK-ID`.
Do not substitute listing directories, describing commands, or asking permission
for the read-only triage. If the terminal/tool is unavailable, state that it
could not run; never claim a result from a guess.

- `AUTO_TASK` / `AUTO_SPEC`: check intended scope and source, then follow the standing local policy below. This selector does not edit, claim or approve a task.
- `CHECK_TASK_APPROVAL`: load just the named task and verify owner/approval
  before running the start gate. Dependency-ready is not approved.
- `NEEDS_SPEC_REVIEW`: the command has checked template headings and
  placeholders, **not** design or business correctness. Read the matching
  task contract and narrowly relevant spec section, then verify a concrete
  finding against real source. Report the next specific review decision.
  Do not implement or ask again before this read-only inspection.
- `LOCAL_WORK_REVIEW`: no selected registry candidate or spec, but local Git
  still shows working-tree changes or commits ahead of the cached upstream.
  Report this without guessing ownership or committing/pushing.
- `SPEC_STRUCTURE_BLOCKED` or `NO_ACTIONABLE_TASK`: report the actual
  files or blocker, without inventing work or reopening DONE.

For a status/count result, always report these separately:
1. `queue`: registered backlog counts only (`total - open` is the DONE count).
2. `specReviews`: configured review bundles; auto mode also discovers first-level bundles under `docs/specs`. Shows up to eight, with honest total/omitted counts. Status is a declaration, not proof of acceptance.
   The selected bundle's template check is `spec`.
3. `git`: local staged/unstaged/untracked/unmerged counts, and ahead/behind
   relative to the **cached** upstream. This does not fetch or confirm a push.
   An unknown upstream is not zero; untracked entries may represent folders.
   The checks do not count code changes or spec proposals as registered tasks.

`taskctl summary` is still available for explicitly registry-only counts.
For status, use the small checks above rather than the full verifier.

| Need | Use the tool instead of scanning or rewriting |
| --- | --- |
| Find implementation | `discover --task TASK-ID --query SYMBOL --limit 12` after initializing the assigned run, or a focused `rg -l`/enabled symbol tool on the owning subtree. Narrow the symbol when results were omitted; read only the relevant symbol/range after finding it. |
| Inspect changes | Start with `git diff --stat`; open only changed paths needed for the task. Do not dump unrelated files, old backlog, lockfiles, or generated output into context. |
| Generate supported output | Use the existing pinned generator/template at the corresponding repository entrypoint, after scope/approval. Do not generate code manually or patch generated files to bypass verification. |
| Verify | Use the relevant `--check studio`, `backend`, `devops`, or `docs-links`, plus the one affected scenario. Keep full logs as an artifact; read the summary and relevant failure lines. Run full `verify.sh` only when the gate requires it or the user asks. |
| Handoff | Send the tool result, exact relevant path and real blocker once. No full output or repeated file reads unless needed for diagnosis or requested. |

`discover` defaults to 12 paths, accepts 1–50, and reports `matched` and
`omitted`. It searches tracked files literally, not via MCP, and writes
only the normal local discovery receipt. `triage` is read-only, grants
no approval, and does not create a task run or change task status.

## Choose the next task

Apply the first matching case. Read actual files and the current worktree
before acting; do not infer ownership, approval, or release from a status label.

| Request or state | Next action | Do not |
| --- | --- | --- |
| User names a feature, task, or spec | Follow that exact scope. A request to write/review specs stays documentation-only. If implementation requested but no approved contract exists, produce or link the draft and stop for review. | Substitute a backlog summary for the named scope. |
| “làm tasks” / “continue”, one task already assigned to this agent | Read task, dependency state, local claim and approved contract; continue from its last verifiable step. If another agent owns it, report the overlap. | Restart completed work or steal reservations. |
| No current task, but an eligible backlog item exists | Pick the first compatible dependency-ready task not claimed by another agent. Apply standing local scope or task-specific approval; record exact ID, owner and paths. | Treat TODO/IN_PROGRESS as approval. |
| No eligible task, but a versioned draft exists | In auto mode take the first eligible `AUTO_SPEC` through source review and the local run. In review mode report `NEEDS_SPEC_REVIEW` and do not implement. | Say “84 DONE, muốn làm gì tiếp?” as the whole reply, auto-approve, or insert a new backlog row. |
| No registry candidate or review bundle, but Git is dirty or ahead | Report `LOCAL_WORK_REVIEW` and distinguish local evidence from the backlog. | Pick an owner or publish by implication. |
| Nothing actionable or reviewable | Report `NO_ACTIONABLE_TASK`, what you checked and one actionable recommendation with its evidence. Ask only if required to choose scope or resolve a blocker. | Create artificial tasks, reopen DONE, or run broad builds for a status question. |

The first two reporting labels above are conversational states, not CLI
return values. For an unnamed task, start with
`bash scripts/operations/task-status.sh queue` (compact JSON, five candidates
by default). It shows open/blocked counts and candidates whose dependencies
are finished; it does not know approval or agent ownership. Use
`bash scripts/operations/task-status.sh show TASK-ID` to read one chosen
task, instead of loading the full registry. Use the existing claim and
review process before implementation. If the queue is empty, check
[the UI handoff](../architecture/ui/11-implementation-handoff.md) when relevant.

## Standing local execution

Owner authorization (2026-12-10): an implementation request or bare
`businessforge-pipeline` invocation authorizes ordinary, bounded local
BusinessForge work without another owner confirmation for every task.
It does not start a background schedule. Status, review and spec-only
requests retain their narrower scope.

1. Run `triage --mode auto`. It selects dependency-ready IN_PROGRESS
   before TODO in registry order, then unfinished versioned specs. Open
   only the selected scope and its owning source. Skip DONE, BLOCKED,
   and dependency-blocked work. A status marker is not acceptance.
2. Check intent, behavior, exact files, reuse and acceptance cases. For
   eligible local work, record `Status: APPROVED` and
   `Approved-By: standing local execution policy (2026-12-10)` in the
   **local run contract**, not the source spec or task registry. Do not
   invent an author, reviewer, independent result, or new backlog task.
3. Use the [engineering router](../engineering-guidelines/README.md)
   for the current stage. Claim/reserve → ready → typed contract and
   acceptance RED → implementation → focused GREEN → validate → handoff.
   Do not stop to ask for acceptance inside an already authorized scope.
4. Re-scan with `triage --mode auto --skip ID1,ID2` to exclude tasks
   already handed off in this session or blocked after a real attempt.
   For an authorized bounded batch, finish other predeclared eligible work, then report results and skipped reasons. For a named unit, stop when its predicates pass or it is blocked. Follow the [autonomous playbook](../../.agents/skills/businessforge-pipeline/playbooks/autonomous-run.md); two consecutive identical failures without new evidence stop the approach.

Do not auto-apply destructive or unreviewed migrations, live database
writes, changes to auth/security or dependency policy, unapproved
contract/architecture/output changes, disclosure of secrets, deploys or
GitHub writes. Do not overwrite another agent's work. Continue the other
items and raise one concrete decision for each genuine blocker. Local
GREEN is not independent release acceptance; retain applicable review
gates, and only commit/push on separate authorization.

## OpenPencil handoff for substantial UI work

After the UX and acceptance criteria are defined in SPEC, route the task by
user-visible scope, not by its registry kind:

| Change | Route |
| --- | --- |
| BF-STUDIO-UI-01 adoption surface with matching pinned Support source and screenshot | SPEC → pinned Support baseline → BUILD → VERIFY |
| New screen, major layout/navigation change, or new shared visual component | SPEC → OpenPencil handoff → BUILD → VERIFY |
| Backend-only, copy/token correction, or small UI fix with no changed interaction/layout | SPEC → BUILD → VERIFY; no Pencil step |

For the Support adoption route, record the verified local Support SHA, relevant source and screenshot paths, and screenshot digests alongside the unit's spec hash and ACs. Owner approval covers direct source reuse and the mapped visual baseline. Use the OpenPencil route for substantial UI work outside that baseline. Technical review, ownership, `ready`, architecture checks, and runtime acceptance apply to both routes. [Support adoption contract](../specs/BF-STUDIO-UI-01/support-adoption.md)

For the OpenPencil route, use the existing [frontend spec template](../../config/agent-pipeline/templates/frontend-spec.md).
Pin the handoff to the task/spec revision or hash. Record OpenPencil document
and frame IDs, viewport and theme, a shareable-in-repo export path and SHA-256,
token/component reuse, assets and the user-facing states tied to AC IDs.
Capture desktop/mobile and the applicable loading, empty, error and permission
states; use synthetic data, not production records or secrets. A frame is
visual guidance, never the source of truth for API, permissions or business rules.

When connected, use only the needed MCP tools: `get_selection` or `get_page_tree`
to identify the agreed frame, and `export_image`, `export_svg` or
`export_design_tokens` for the needed artifacts. Do not install a plugin, restart
the desktop app, or start a daemon from the pipeline. If MCP is unavailable,
BUILD can use an existing **reviewed export** tied to the same spec and digest.
Record the fallback explicitly. An unreviewed concept, stale hash or missing
export blocks the affected UI scope; send it back to SPEC without blocking
unrelated work. Do not edit the approved design or acceptance criteria in BUILD.

In VERIFY, use the existing Playwright path to capture the real screen at the
same viewports/theme and exercise the ACs against the real app/API and isolated
fixtures. Record expected/actual behavior, screenshot and candidate revision;
record visual review and functional acceptance separately. Do not report an
unrun check as passed. Pilot: [Implementation Factory → Task Detail](../design-handoff/businessforge-ai-factory/README.md#lát-cắt-đầu-tiên).
This is an agent workflow rule, not a new CLI command or a machine-enforced gate.

[Elephant–Goldfish review checklist and handoff](businessforge-egm-spec-review.md) reuses this pipeline. A self-review or a successful local command is not independent review.

## Gate 1: before editing production source

1. Record the task ID, baseline, owner, business authority and seams. Create a
   local run with `init-task` if none exists. It renders the matching
   [templates](../../config/agent-pipeline/templates/) under
   `.businessforge/pipeline-runs/<task>/`; do not duplicate the template.
2. Run `claim`, `discover` and `reserve-paths` with actual paths. The
   reservation rejects another owner's overlap in this checkout; it does
   not lock the editor or protect another checkout.
3. Fill the local files using real types, call edges, reuse findings, an
   explicit test matrix and intended file scope. Record applicable standing local policy or actual task-specific approval and review evidence. Keep `Status: APPROVED` on its own line. A filled template or scan alone is not approval.
4. Run `ready`. If `BLOCKED`, fix evidence or request the missing approval
   before editing implementation files. Report `READY_FOR_IMPLEMENTATION`
   only when the command passes and scope is covered by recorded policy or approval.

Example commands for a **previously assigned** task; replace the ID, kind,
agent, query, and path with the reviewed values. Example does not reopen tasks:

~~~bash
bash scripts/bf-pipeline.sh doctor
bash scripts/bf-pipeline.sh init-task --task TASK-ID --kind frontend --owner codex
bash scripts/bf-pipeline.sh claim --task TASK-ID --agent codex
bash scripts/bf-pipeline.sh discover --task TASK-ID --query WorkspaceDashboard
bash scripts/bf-pipeline.sh reserve-paths --task TASK-ID --agent codex --paths src/BusinessForge.Studio/src/app/WorkspaceDashboard.tsx
# Fill and independently review specs. Then:
bash scripts/bf-pipeline.sh ready --task TASK-ID
~~~

For an explicitly authorized local proposal not in the registry, add
`--title 'Approved task title'` at initialization. A versioned proposal needs bounded behavior, source evidence and scope before local initialization.
Use `--owner antigravity` and matching `--agent antigravity` when assigned to that agent.

## Gate 2: after implementing, before handoff

- Write the independent acceptance test first, capture the intended RED
  result, then implement only the reviewed files and capture GREEN.
  Prefer the existing UC/feature test and generator. Setup/compile errors
  alone are not a valid RED. Avoid editing generated files directly.
- Run task-scoped checks using `bash scripts/bf-pipeline.sh run --task TASK-ID --agent codex --check studio` for a frontend example. Machine-required checks:
  frontend = studio; backend = backend; fullstack = backend + studio;
  devops = devops; docs = docs-links. Run functional acceptance tests as
  well: the named checks do not cover every UC.
- Run `bash scripts/bf-pipeline.sh validate --task TASK-ID` over the unchanged
  candidate and specs. Any edit makes the earlier receipt stale; check
  again instead of reusing or editing the receipt.
- A second reviewer checks intent, actual diff, tests and platform
  boundaries. Record candidate SHA, file ownership, UC/test IDs, commands,
  results and remaining gaps. Release the claim only after handing off:
  `bash scripts/bf-pipeline.sh release --task TASK-ID --agent codex`.

## What is enforced now

`ready` checks required files, placeholders, discovery, reuse marker,
standalone approval marker, and owner/path reservation. It does **not**
authenticate the reviewer or verify the semantics of specs. `validate`
checks matching candidate-bound receipts and returns `LOCAL_CHECKS_PASS`
with `releaseEligible: false`; it does **not** mark DONE, ship, or publish.
Neither command intercepts all filesystem edits.

Git hooks and CI verify architecture, lint, build and selected tests, but
the ignored local run is not checked by GitHub. To make evidence mandatory
for every agent, propose a **separate** design: versioned task/approval and
candidate evidence, validation of touched paths against the approved file
set, a required CI check on protected `main`, and an independent
authorization policy for approving changes to the gate. This is not yet
installed; do not claim it is or alter GitHub settings from a task run.

Maintain independent [business/release acceptance](../operations/acceptance.md).
The pipeline never changes registry status, commits, pushes or deploys.
