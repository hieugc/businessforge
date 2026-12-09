# Shared agent pipeline

Codex invokes `$businessforge-pipeline`; Antigravity invokes
`/businessforge-pipeline` in the BusinessForge workspace. Both read
[AGENTS.md](../../AGENTS.md), this guide, and the same
[SKILL.md](../../.agents/skills/businessforge-pipeline/SKILL.md).
The [fullstack skill](../../.agents/skills/businessforge-fullstack/SKILL.md)
is additional technical guidance, not a second pipeline. A skill call does
not create a task or authorize code changes.

## Tool first, bounded context

When asked for an unnamed task, “làm tasks”, or “còn mấy task?”, **run**
`bash scripts/bf-pipeline.sh triage` as the first task action. For a known
[versioned review bundle](../specs/README.md) use `bash scripts/bf-pipeline.sh triage --spec SPEC-ID`.
For a named registry task use `bash scripts/operations/task-status.sh show TASK-ID`.
Do not substitute listing directories, describing commands, or asking permission
for the read-only triage. If the terminal/tool is unavailable, state that it
could not run; never claim a result from a guess.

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
2. `specReviews`: configured review bundles, up to 8; marker labels are
   declarations, not approval proof or a claim that all phases are complete.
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
| No current task, but an eligible backlog item exists | Pick the first compatible task in dependency order that is not already claimed and has verified approval; state exact task ID/owner/files and run the start gate. If no assignment is possible without guessing, name the concrete conflict. | Treat TODO/IN_PROGRESS as approval. |
| No eligible task, but a versioned draft exists | Report `NEEDS_SPEC_REVIEW`. Link a relevant concrete draft and list what needs approval. For the current UI pilot, start at [UIX-04](../specs/UIX-04/README.md). If only asked to plan/spec, review it or make the requested documentation changes; do not implement. | Say “84 DONE, muốn làm gì tiếp?” as the whole reply, auto-approve, or insert a new backlog row. |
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

## One scope decision, not one per stage

For an implementation request, reuse the genuine approval for the exact
task/phase and go from `ready` through typed contract, RED/GREEN, focused
checks, validation and handoff without asking permission at each step.
If approval is missing, prepare the named scope and ask once for that
scope or batch. An approved dependency or policy decision is not asked
again unless it changes. When the user requests specs only, finish the
specs; don't ask to approve implementation or turn other proposals into
tasks. Stop only for a concrete blocker or an unapproved scope change.
Commit/push only when authorized and follow existing release checks.

## Gate 1: before editing production source

1. Record the task ID, baseline, owner, business authority and seams. Create a
   local run with `init-task` if none exists. It renders the matching
   [templates](../../config/agent-pipeline/templates/) under
   `.businessforge/pipeline-runs/<task>/`; do not duplicate the template.
2. Run `claim`, `discover` and `reserve-paths` with actual paths. The
   reservation rejects another owner's overlap in this checkout; it does
   not lock the editor or protect another checkout.
3. Fill the local files using real types, call edges, reuse findings, an
   explicit test matrix, and intended file scope. Record an independent
   approval reference in the contract. Only after the reviewer approves
   may the owner set the standalone line `Status: APPROVED`. Keep it on
   its own line, with no Markdown bullet. Don't infer approval from a
   filled template or skill invocation.
4. Run `ready`. If `BLOCKED`, fix evidence or request the missing approval
   before editing implementation files. Report `READY_FOR_IMPLEMENTATION`
   only when the command actually passes and the reviewer has approved scope.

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
`--title 'Approved task title'` at initialization. A proposed versioned
example is not permission to initialize, approve or implement it on sight.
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
