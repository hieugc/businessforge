---
name: businessforge-pipeline
description: Use the shared task kit before planning or implementing BusinessForge features and recording local verification. Use for "làm tasks", "continue", a named task/spec, or status and task-count requests.
---

Authority: [AGENTS](../../../AGENTS.md) → [pipeline guide](../../../docs/guides/agent-pipeline.md) → this skill.

## Execution playbooks (required)

Read [autonomous-run](playbooks/autonomous-run.md) for BUILD, [bug-fix](playbooks/bug-fix.md) for defects, and [independent-review](playbooks/independent-review.md) for REVIEW. Use the unit record before source changes. Keep SPEC and status separate.

## End-to-end mode

A bare invocation or implementation request uses
[standing local execution](../../../docs/guides/agent-pipeline.md#standing-local-execution).
Status, review and spec-only requests do not start implementation.

1. Run auto triage. Pick the first dependency-ready task, or a grounded unfinished
   spec. Read the intended behavior, check the owning source and claim scope.
2. Ordinary local work needs no further owner acceptance. Record the genuine
   standing policy in the local contract. Run Gate 1, then RED → implementation
   → focused GREEN → validate → handoff. Load only the required skill for each
   stage from the [engineering router](../../../docs/engineering-guidelines/README.md).
3. Re-scan with `triage --mode auto --skip ID1,ID2` after handing off an item or
   finding an actual blocker, only for an authorized bounded batch. Stop the selected unit immediately at its exit predicate.
   Report the tested result, NotRun and skipped reasons together.

Do not reopen DONE, bypass dependencies/review gates, overwrite other agents,
or execute a destructive/unapproved action. Do not commit/push, deploy or change
live data without separate authorization. Stop the affected item, not the batch,
when a required tool, ownership or scope cannot be resolved or the same check
fails after three real attempts. Stop an approach earlier after two identical failures without new evidence; use a different evidence-backed hypothesis or report BLOCKED.

## Step 0: run a tool first (always)

Run the first matching command as your first action. Do not list directories, summarize the registry, or ask permission first. These commands are read-only.

| Request | First command |
| --- | --- |
| Bare invocation, unnamed implementation or continue | `bash scripts/bf-pipeline.sh triage --mode auto` |
| Unnamed status or task count | `bash scripts/bf-pipeline.sh triage` |
| Named spec bundle (`docs/specs/<ID>`) | `bash scripts/bf-pipeline.sh triage --spec <ID>` |
| Named registry task | `bash scripts/operations/task-status.sh show <TASK-ID>` |

If the command can't run, say so. Never guess the result.

For progress/questions about task count, report `queue`, `specReviews` and `git`
as separate checks; the cached upstream is local evidence, not GitHub confirmation.
Do not start implementation or run suites for a status request.

## Step 1: act on the triage `status`

| `status` | Do | Never |
| --- | --- | --- |
| `AUTO_TASK` / `AUTO_SPEC` | Verify scope and use standing local policy if eligible; otherwise skip with reason and continue. | Treat a scan as a write, risk decision or test result. |
| `CHECK_TASK_APPROVAL` | Run `show` on that one task. Check its owner and approved contract, then go to Gate 1. | Treat "dependencies ready" as approval. |
| `NEEDS_SPEC_REVIEW` | Open `spec.path`: README first, then the one relevant section. Check one concrete claim against real source with `git grep -n`. Report: spec ID, the claim, file:line evidence, and the specific decision only if implementation was requested and genuinely needs approval. A spec-only request ends with the requested review, not a permission prompt. | Implement, approve it yourself, add a registry row, or answer only "84 DONE, what next?". |
| `SPEC_STRUCTURE_BLOCKED` | Report `spec.errors` exactly, with file paths. | Fix specs you weren't asked to edit. |
| `LOCAL_WORK_REVIEW` | Report local Git work separately from the registry; give counts or the relevant scope. | Infer ownership, approval, completion, or a push. |
| `NO_ACTIONABLE_TASK` | Report what you checked, plus one recommendation backed by evidence. | Invent tasks, reopen DONE, or run broad builds. |

If standing local policy covers the request, prepare the contract and continue; otherwise report the specific out-of-policy decision once.

## UI design route

After SPEC and before BUILD, follow the [OpenPencil handoff](../../../docs/guides/agent-pipeline.md#openpencil-handoff-for-substantial-ui-work)
for a new screen, major layout/navigation change, or new shared visual
component. Small UI fixes and backend-only tasks skip Pencil. Use the current
frontend spec template and the reviewed export; do not treat mockups as
business authority or waive real Playwright acceptance.

Mapped BF-STUDIO-UI-01 Support surfaces use the pinned source and screenshots as the visual handoff. Verify the local reference through the setup command in [agent context](../../../docs/guides/agent-context.md) and retain all technical and runtime gates.

## Gate 1: before editing production source

Replace `<T>` with the task ID and `<agent>` with `antigravity` or `codex`. Use `<kind>` = `frontend`, `backend`, `fullstack`, `devops` or `docs`.

```bash
bash scripts/bf-pipeline.sh doctor
bash scripts/bf-pipeline.sh init-task --task <T> --kind <kind> --owner <agent>
bash scripts/bf-pipeline.sh claim --task <T> --agent <agent>
bash scripts/bf-pipeline.sh discover --task <T> --query <Symbol> --limit 12
bash scripts/bf-pipeline.sh reserve-paths --task <T> --agent <agent> --paths <file> [<file>...]
# Fill .businessforge/pipeline-runs/<T>/ using real types, call edges, reuse and a test matrix.
# Record standing local policy or genuine task-specific approval; never invent review.
bash scripts/bf-pipeline.sh ready --task <T>
```

Report `READY_FOR_IMPLEMENTATION` only when `ready` passes and scope is covered by the recorded policy or approval. If you see `BLOCKED`, fix the evidence or skip that item with the concrete blocker. Do not work around it.

## Gate 2: implement, verify, hand off

1. **RED**: write the independent acceptance test first and run it. It must fail for the business reason. A compile or setup error does not count as RED.
2. **GREEN**: change only the reserved files. Use the existing generator. Don't edit generated output.
3. Run the required check for the task kind:

   | kind | `run --check` |
   | --- | --- |
   | frontend | `studio` |
   | backend | `backend` |
   | fullstack | `backend` and `studio` |
   | devops | `devops` |
   | docs | `docs-links` |

   ```bash
   bash scripts/bf-pipeline.sh run --task <T> --agent <agent> --check <check>
   bash scripts/bf-pipeline.sh validate --task <T>
   ```

   **Fix loop:** follow the autonomous playbook: record hypothesis, smallest change and repeat the original verification. Stop the same approach after two identical failures with no new evidence; three attempts per distinct check is the upper bound. Never weaken or delete an assertion to get GREEN.

   Any edit after `validate` makes it stale, so run it again. Run full `bash scripts/verify.sh` only if the gate requires it or the user asks.
4. Hand off once, in one row: `Task | files | commands | real result | gaps/blockers`. Then run `bash scripts/bf-pipeline.sh release --task <T> --agent <agent>`.

`validate` returns `LOCAL_CHECKS_PASS` with `releaseEligible: false`. It does not mean DONE. The pipeline never changes registry status, commits, pushes or deploys. Do those only if the user explicitly asks, and only through the hooks.

## Keep context bounded

- Use `discover` or `git grep -n` on the owning subtree. Open only the relevant range.
- For changes, start with `git diff --stat`. Never dump lockfiles, generated output, or the full `tasks/tasks.json`.
- Read only the failing lines from logs. Keep the full logs as artifacts.
- **No silent fallback**: Never hide missing DB revisions, missing files, or failed checks behind mock defaults or manifest-file fallbacks; fail fast with exact diagnostics so root causes stay visible.

## Known failure modes (seen in practice)

| Symptom | Cause | Fix |
| --- | --- | --- |
| Answered "all tasks DONE" while a spec was waiting for review | Skipped Step 0 | Always run `triage` |
| Ended a turn after `init-task`, after filling specs, or mid-Gate 2 | Treated each step as a checkpoint | If recorded standing policy or task approval covers the scope, continue to handoff. |
| Wrote `Status: APPROVED` because the user said "làm hết" | Took a general request as approval | Verify concrete eligibility under standing local policy, or use actual task-specific approval. Do not use a generic request to waive policy. |
| `Missing installed license evidence: <pkg>` | `package.json` used a range (`^x.y.z`) | Pin the exact version, then `pnpm install --lockfile-only --ignore-scripts` |
| `Missing policy decision: npm <pkg>` | New dependency not reviewed | Add a decision to `config/dependencies/dependency-policy.json` per [oss-first-adr](../../../docs/architecture/generation/oss-first-adr.md). If the exact dependency was not covered, ask once for the policy decision. |
| `ERR_PNPM_OUTDATED_LOCKFILE` in generator tests | Manifest and lockfile out of sync | Regenerate the lockfile in the same change |
| `ERR_PNPM_IGNORED_BUILDS` | Build script not approved | Report it. Don't approve builds or turn off policy yourself |
| Many idle `dotnet` processes | Build servers left running | Use `-nodeReuse:false` or `dotnet build-server shutdown`. Never start new daemons |
