# BusinessForge task registry

[`tasks.json`](tasks.json) is the only backlog and source of task status. Do not
maintain a second status table. Each record links to its technical brief.

Run from the repository root:

```bash
bash scripts/operations/task-status.sh queue --limit 5
bash scripts/operations/task-status.sh show BE-03
bash scripts/operations/task-status.sh summary
bash scripts/operations/task-status.sh list
```

Agents should read the compact queue first and only load one task with `show`.
The queue is computed from the live registry, excludes completed and blocked tasks,
and lists dependency-ready work only. It never grants approval, ownership, or a claim.
Keep the full registry for human listing and audit.

Update task status only with verification evidence. The dated Application Factory plan is available for design history. [Acceptance rules](ACCEPTANCE.md) · [Design history](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/superpowers/README.md)
