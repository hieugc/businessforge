---
name: bf-task
description: Prepare an existing BusinessForge task in the shared workspace.
---

# BusinessForge Task Preparation

Use [businessforge-pipeline](../businessforge-pipeline/SKILL.md). Run `bash scripts/bf-pipeline.sh triage --mode auto` first for unnamed implementation; use `triage` for status.
use `triage --spec UIX-04` for that explicit review draft. Report actual
output, then read narrowly. Do not request confirmation for triage or
substitute a full verifier for a spec review.

Start at docs/guides/agent-context.md for the business baseline and canonical sources.
Read AGENTS.md, docs/guides/code-style.md and docs/guides/agent-pipeline.md. For Antigravity use owner
antigravity; for Codex use owner codex. For a generic request, select or stop using docs/guides/agent-pipeline.md#choose-the-next-task; if auto triage finds no eligible task or unfinished spec, report it without reopening DONE. Run doctor, init-task, claim, discover
and reserve-paths with the assigned task ID and concrete files. Keep existing
interfaces/tooling when compatible. Follow the guide to run and validate checks.
