---
name: businessforge-build
description: Run BusinessForge BUILD mode for an explicitly selected implementation from a grounded specification, or recover an existing assigned run. Do not use for spec-only or status requests.
---

# BusinessForge BUILD

Follow [AGENTS](../../../AGENTS.md), [mode contract](../../../docs/guides/agent-workflow-modes.md), and [pipeline gates](../../../docs/guides/agent-pipeline.md). Load the Business/Product guidance to interpret rules, fullstack guidance for cross-layer changes, and only the owning technical skills needed for the current step.

Before editing, follow [autonomous-run](../businessforge-pipeline/playbooks/autonomous-run.md); for defects also follow [bug-fix](../businessforge-pipeline/playbooks/bug-fix.md). Freeze one verifiable unit and its checks; use its journal and stop rules. Required independent review follows [independent-review](../businessforge-pipeline/playbooks/independent-review.md).

1. Start with named task `task-status.sh show <ID>`, named bundle `bf-pipeline.sh triage --spec <ID>`, or automatic triage for unnamed work. Before choosing a new task, check for an existing assigned run and its ownership. Use only an authorized contract and retain the exact spec revision or content hash. If the required behavior is missing or materially inconsistent, return that AC to SPEC instead of changing it locally.
2. If SPEC routes the task through [OpenPencil](../../../docs/guides/agent-pipeline.md#openpencil-handoff-for-substantial-ui-work),
   check the reviewed export and digest against the approved spec before editing.
   Return missing or mismatched evidence to SPEC. Keep the spec's approved API
   and business rules; verify visuals and real Playwright acceptance separately.
   For the mapped BF-STUDIO-UI-01 Support surfaces, run `bash scripts/bootstrap/clone-references.sh --support-studio` and record source paths and screenshot digests from the verified local checkout. Use the owner-approved Support baseline under the same technical review and runtime checks. [Support adoption](../../../docs/specs/BF-STUDIO-UI-01/support-adoption.md)
3. Use the existing `init-task`, `claim`, `discover`, `reserve-paths`, then `ready` before changing implementation files. Keep other agents' files intact. Create the real compiling typed interface first when the approved contract adds or changes one.
4. Capture expected business RED; implement the smallest change; rerun to GREEN. Setup/compile errors and zero tests never count as acceptance. Record the commands, selected tests, and results.
5. Run the matching checks, then `validate`. For acceptance that depends on UI/runtime, exercise the real app/API/fixture. Clean-room acceptance must pin the actual generated ZIP and prove behavior after extraction; a manifest, mock or successful build alone is not enough.
6. Keep the checkpoint in the existing task's evidence location. Resume only after verifying owner, repository candidate and spec identity. Record real results and review on the same candidate. Release the claim after handoff. Never relabel absent acceptance as passed or assume permission to push or deploy.
