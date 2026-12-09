# BusinessForge task registry

[`tasks.json`](tasks.json) is the only backlog and source of task status. Do not
maintain a second status table. Each record links to its technical brief.

Run from the repository root:

```bash
bash scripts/operations/task-status.sh summary
bash scripts/operations/task-status.sh list
```

Update task status only with verification evidence. The dated Application Factory plan is available for design history. [Acceptance rules](ACCEPTANCE.md) · [Design history](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/superpowers/README.md)
