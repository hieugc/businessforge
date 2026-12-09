# BusinessForge task registry

[`tasks.json`](tasks.json) is the only backlog and source of task status. Do not
maintain a second status table. Each record links to its technical brief.

Run from the repository root:

```bash
python3 scripts/taskctl.py summary
python3 scripts/taskctl.py list --phase AR
python3 scripts/taskctl.py show AR-01
```

See [acceptance rules](ACCEPTANCE.md) and the [implementation plan](../docs/superpowers/plans/2026-11-21-businessforge-application-factory.md). Update task status only with verification evidence.
