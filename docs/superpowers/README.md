# BusinessForge — active engineering workflow

**Execution owner:** ChatGPT using GitHub + Superpowers. Merlin is no longer part of the execution path.

## Current state

- Repository: [hieugc/businessforge](https://github.com/hieugc/businessforge)
- Branch policy: `main` only; no branches or pull requests.
- Baseline commit when this workflow was adopted: `61ede3bec520b09486c8e25feaf8fe1fa3336b5e`.
- Registry: 83 total tasks; 17 DONE; 66 TODO; 0 IN_PROGRESS; 0 BLOCKED.
- First observed CI blocker: `test_has_all_roadmap_tasks` has a stale hard-coded expectation of 69 product tasks; current registry has 74. Runner bootstrap succeeded, but the full Release verification was stopped by this Python failure.

## Authoritative project documents

1. [Application Factory design](specs/2026-11-21-businessforge-application-factory-design.md) — selected architecture and quality boundaries.
2. [Master implementation plan](plans/2026-11-21-businessforge-application-factory.md) — execution order for all 66 remaining tasks.
3. [Task registry](../../tasks/tasks.json) — the only source of task status.
4. [Architecture Engine blueprint](../14-architecture-engine-blueprint.md) — profile dimensions, first supported profile, IR/plan contracts and worker integration.
5. [OSS-first policy](../12-oss-first-architecture.md) and [dependency-first generator policy](../13-dependency-first-code-generation.md).
6. [Task specifications](../merlin/tasks) — legacy directory retained to preserve existing links and detailed per-task class/method/acceptance briefs. These documents are specifications only; they do not require Merlin.

## Working rules

- One task at a time, respecting `depends_on`.
- Use Superpowers brainstorming/design/planning/TDD/execution/review/verification skills.
- Read only the selected task brief, relevant source, tests and contracts before each task.
- Tests first: observe RED, implement minimal GREEN, refactor, run focused and full Release verification.
- Reuse OSS and official generators before writing custom infrastructure.
- Update task status only with committed source and actual test evidence.
- Every commit includes its task ID. Update `main` fast-forward only after checking the current remote SHA.
- No generated output, connected repositories, secrets or machine-specific state in the platform repository.
- Do not modify the completed foundation without regression evidence.

## Task status commands

```bash
python3 tasks/scripts/taskctl.py summary
python3 tasks/scripts/taskctl.py list --phase P1
python3 tasks/scripts/taskctl.py show B-03
```

## Plan and evidence

The master plan lists all unfinished IDs in dependency order. Detailed specifications remain in `docs/merlin/tasks/` for compatibility. Each task's `tasks/tasks.json` record must include the implementation commit, focused/full test command and result, generated artifact/report digest when applicable, and remote SHA.

A task remains TODO or IN_PROGRESS when the environment cannot provide required evidence. Never convert a task to DONE based on documentation or a code diff alone.
