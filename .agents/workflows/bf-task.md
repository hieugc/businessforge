---
description: Prepare an existing BusinessForge task in the shared workspace
---

Run `bash scripts/bf-pipeline.sh triage` first for unnamed task requests;
use `triage --spec UIX-04` for that explicit review draft. Report actual
output, then read narrowly. Do not request confirmation for triage or
substitute a full verifier for a spec review.

Start at docs/guides/agent-context.md for the business baseline and canonical sources.
Read AGENTS.md, docs/guides/code-style.md and docs/guides/agent-pipeline.md. For Antigravity use owner
antigravity; for Codex use owner codex. For a generic request, select or stop using docs/guides/agent-pipeline.md#choose-the-next-task; when no task is actionable, link the next reviewable draft instead of inventing work. Run doctor, init-task, claim, discover
and reserve-paths with the assigned task ID and concrete files. Keep existing
interfaces/tooling when compatible. Follow the guide to run and validate checks.
