---
name: businessforge-spec
description: Run BusinessForge SPEC mode to turn a requirement into a versioned business, architecture, UX/UI, interface, and acceptance specification. Use this for specification work only, never to implement.
---

# BusinessForge SPEC

Follow [AGENTS](../../../AGENTS.md) and the [mode contract](../../../docs/guides/agent-workflow-modes.md). The explicit SPEC request overrides the default auto-build route. Do not call the bare pipeline, claim an implementation task, set its approval, edit production source, or publish.

1. Run read-only `bash scripts/bf-pipeline.sh triage --spec <ID>` for an existing bundle. For a new request, run read-only `bash scripts/bf-pipeline.sh triage` and locate the owning source and contracts. Never substitute registry status for source review.
2. Define intended user behavior, constraints, decisions, and open questions. Map the smallest real code path and reuse candidates; load Product Design and only the required skill from the engineering router.
3. For substantial or uncertain architecture decisions, compare two distinct alternatives with failure modes and compatibility tradeoffs. Prototype only in an authorized disposable context. Record what the prototype actually proves; do not promote it to product code.
4. Reuse the existing spec templates. Record business rules/roles, architecture and call graph, actual type/function names or proposed signatures, HTTP/DB contracts, desktop/mobile UI and interaction states, and test commands per acceptance ID.
   Split large features into independently verifiable units. Each must pin acceptance IDs, observable exit predicates, exact verification commands, fixtures, scope and non-goals using the [unit record](../../../config/agent-pipeline/templates/verifiable-unit.md). Do not invent test results.
5. For substantial UI, prepare the [OpenPencil handoff](../../../docs/guides/agent-pipeline.md#openpencil-handoff-for-substantial-ui-work)
   in the frontend spec. Record frame/export evidence or the exact gap; do not
   grant approval or modify production source.
6. Record the bundle path, base commit, changed contract paths, test IDs and unresolved decisions. Run `bash scripts/bf-pipeline.sh docs-links` for documentation changes. End with a draft or accurately report its existing review status. Hand off the exact revision to BUILD; do not launch BUILD from this skill.
