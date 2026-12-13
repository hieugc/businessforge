# Bounded autonomous execution (BusinessForge)

Use for an authorized implementation unit, not for status or SPEC. Inspired by [pstack autonomous-run](https://github.com/cursor/plugins/blob/main/pstack/skills/poteto-mode/playbooks/autonomous-run.md); this is a repo-authored adaptation, not a Cursor runtime dependency.

## Before editing

1. Run the existing pipeline entry command. Select one behavior, not an entire epic. For a batch, list the bounded eligible units and define its end before editing; never discover new scope just to continue.
2. Pin the approved spec path and revision/hash, base commit, owner, exact reserved files, acceptance IDs, original reproduction (when relevant), verification commands, expected outcomes and non-goals. Use the [unit record](../../../../config/agent-pipeline/templates/verifiable-unit.md). Store it in the existing task evidence directory. Do not replace existing contracts or approval.
3. Run the existing claim/reserve/ready gate; a green ready receipt alone is not independent approval. Load only the canonical specialist for the current unit plus quality engineering. If the user explicitly asked for SPEC, never start BUILD.

## Each iteration

1. Observe the current failure or unmet predicate with the exact command or runtime path. Record expected versus actual.
2. State one falsifiable hypothesis and the next discriminating check. If evidence is insufficient, investigate rather than patch.
3. Change the smallest owned source slice supported by evidence. No unrelated refactor, speculative guards, fallback mocks, weakened assertions or generated-output edits.
4. Repeat the original verification on the changed candidate. Record command, exit code, observed assertions, relevant logs, changed paths, candidate SHA/diff fingerprint and next action.
5. If the change did not help, remove only your ineffective changes (never reset or overwrite others' work). Change hypothesis when evidence warrants it.

## Stop rules

- PASS: every pinned predicate and required scoped gate passes on the same candidate; record handoff and stop the unit immediately. Independent/release acceptance remains separate.
- BLOCKED: required permission, dependency, environment, scope or contract is missing, or no evidence-backed hypothesis remains. Name the blocker, evidence and next discriminating action.
- Two consecutive iterations with the same failure and no new evidence: stop that approach; try a genuinely different evidence-backed hypothesis only if still in scope. Existing three-attempt ceiling per distinct failing check remains an upper bound, not a target. Never reset counters by renaming the failure. The two-iteration rule is BusinessForge policy, not attributed to pstack.
- Recheck current candidate/spec/owner on resume. If they differ, stop and reconcile; local ignored state does not automatically cross worktrees.
- For explicitly authorized batches, hand off and re-triage remaining predeclared eligible units; do not reopen completed units or expand scope. Otherwise stop after the selected unit.
