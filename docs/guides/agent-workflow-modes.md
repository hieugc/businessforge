# BusinessForge: SPEC and BUILD modes

BusinessForge uses one repository pipeline and two explicit skill entry points:

| Mode | Antigravity | Codex | Exit |
| --- | --- | --- | --- |
| SPEC | `/businessforge-spec <request>` | `$businessforge-spec <request>` | Versioned specification ready for review, or named gaps |
| BUILD | `/businessforge-build <task ID or spec ID>` | `$businessforge-build <task ID or spec ID>` | Candidate, actual check results, and next action |

Both skills live in `.agents/skills`. If skill discovery is unavailable, explicitly direct the agent to the respective SKILL.md. Existing `businessforge-pipeline` and legacy task entry points are unchanged. This setup does not add CLI subcommands or alter publication policy.

## Tool and mode boundaries

- [SPEC skill](../../.agents/skills/businessforge-spec/SKILL.md): read requirements/source, validate assumptions, and write the versioned spec only if documentation work was requested. No implicit BUILD. Use the [existing templates](../../config/agent-pipeline/templates), not a second spec format.
- [BUILD skill](../../.agents/skills/businessforge-build/SKILL.md): read the exact spec revision or content hash; use the [existing pipeline](agent-pipeline.md) and [skill router](../engineering-guidelines/README.md). A BUILD request does not authorize changing acceptance criteria. A failed or materially incomplete contract goes back to SPEC with the affected AC.
- Short bug fixes use the smallest relevant playbook. For substantial decisions, compare two alternatives and test uncertain behavior in a disposable prototype. Separate fact, assumption, and observed evidence.

## Execution playbooks

Use [autonomous-run](../../.agents/skills/businessforge-pipeline/playbooks/autonomous-run.md), [bug-fix](../../.agents/skills/businessforge-pipeline/playbooks/bug-fix.md) and [independent-review](../../.agents/skills/businessforge-pipeline/playbooks/independent-review.md). The [workflow map](../../config/agent-pipeline/workflows.json) and [skill routes](../../config/agent-pipeline/skill-routing.json) are declarative agent guidance, not a new engine or native Cursor command. No CI change is required to load these instructions locally.

## SPEC to BUILD handoff

Use the existing task contract, test spec and local evidence location. Include: task/spec ID and revision, base SHA, business and role rules, UI states and interaction behavior, typed interface and call edges, paths in scope, dependencies/reuse decisions, acceptance IDs, test IDs and commands, assumptions, and approvals where required. A good spec can be read without the originating chat.

At each BUILD milestone record the mode, task ID, owner, stage, base/candidate SHA or local diff fingerprint, spec path and hash, reserved paths, evidence references and next action. Re-read current Git/spec/evidence on resume. A different checkout needs an explicit artifact and ownership handoff; ignored files do not sync. If paused after an operation that may have written data, inspect the fixture before trying it again.

These are agent instructions using current task state, not a new machine-enforced resume command. `ready` and `validate` retain their existing checks. Keep implementation and acceptance status separate; `DONE` in the task registry does not replace a missing runtime receipt.

## Verification pilot

Start with [CR-LIB-03](../specs/BF-CLEANROOM-ACCEPTANCE-01/acceptance-handoff.md). Confirm the executor really outputs a standalone source ZIP. Record project, revision, job and ZIP SHA. Extract outside the repo, run the generated app with an isolated PostgreSQL fixture, create a Book in React, reload and match the API/DB row. Store results as Pass/Fail/Blocked/NotRun on that candidate. Stop and reopen the agent mid-run to test recovery. Do not claim release acceptance from this single case.
