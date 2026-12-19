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

Update task status only with verification evidence.

## Architecture of `tasks/`

- [`tasks.json`](tasks.json): canonical registry (143 tasks across `BOOT`, `AR`, `EX`, `P0`–`P9`), consumed by `BusinessForge.Engine` (`TaskRegistryCli`, `AgentPipelineCli`, `FactoryMcpServer`) and `ArchitectureAndContractTests`.
- [`ACCEPTANCE.md`](ACCEPTANCE.md): Definition of Done, milestone gates, and dependency-first generation rules.
- Query tools: `bash scripts/operations/task-status.sh`, `bash scripts/bf-pipeline.sh triage`, or MCP `businessforge-mcp`.
