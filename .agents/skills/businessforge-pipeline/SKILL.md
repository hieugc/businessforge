---
name: businessforge-pipeline
description: Use the shared task kit before planning or implementing BusinessForge features and recording local verification. Use for "làm tasks", "continue", a named task/spec, or status and task-count requests.
---

Authority, in order: [AGENTS](../../../AGENTS.md) → [pipeline guide](../../../docs/guides/agent-pipeline.md) → this file. If they disagree, the guide wins; report the drift. The [fullstack skill](../businessforge-fullstack/SKILL.md) adds technical rules; it is not a second pipeline. Calling a skill does not create a task or approve code changes.

## Step 0: run a tool first (always)

Run the first matching command as your first action. Do not list directories, summarize the registry, or ask permission first. These commands are read-only.

| Request | First command |
| --- | --- |
| Unnamed: "làm tasks", "continue", "đọc specs và làm", "còn mấy task?" | `bash scripts/bf-pipeline.sh triage` |
| Named spec bundle (`docs/specs/<ID>`) | `bash scripts/bf-pipeline.sh triage --spec <ID>` |
| Named registry task | `bash scripts/operations/task-status.sh show <TASK-ID>` |

If the command can't run, say so. Never guess the result.

For progress/questions about task count, report `queue`, `specReviews` and `git`
as separate checks; the cached upstream is local evidence, not GitHub confirmation.
Do not start implementation or run suites for a status request.

## Step 1: act on the triage `status`

| `status` | Do | Never |
| --- | --- | --- |
| `CHECK_TASK_APPROVAL` | Run `show` on that one task. Check its owner and approved contract, then go to Gate 1. | Treat "dependencies ready" as approval. |
| `NEEDS_SPEC_REVIEW` | Open `spec.path`: README first, then the one relevant section. Check one concrete claim against real source with `git grep -n`. Report: spec ID, the claim, file:line evidence, and the specific decision the reviewer must make. Stop there. | Implement, approve it yourself, add a registry row, or answer only "84 DONE, what next?". |
| `SPEC_STRUCTURE_BLOCKED` | Report `spec.errors` exactly, with file paths. | Fix specs you weren't asked to edit. |
| `LOCAL_WORK_REVIEW` | Report local Git work separately from the registry; give counts or the relevant scope. | Infer ownership, approval, completion, or a push. |
| `NO_ACTIONABLE_TASK` | Report what you checked, plus one recommendation backed by evidence. | Invent tasks, reopen DONE, or run broad builds. |

A request to write or review specs produces documentation only. If the user asks for code and no approved contract exists, give the draft or its link and stop for review.

## Gate 1: before editing production source

Replace `<T>` with the task ID and `<agent>` with `antigravity` or `codex`. Use `<kind>` = `frontend`, `backend`, `fullstack`, `devops` or `docs`.

```bash
bash scripts/bf-pipeline.sh doctor
bash scripts/bf-pipeline.sh init-task --task <T> --kind <kind> --owner <agent>
bash scripts/bf-pipeline.sh claim --task <T> --agent <agent>
bash scripts/bf-pipeline.sh discover --task <T> --query <Symbol> --limit 12
bash scripts/bf-pipeline.sh reserve-paths --task <T> --agent <agent> --paths <file> [<file>...]
# Fill .businessforge/pipeline-runs/<T>/ using real types, call edges, reuse and a test matrix.
# The reviewer, not you, adds the standalone line: Status: APPROVED
bash scripts/bf-pipeline.sh ready --task <T>
```

Report `READY_FOR_IMPLEMENTATION` only when `ready` passes **and** the reviewer has approved. If you see `BLOCKED`, fix the evidence or ask for approval. Do not work around it.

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

   Any edit after `validate` makes it stale, so run it again. Run full `bash scripts/verify.sh` only if the gate requires it or the user asks.
4. Hand off once, in one row: `Task | files | commands | real result | gaps/blockers`. Then run `bash scripts/bf-pipeline.sh release --task <T> --agent <agent>`.

`validate` returns `LOCAL_CHECKS_PASS` with `releaseEligible: false`. It does not mean DONE. The pipeline never changes registry status, commits, pushes or deploys. Do those only if the user explicitly asks, and only through the hooks.

## Keep context bounded

- Use `discover` or `git grep -n` on the owning subtree. Open only the relevant range.
- For changes, start with `git diff --stat`. Never dump lockfiles, generated output, or the full `tasks/tasks.json`.
- Read only the failing lines from logs. Keep the full logs as artifacts.

## Known failure modes (seen in practice)

| Symptom | Cause | Fix |
| --- | --- | --- |
| Answered "all tasks DONE" while a spec was waiting for review | Skipped Step 0 | Always run `triage` |
| `Missing installed license evidence: <pkg>` | `package.json` used a range (`^x.y.z`) | Pin the exact version, then `pnpm install --lockfile-only --ignore-scripts` |
| `Missing policy decision: npm <pkg>` | New dependency not reviewed | Add a decision to `config/dependencies/dependency-policy.json` per [oss-first-adr](../../../docs/architecture/generation/oss-first-adr.md). Adding a dependency needs user approval. |
| `ERR_PNPM_OUTDATED_LOCKFILE` in generator tests | Manifest and lockfile out of sync | Regenerate the lockfile in the same change |
| `ERR_PNPM_IGNORED_BUILDS` | Build script not approved | Report it. Don't approve builds or turn off policy yourself |
| Many idle `dotnet` processes | Build servers left running | Use `-nodeReuse:false` or `dotnet build-server shutdown`. Never start new daemons |
