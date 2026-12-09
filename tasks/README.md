# BusinessForge task registry

[`tasks.json`](tasks.json) is the only backlog and source of task status. Do not
maintain a second status table. Each record links to its technical brief.

Run from the repository root:

```bash
python3 scripts/taskctl.py summary
python3 scripts/taskctl.py list --phase AR
python3 scripts/taskctl.py show AR-01
```

Update task status only with verification evidence. The dated Application Factory plan is available for design history. [Acceptance rules](ACCEPTANCE.md) · [Design history](../docs/superpowers/README.md)
