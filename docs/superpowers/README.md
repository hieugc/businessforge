# BusinessForge engineering workflow and plan references

## Current state

Read live status and verification evidence in the task registry. The project README covers local setup, and the ADR describes the current source layout. [Task registry](../../tasks/tasks.json) · [Repository README](../../README.md) · [Architecture ADR](../../architecture/adr/0002-feature-first-migration-and-checks.md)

## Authoritative project documents

1. [Application Factory design](specs/2026-11-21-businessforge-application-factory-design.md) — selected architecture and quality boundaries.
2. [Application Factory implementation plan](plans/2026-11-21-businessforge-application-factory.md) — recorded dependency order and acceptance guidance from November 21, 2026.
3. [Task registry](../../tasks/tasks.json) — the only source of task status.
4. [Architecture Engine blueprint](../14-architecture-engine-blueprint.md) — profile dimensions, first supported profile, IR/plan contracts and worker integration.
5. [OSS-first policy](../12-oss-first-architecture.md) and [dependency-first generator policy](../13-dependency-first-code-generation.md).
6. [Task briefs](../merlin/README.md) — per-task contracts, acceptance cases, and reference material.

## Working rules

- One task at a time, respecting `depends_on`.
- Use the repository's Spec Kit workflow for feature specifications, plans, and task checklists.
- Read only the selected task brief, relevant source, tests and contracts before each task.
- Tests first: observe RED, implement minimal GREEN, refactor, run focused and full Release verification.
- Reuse OSS and official generators before writing custom infrastructure.
- Update task status only with committed source and actual test evidence.
- Every commit includes its task ID. Update `main` fast-forward only after checking the current remote SHA.
- Keep generated application exports, connected repositories, secrets, and machine-specific state outside tracked source.
- Do not modify the completed foundation without regression evidence.

## Task status commands

Use `python3 scripts/taskctl.py summary` for the current rollup. [Task status commands](../../tasks/README.md)

## Plan and evidence

Use the dated plan for implementation context and the registry for current status and dependencies. The plan's counts and checkboxes describe its planning snapshot. Record implementation commits, focused and full test results, and artifact digests and remote SHAs when applicable. [Historical verification ledger](progress.md) · [Acceptance rules](../../tasks/ACCEPTANCE.md)

A task remains TODO or IN_PROGRESS when the environment cannot provide required evidence. Never convert a task to DONE based on documentation or a code diff alone.
