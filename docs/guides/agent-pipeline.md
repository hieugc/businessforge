# Shared agent pipeline

The kit is installed as repository tooling, not as a global agent installer.
Codex and Antigravity share [AGENTS.md](../../AGENTS.md), the [feature contracts](../contracts/README.md)
and the [pipeline skill](../../.agents/skills/businessforge-pipeline/SKILL.md).
For Antigravity, [the task workflow](../../.agents/workflows/bf-task.md) is the
workspace adapter. The same CLI works from either agent; no MCP server is
required for the local workflow. Semantic/MCP receipts are not fabricated.

```bash
bash scripts/bf-pipeline.sh doctor
bash scripts/bf-pipeline.sh init-task --task BE-03 --kind backend --owner codex
bash scripts/bf-pipeline.sh claim --task BE-03 --agent codex
bash scripts/bf-pipeline.sh discover --task BE-03 --query AssignLead
bash scripts/bf-pipeline.sh reserve-paths --task BE-03 --agent codex \
  --paths src/BusinessForge.ModelGen/templates/backend/CrmWorkspaceAssignment.cs.txt
## After filling the specs and recording approval:
bash scripts/bf-pipeline.sh ready --task BE-03
bash scripts/bf-pipeline.sh run --task BE-03 --agent codex --check backend
bash scripts/bf-pipeline.sh validate --task BE-03
bash scripts/bf-pipeline.sh release --task BE-03 --agent codex
```

The commands above are examples; they do not reopen or change registry tasks.
An approved task without a registry entry can be initialized as a local draft
using an explicit `--title`. Claims/reservations are advisory within the same
checkout and reject overlaps; they are not an OS permission boundary.
Use `--kind frontend --owner antigravity` and run `--check studio` for a Studio
task. Bash delegates to the .NET Engine; no Python runtime is needed for the
local pipeline. Existing Bash/.NET checks are reused.

1. Edit the generated specs in `.businessforge/pipeline-runs/<task>/`. Set
   the reuse decision and record the approved business/acceptance source.
2. Define real code interfaces when applicable. Write the independent test,
   record the intended RED failure, then implement and rerun the same test.
   Run existing feature tests and generator commands where they apply.
3. Run the named check(s). Local receipts bind the check ID, fixed argv,
   exit status and source/spec digests. A source or spec edit invalidates an
   earlier receipt. Do not edit receipts to make a failure pass.
4. Review and run independent business/permission/UI/DB acceptance on the
   actual candidate. Local state is ignored by Git and is not a tamper-proof
   attestation. Preserve independent release evidence through the
   [release process](../operations/acceptance.md).

Per-task claims, specs and receipts are local. Templates and instructions
are versioned. The tool never sets `DONE`, commits, pushes, deploys, runs
arbitrary shell commands, or marks an application release-ready. Multi-model
runs, clean-room ZIP acceptance and signed MCP evidence are separate work.
