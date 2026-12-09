---
name: businessforge-pipeline
description: Use the shared task kit before planning or implementing BusinessForge features and recording local verification. Use for "làm tasks", "continue", a named task/spec, or status and task-count requests.
---

Authority, in order: [AGENTS](../../../AGENTS.md) → [pipeline guide](../../../docs/guides/agent-pipeline.md) → this file. If they disagree, the guide wins; report the drift. The [fullstack skill](../businessforge-fullstack/SKILL.md) adds technical rules; it is not a second pipeline. Calling a skill does not create a task or approve code changes.

## End-to-end mode (default)

First distinguish the requested outcome: status, spec/review only, or implementation. For an implementation request, drive the named scope through handoff in one run. Do not stop to ask whether to continue after each stage.

```text
triage → prepare named scope → reuse recorded approval (or ask once if missing)
      → ready → RED → implementation → focused checks/fix → validate → handoff → release
```

- **Already approved:** Do not send another packet for an already approved scope. An explicit go-ahead for an existing concrete scope is enough when task/phase, intended behavior, acceptance criteria and file scope are clear. Record the actual approval reference, verify the owner/reservation, run `ready`, then continue through the named checks. Tool gates are evidence checks, not additional user checkpoints.
- **Approval genuinely missing:** finish read-only discovery and the spec first, then send one concise approval packet covering the requested task or batch. List task IDs, affected files, acceptance cases, dependencies and any policy/behavior decisions. A generic “continue”, a discovery result or a template marker alone does not authorize new work.
- **Spec or review only:** Do not ask for implementation approval on a spec-only request. Finish the requested documents/review and stop. Do not turn existing proposals into a bundle for approval unless the user asked to implement them.
- **Batch:** carry approvals and exclusions per task/phase; run only the requested work. Approval of a batch covers its named scopes only and is not approval of later phases or unrelated proposals.

Record verified scope approval in the task contract using `Status: APPROVED` and an `Approved-By:` reference. Do not fabricate either.

**After approval, stop only when one of these happens:**

| Stop | Why |
| --- | --- |
| A file outside the approved file set is needed | That's a scope change. Send a delta packet. |
| A dependency, policy/build-script permission, migration, or generated-output contract change is needed **and was not covered** by scope approval | These need policy approval. |
| A reserved path belongs to another owner, or there's uncommitted work you don't own in your files | Ownership conflict |
| The same check still fails after 3 real fix attempts | Report the failing lines and what you tried. |
| A required tool can't run | Report it. Never guess the result. |

Any other problem is yours to fix within the approved files: failing tests, lint, type errors, stale `validate`. Keep going.

**Resume** ("continue", or a new session): check the existing run and the original approval evidence. Recover and record it if the marker is missing; ask once only when evidence is genuinely absent. Fix a blocked `ready` when you can. Once `ready` passes, continue to checks, handoff and release.

**Several tasks:** run them in queue order. Finish each one through handoff and release before starting the next. Don't interleave them.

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
| `NEEDS_SPEC_REVIEW` | Open `spec.path`: README first, then the one relevant section. Check one concrete claim against real source with `git grep -n`. Report: spec ID, the claim, file:line evidence, and the specific decision only if implementation was requested and genuinely needs approval. A spec-only request ends with the requested review, not a permission prompt. | Implement, approve it yourself, add a registry row, or answer only "84 DONE, what next?". |
| `SPEC_STRUCTURE_BLOCKED` | Report `spec.errors` exactly, with file paths. | Fix specs you weren't asked to edit. |
| `LOCAL_WORK_REVIEW` | Report local Git work separately from the registry; give counts or the relevant scope. | Infer ownership, approval, completion, or a push. |
| `NO_ACTIONABLE_TASK` | Report what you checked, plus one recommendation backed by evidence. | Invent tasks, reopen DONE, or run broad builds. |

If the user asks for code and no approved contract exists, prepare the requested scope and send one approval packet. Do not stop after each spec file.

## Gate 1: before editing production source

Replace `<T>` with the task ID and `<agent>` with `antigravity` or `codex`. Use `<kind>` = `frontend`, `backend`, `fullstack`, `devops` or `docs`.

```bash
bash scripts/bf-pipeline.sh doctor
bash scripts/bf-pipeline.sh init-task --task <T> --kind <kind> --owner <agent>
bash scripts/bf-pipeline.sh claim --task <T> --agent <agent>
bash scripts/bf-pipeline.sh discover --task <T> --query <Symbol> --limit 12
bash scripts/bf-pipeline.sh reserve-paths --task <T> --agent <agent> --paths <file> [<file>...]
# Fill .businessforge/pipeline-runs/<T>/ using real types, call edges, reuse and a test matrix.
# Reuse scope approval when available; send one packet only if implementation was requested and approval is missing.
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

   **Fix loop:** when a check fails, read only the failing lines, fix within the approved files, then rerun that check. Allow up to 3 attempts per distinct failure, then stop. Never weaken or delete an expected assertion to get GREEN.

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
| Ended a turn after `init-task`, after filling specs, or mid-Gate 2 | Treated each step as a checkpoint | If the requested scope is approved, continue to handoff; ask once only when approval is missing. |
| Wrote `Status: APPROVED` because the user said "làm hết" | Took a general request as approval | Require explicit approval of the concrete scope; never infer it from a generic request. |
| `Missing installed license evidence: <pkg>` | `package.json` used a range (`^x.y.z`) | Pin the exact version, then `pnpm install --lockfile-only --ignore-scripts` |
| `Missing policy decision: npm <pkg>` | New dependency not reviewed | Add a decision to `config/dependencies/dependency-policy.json` per [oss-first-adr](../../../docs/architecture/generation/oss-first-adr.md). If the exact dependency was not covered, ask once for the policy decision. |
| `ERR_PNPM_OUTDATED_LOCKFILE` in generator tests | Manifest and lockfile out of sync | Regenerate the lockfile in the same change |
| `ERR_PNPM_IGNORED_BUILDS` | Build script not approved | Report it. Don't approve builds or turn off policy yourself |
| Many idle `dotnet` processes | Build servers left running | Use `-nodeReuse:false` or `dotnet build-server shutdown`. Never start new daemons |
